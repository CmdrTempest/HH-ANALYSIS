using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace hh_analysis.Services;

public class CrawlerCoordinator
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CrawlerCoordinator> _logger;
    private readonly object _gate = new();
    private Task? _runningTask;
    private CancellationTokenSource? _cts;

    public CrawlerCoordinator(IServiceScopeFactory scopeFactory, ILogger<CrawlerCoordinator> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _runningTask is { IsCompleted: false };
            }
        }
    }

    public bool TryStart(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_runningTask is { IsCompleted: false })
            {
                return false;
            }

            _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var linkedToken = _cts.Token;

            _runningTask = Task.Run(async () =>
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var crawler = scope.ServiceProvider.GetRequiredService<VacancyCrawler>();
                    await crawler.RunAsync(linkedToken);
                }
                catch (OperationCanceledException)
                {
                    // expected on stop
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Crawler run failed");
                }
            }, linkedToken);

            return true;
        }
    }

    public async Task StopAsync()
    {
        Task? taskToAwait;
        CancellationTokenSource? ctsToCancel;

        lock (_gate)
        {
            taskToAwait = _runningTask;
            ctsToCancel = _cts;
            _runningTask = null;
            _cts = null;
        }

        if (ctsToCancel is not null)
        {
            ctsToCancel.Cancel();
        }

        if (taskToAwait is not null)
        {
            try
            {
                await taskToAwait;
            }
            catch (OperationCanceledException)
            {
                // ignore
            }
        }
    }
}

