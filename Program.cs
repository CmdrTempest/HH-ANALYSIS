using hh_analysis.Data;
using hh_analysis.Dtos;
using hh_analysis.Mappers;
using hh_analysis.Models;
using hh_analysis.Models.Scaffold;
using hh_analysis.Options;
using hh_analysis.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services
    .AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection("Jwt"))
    .ValidateDataAnnotations()
    .ValidateOnStart();

var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>();
if (jwtOptions is null)
{
    throw new InvalidOperationException("Jwt configuration section 'Jwt' is missing.");
}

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
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = ClaimTypes.NameIdentifier,
            RoleClaimType = ClaimTypes.Role
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = options.DefaultPolicy;
});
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
app.UseAuthentication();
app.UseAuthorization();

var auth = app.MapGroup("/auth");

auth.MapPost("/register", async (
    RegisterRequest request,
    ApplicationDbContext db,
    IPasswordHasher<User> passwordHasher,
    JwtTokenService tokenService) =>
{
    var email = request.Email.Trim().ToLowerInvariant();
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(request.Password))
    {
        return Results.BadRequest(new { message = "Email and password are required." });
    }

    var exists = await db.Users.AsNoTracking().AnyAsync(u => u.Email == email);
    if (exists)
    {
        return Results.Conflict(new { message = "Email already registered." });
    }

    var user = new User
    {
        UserId = Guid.NewGuid(),
        Email = email,
        CreatedAt = DateTime.UtcNow
    };
    user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

    db.Users.Add(user);
    await db.SaveChangesAsync();

    var token = tokenService.CreateAccessToken(user);
    return Results.Ok(new AuthResponse(user.UserId, user.Email, token.AccessToken, token.ExpiresAt));
}).AllowAnonymous().WithName("Register");

auth.MapPost("/login", async (
    LoginRequest request,
    ApplicationDbContext db,
    IPasswordHasher<User> passwordHasher,
    JwtTokenService tokenService) =>
{
    var email = request.Email.Trim().ToLowerInvariant();
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(request.Password))
    {
        return Results.BadRequest(new { message = "Email and password are required." });
    }

    var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);
    if (user is null)
    {
        return Results.Unauthorized();
    }

    var verify = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
    if (verify == PasswordVerificationResult.Failed)
    {
        return Results.Unauthorized();
    }

    if (verify == PasswordVerificationResult.SuccessRehashNeeded)
    {
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        await db.SaveChangesAsync();
    }

    var token = tokenService.CreateAccessToken(user);
    return Results.Ok(new AuthResponse(user.UserId, user.Email, token.AccessToken, token.ExpiresAt));
}).AllowAnonymous().WithName("Login");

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

api.MapGet("/me", (ClaimsPrincipal principal) =>
{
    var userIdStr = principal.FindFirstValue(ClaimTypes.NameIdentifier);
    var email = principal.FindFirstValue(ClaimTypes.Email);

    if (!Guid.TryParse(userIdStr, out var userId) || string.IsNullOrWhiteSpace(email))
    {
        return Results.Unauthorized();
    }

    return Results.Ok(new { userId, email });
}).RequireAuthorization().WithName("GetMe");


var crawlerGroup = app.MapGroup("/crawler").RequireAuthorization();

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