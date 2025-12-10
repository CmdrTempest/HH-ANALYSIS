using hh_analysis.Data;
using hh_analysis.Models;
using hh_analysis.Models.Scaffold;
using hh_analysis.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace hh_analysis.Services;

public class VacancyCrawler
{
    private readonly HhApiClient _hhApiClient;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly HhCrawlerSettings _settings;
    private readonly ILogger<VacancyCrawler> _logger;
    private readonly SemaphoreSlim _throttle = new(1, 1);
    private DateTimeOffset _lastRequestAt = DateTimeOffset.MinValue;

    public VacancyCrawler(
        HhApiClient hhApiClient,
        IServiceScopeFactory scopeFactory,
        IOptions<HhCrawlerSettings> settings,
        ILogger<VacancyCrawler> logger)
    {
        _hhApiClient = hhApiClient;
        _scopeFactory = scopeFactory;
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var stateSnapshot = await EnsureStateAsync(cancellationToken);
        var currentPage = stateSnapshot.LastPage;
        var resumeIndex = stateSnapshot.LastVacancyIndex;

        while (!cancellationToken.IsCancellationRequested)
        {
            var searchResult = await _hhApiClient.SearchVacanciesAsync(new VacancySearchRequest
            {
                Text = _settings.Query,
                Area = _settings.Area,
                Page = currentPage,
                PerPage = _settings.PerPage
            }, cancellationToken);

            var skip = currentPage == stateSnapshot.LastPage ? resumeIndex : 0;
            resumeIndex = 0;

            var items = searchResult.Items
                .Skip(skip)
                .Select((item, idx) => (Item: item, IndexOnPage: idx + skip))
                .ToList();

            if (items.Count == 0)
            {
                await UpdateStateAsync(currentPage + 1, 0, cancellationToken);
                if (searchResult.Pages is int p && currentPage + 1 >= p)
                {
                    break;
                }
                currentPage++;
                continue;
            }

            var degree = _settings.DelayBetweenRequestsMs > 0
                ? 1
                : Math.Max(1, _settings.MaxDegreeOfParallelism);

            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = degree,
                CancellationToken = cancellationToken
            };

            await Parallel.ForEachAsync(items, parallelOptions, async (item, token) =>
            {
                if (string.IsNullOrWhiteSpace(item.Item.Id))
                {
                    return;
                }

                try
                {
                    await WaitForRateLimitAsync(token);
                    await ProcessVacancyAsync(item.Item, token);
                    await UpdateStateAsync(currentPage, item.IndexOnPage + 1, token);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to process vacancy {VacancyId}", item.Item.Id);
                }
            });

            await UpdateStateAsync(currentPage + 1, 0, cancellationToken);

            if (searchResult.Pages is int totalPages && currentPage + 1 >= totalPages)
            {
                break;
            }

            currentPage++;
        }
    }

    private async Task ProcessVacancyAsync(VacancySearchItem item, CancellationToken cancellationToken)
    {
        var detail = await _hhApiClient.GetVacancyAsync(item.Id!, cancellationToken);
        if (detail is null)
        {
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var job = await db.JobOffers
            .Include(j => j.Description)
            .Include(j => j.ApiData)
            .Include(j => j.Skills)
            .FirstOrDefaultAsync(j => j.HhId == detail.Id, cancellationToken);

        if (job is null)
        {
            job = new JobOffer
            {
                JobOfferId = Guid.NewGuid(),
                HhId = detail.Id
            };
            db.JobOffers.Add(job);
        }
        else if (job.DescriptionId.HasValue && job.Description is null)
        {
            // FK points to missing description row; reset to avoid constraint failure.
            job.DescriptionId = null;
        }

        job.Title = detail.Name ?? item.Name ?? job.Title ?? "unknown";
        job.Url = detail.AlternateUrl ?? item.AlternateUrl;
        job.PublishedAt = (detail.PublishedAt ?? item.PublishedAt)?.UtcDateTime;
        job.ParsedAt = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(detail.Description))
        {
            if (job.Description is null)
            {
                var description = new Description
                {
                    DescriptionId = Guid.NewGuid(),
                    Content = detail.Description,
                    CleanContent = detail.Description
                };
                db.Descriptions.Add(description);
                job.Description = description;
                job.DescriptionId = description.DescriptionId;
            }
            else
            {
                job.Description.Content = detail.Description;
                job.Description.CleanContent = detail.Description;
            }
        }

        var apiDatum = job.ApiData.FirstOrDefault();
        if (apiDatum is null)
        {
            apiDatum = new ApiDatum
            {
                DataId = Guid.NewGuid(),
                JobOfferId = job.JobOfferId
            };
            job.ApiData.Add(apiDatum);
        }

        apiDatum.EmployerName = detail.Employer?.Name;
        apiDatum.EmployerId = detail.Employer?.Id;
        apiDatum.AreaName = detail.Area?.Name;
        apiDatum.SalaryFrom = detail.Salary?.From is decimal from ? (int?)Math.Round(from) : null;
        apiDatum.SalaryTo = detail.Salary?.To is decimal to ? (int?)Math.Round(to) : null;
        apiDatum.SalaryCurrency = detail.Salary?.Currency;
        apiDatum.Experience = detail.Experience?.Id;
        apiDatum.Employment = detail.Employment?.Id;
        apiDatum.Schedule = detail.Schedule?.Id;

        var skills = detail.KeySkills?
            .Select(s => s.Name)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToArray() ?? Array.Empty<string>();

        if (skills.Length > 0)
        {
            var skillsValue = string.Join(", ", skills);
            var existingSkill = job.Skills.FirstOrDefault();
            if (existingSkill is null)
            {
                job.Skills.Add(new Skill
                {
                    SkillRecordId = Guid.NewGuid(),
                    JobOfferId = job.JobOfferId,
                    KeySkills = skillsValue
                });
            }
            else
            {
                existingSkill.KeySkills = skillsValue;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<CrawlerState> EnsureStateAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var state = await db.CrawlerStates.SingleOrDefaultAsync(cancellationToken);
        if (state is null)
        {
            state = new CrawlerState();
            db.CrawlerStates.Add(state);
            await db.SaveChangesAsync(cancellationToken);
        }

        return new CrawlerState
        {
            Id = state.Id,
            LastPage = state.LastPage,
            LastVacancyIndex = state.LastVacancyIndex,
            UpdatedAt = state.UpdatedAt
        };
    }

    private async Task UpdateStateAsync(int page, int index, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var state = await db.CrawlerStates.SingleOrDefaultAsync(cancellationToken);
        if (state is null)
        {
            state = new CrawlerState();
            db.CrawlerStates.Add(state);
        }

        var shouldUpdate = state.LastPage < page ||
                           (state.LastPage == page && state.LastVacancyIndex < index);

        if (!shouldUpdate)
        {
            return;
        }

        state.LastPage = page;
        state.LastVacancyIndex = index;
        state.UpdatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task WaitForRateLimitAsync(CancellationToken cancellationToken)
    {
        if (_settings.DelayBetweenRequestsMs <= 0)
        {
            return;
        }

        await _throttle.WaitAsync(cancellationToken);
        try
        {
            var now = DateTimeOffset.UtcNow;
            var elapsed = now - _lastRequestAt;
            var delay = TimeSpan.FromMilliseconds(_settings.DelayBetweenRequestsMs);
            if (elapsed < delay && _lastRequestAt != DateTimeOffset.MinValue)
            {
                var remaining = delay - elapsed;
                if (remaining > TimeSpan.Zero)
                {
                    await Task.Delay(remaining, cancellationToken);
                }
            }

            _lastRequestAt = DateTimeOffset.UtcNow;
        }
        finally
        {
            _throttle.Release();
        }
    }
}

