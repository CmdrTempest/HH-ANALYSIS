using hh_analysis.Data;
using hh_analysis.Dtos;
using hh_analysis.Mappers;
using hh_analysis.Models;
using hh_analysis.Options;
using hh_analysis.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using System.Net;
using System.Net.Http.Headers;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Database connection string 'ConnectionStrings:Default' is missing.");
}

builder.Services.AddSingleton(_ =>
{
    var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
    return dataSourceBuilder.Build();
});
builder.Services.Configure<HhCrawlerSettings>(builder.Configuration.GetSection("Crawler"));

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));
builder.Services.AddScoped<VacancyCrawler>();
builder.Services.AddSingleton<CrawlerCoordinator>();
builder.Services.AddHttpClient<HhApiClient>((sp, client) =>
{
    var settings = sp.GetRequiredService<IOptions<HhCrawlerSettings>>().Value;
    client.BaseAddress = new Uri(settings.BaseUrl);
    client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("hh-analysis", "1.0"));
    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
})
.ConfigurePrimaryHttpMessageHandler(sp =>
{
    var settings = sp.GetRequiredService<IOptions<HhCrawlerSettings>>().Value;
    var handler = new HttpClientHandler
    {
        AutomaticDecompression = DecompressionMethods.All
    };

    if (!string.IsNullOrWhiteSpace(settings.ProxyUrl))
    {
        handler.UseProxy = true;
        handler.Proxy = new WebProxy(settings.ProxyUrl);
    }

    return handler;
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

var api = app.MapGroup("/api");

api.MapGet("/job-offers", async (ApplicationDbContext db, int skip = 0, int take = 50) =>
{
    var items = await db.JobOffers
        .AsNoTracking()
        .AsSplitQuery()
        .OrderByDescending(j => j.PublishedAt)
        .Skip(Math.Max(0, skip))
        .Take(Math.Clamp(take, 1, 200))
        .Include(j => j.Description)
        .Include(j => j.ApiData)
        .Include(j => j.Skills)
        .Select(j => j.ToDto())
        .ToListAsync();

    return Results.Ok(items);
}).WithName("ListJobOffers");

api.MapGet("/job-offers/{id:guid}", async (Guid id, ApplicationDbContext db) =>
{
    var job = await db.JobOffers
        .AsNoTracking()
        .AsSplitQuery()
        .Include(j => j.Description)
        .Include(j => j.ApiData)
        .Include(j => j.Skills)
        .FirstOrDefaultAsync(j => j.JobOfferId == id);

    return job is null ? Results.NotFound() : Results.Ok(job.ToDto());
}).WithName("GetJobOffer");

api.MapGet("/job-offers/hh/{hhId}", async (string hhId, ApplicationDbContext db) =>
{
    var job = await db.JobOffers
        .AsNoTracking()
        .AsSplitQuery()
        .Include(j => j.Description)
        .Include(j => j.ApiData)
        .Include(j => j.Skills)
        .FirstOrDefaultAsync(j => j.HhId == hhId);

    return job is null ? Results.NotFound() : Results.Ok(job.ToDto());
}).WithName("GetJobOfferByHhId");


var crawlerGroup = app.MapGroup("/crawler");

crawlerGroup.MapPost("/start", (CrawlerCoordinator coordinator, CancellationToken cancellationToken) =>
{
    var started = coordinator.TryStart(cancellationToken);
    return started
        ? Results.Accepted("/crawler/status")
        : Results.Conflict(new { message = "Crawler already running" });
})
.WithName("StartCrawler");

crawlerGroup.MapPost("/stop", async (CrawlerCoordinator coordinator) =>
{
    await coordinator.StopAsync();
    return Results.Ok(new { message = "Crawler stopped" });
})
.WithName("StopCrawler");

crawlerGroup.MapGet("/status", (CrawlerCoordinator coordinator) =>
    Results.Ok(new { running = coordinator.IsRunning }))
.WithName("GetCrawlerStatus");

app.MapGet("/hh-demo/vacancies/{id}", async (string id, HhApiClient hhApiClient) =>
{
    var vacancy = await hhApiClient.GetVacancyAsync(id);
    return vacancy is not null ? Results.Ok(vacancy) : Results.NotFound();
})
.WithName("GetHhVacancyDemo");

app.MapGet("/db-health", async (NpgsqlDataSource dataSource, ILogger<Program> logger) =>
{
    try
    {
        await using var cmd = dataSource.CreateCommand("select version(), current_database()");
        await using var reader = await cmd.ExecuteReaderAsync();

        if (await reader.ReadAsync())
        {
            var version = reader.GetString(0);
            var database = reader.GetString(1);
            return Results.Ok(new { database, version });
        }

        return Results.Problem("No rows returned from database.");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Database connectivity check failed");
        return Results.Problem($"Database connectivity check failed: {ex.Message}");
    }
})
.WithName("GetDatabaseHealth");

app.Run();