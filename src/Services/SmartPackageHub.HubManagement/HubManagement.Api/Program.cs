using Autofac;
using Autofac.Extensions.DependencyInjection;
using SmartPackageHub.Common.Extension;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using SmartPackageHub.HubManagement.Infrastructure;
using BankingApp.AccountManagement.Infrastructure.AutofacModules;
using SmartPackageHub.HubManagement.Infrastructure.AutofacModules;
using System.Threading.RateLimiting;
using SmartPackageHub.HubManagement.Api;
using SmartPackageHub.Common.Services.FeatureFlags.Abstractions;
using SmartPackageHub.Common.Services.FeatureFlags.Services;
using HubManagement.Workers;
using HubManagement.Api.SeedDataModel;
using System.IO.Compression;
using HubManagement.Application.Intake.Services;
using SmartPackageHub.Common.ConfigOptions;
using Serilog;
using Serilog.Events;
using SmartPackageHub.HubManagement.Api.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

// Layered config (later wins):
//   appsettings.json
//   → appsettings.{Environment}.json
//   → appsettings.{Environment}.Secrets.json  (gitignored; copy from *.Secrets.json.example)
//   → environment variables / Docker Compose .env
//   → user secrets (Development; enabled via UserSecretsId in the csproj)
builder.Configuration.AddJsonFile(
    $"appsettings.{builder.Environment.EnvironmentName}.Secrets.json",
    optional: true,
    reloadOnChange: true);
global::SmartPackageHub.HubManagement.Api.IntegrationTestHostConfiguration.Apply(builder.Configuration);

var services = builder.Services;
// Add services to the container.
builder.AddHostLogging();
services.AddWebHostInfrastructure(builder.Configuration, "HubManagementService");
services.AddExceptionHandler<UnhandledExceptionHandler>();
services.AddProblemDetails();
services.AddSingleton<OperationalErrorCounter>();
services.AddHostedService<OpsMonitorWorker>();
services.AddApiVersioning(ApiVersions.V2);
services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString;
    options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
    options.JsonSerializerOptions.DefaultIgnoreCondition =
        System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
});

services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(
        ["application/json", "application/problem+json"]);
});
services.Configure<BrotliCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});
services.Configure<GzipCompressionProviderOptions>(options =>
{
    options.Level = CompressionLevel.Fastest;
});

var headers = new[] { "X-Operation", "X-Resource", "X-Total-Count" };
services.AddEndpointsApiExplorer();
services.AddRedis(builder.Configuration);
services.AddMemoryCache();
services.AddHttpContextAccessor();
services.AddSingleton(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var maxConcurrent = Math.Max(1, config.GetValue("PhotoUpload:MaxConcurrent", 32));
    var timeoutSeconds = Math.Max(1, config.GetValue("PhotoUpload:QueueTimeoutSeconds", 90));
    return new PhotoUploadConcurrencyGate(maxConcurrent, TimeSpan.FromSeconds(timeoutSeconds));
});
builder.WebHost.ConfigureKestrel(options =>
{
    // Photo uploads are large. Do not abort a queued staff upload for a slow body read.
    options.Limits.MinRequestBodyDataRate = null;
});

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
services.AddAuthorization();
var connectionString = builder.Configuration["DbContextSettings:ConnectionString"];
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Database connection string is missing. Configure DbContextSettings:ConnectionString in user secrets, " +
        "appsettings.Development.Secrets.json, or the DbContextSettings__ConnectionString environment variable.");
}
services.AddDbContextPool<HubDbContext>(opts =>
{
    opts.UseNpgsql(connectionString);
});
services.AddSingleton<IntakeNotificationChannel>();
services.AddParcelPhotoStore(builder.Configuration);
services.AddOutboundMessaging(builder.Configuration);
services.AddHubManagementWorkers();
services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("otp-sms", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                // Local/dev MFA + resident OTP testing shares this bucket per IP.
                PermitLimit = 40,
                Window = TimeSpan.FromMinutes(15),
                QueueLimit = 0
            }));
    options.AddPolicy("sms-webhook", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 120,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});
services.Configure<FeatureFlagsOptions>(builder.Configuration.GetSection(FeatureFlagsOptions.SectionName));
services.Configure<AuthOptions>(
    builder.Configuration.GetSection(AuthOptions.SectionName));
services.Configure<AnalyticsRollupOptions>(
    builder.Configuration.GetSection(AnalyticsRollupOptions.SectionName));
services.Configure<ResidentSupportOptions>(
    builder.Configuration.GetSection(ResidentSupportOptions.SectionName));
services.Configure<ConsentNoticeOptions>(
    builder.Configuration.GetSection(ConsentNoticeOptions.SectionName));
services.Configure<DataRightsOptions>(
    builder.Configuration.GetSection(DataRightsOptions.SectionName));
services.Configure<RetentionPurgeOptions>(
    builder.Configuration.GetSection(RetentionPurgeOptions.SectionName));
services.Configure<OtpRetentionPurgeOptions>(
    builder.Configuration.GetSection(OtpRetentionPurgeOptions.SectionName));
services.Configure<OpsJobAlertOptions>(
    builder.Configuration.GetSection(OpsJobAlertOptions.SectionName));
services.AddSingleton<IFeatureFlags, FeatureFlagsService>();
services.AddSingleton<HubManagement.Application.Auth.Services.PlatformAdminSessionStore>();
services.AddSingleton<HubManagement.Application.Auth.Services.StaffSessionStore>();
services.AddSingleton<HubManagement.Application.Auth.Services.ResidentSessionStore>();

services.AddSwaggerDocs();
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy("Application is running"))
    .AddNpgSql(connectionString);

var corsOriginUrl = builder.Configuration["CorsOrigin"] ?? throw new InvalidOperationException("CorsOrigin section was not found");
services
   .AddCors(options =>
   {
       options.AddPolicy("AllowOrigin",
                    builder => builder.WithOrigins(corsOriginUrl) //url here need to change from http to https if we are doing ssl communication
                             .AllowAnyHeader()
                             .AllowAnyMethod()
                         .AllowCredentials()
                         .WithExposedHeaders(headers));
   });

services.AddHsts(options =>
{
    options.Preload = true;
    options.IncludeSubDomains = true;
    options.MaxAge = TimeSpan.FromDays(365);
});

builder.Host.UseServiceProviderFactory(new AutofacServiceProviderFactory()).ConfigureContainer<ContainerBuilder>((hostContext, container) =>
{
    container.RegisterModule(new ApplicationModule());
    container.RegisterModule(new InfrastructureModule());
});
var app = builder.Build();
string seedDataDirectory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SeedData");
if (!Directory.Exists(seedDataDirectory))
{
    seedDataDirectory = Path.Combine(Directory.GetCurrentDirectory(), "SeedData");
}

// Only platform.admin is seeded; societies and other entities are created via admin portal.
var seedFileTypes = new Dictionary<string, Type>(StringComparer.Ordinal)
{
    ["Users.json"] = typeof(UserSeed)
};


try
{
    app.Seed(JsonSeedDataLoader.LoadMultipleSeedData(seedDataDirectory, seedFileTypes));
}
catch (Exception ex)
{
    Console.WriteLine($"Seed data was not applied: {ex.Message}");
    if (args.Contains("--seed-only", StringComparer.OrdinalIgnoreCase))
        throw;
}

if (args.Contains("--seed-only", StringComparer.OrdinalIgnoreCase))
    return;


// Configure the HTTP request pipeline.
app.UseMiddleware<SmartPackageHub.HubManagement.Api.Middleware.CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseSerilogRequestLogging(options =>
{
    options.GetLevel = static (httpContext, _, exception) =>
    {
        if (httpContext.Request.Path.StartsWithSegments("/healthz", StringComparison.OrdinalIgnoreCase) ||
            httpContext.Request.Path.StartsWithSegments("/liveness", StringComparison.OrdinalIgnoreCase))
        {
            return LogEventLevel.Verbose;
        }

        if (exception is not null || httpContext.Response.StatusCode >= StatusCodes.Status500InternalServerError)
        {
            return LogEventLevel.Error;
        }

        return httpContext.Response.StatusCode >= StatusCodes.Status400BadRequest
            ? LogEventLevel.Warning
            : LogEventLevel.Information;
    };
    options.EnrichDiagnosticContext = static (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("CorrelationId", CorrelationId.Resolve(httpContext));
        diagnosticContext.Set("TraceId", System.Diagnostics.Activity.Current?.TraceId.ToString() ?? string.Empty);
    };
});
app.UseSwaggerDocs();
app.UseResponseCompression();

app.UseCors(options =>
{
    options.AllowAnyMethod()
           .AllowAnyHeader()
           .AllowAnyOrigin()
           .WithExposedHeaders("Content-Disposition", CorrelationId.HeaderName);
});
//This is Required when we are doing ssl communication
app.UseRouting();
app.UseRateLimiter();
app.UseMiddleware<SmartPackageHub.HubManagement.Api.Middleware.DefaultDenySessionMiddleware>();
app.UseMiddleware<SmartPackageHub.HubManagement.Api.Middleware.PhotoUploadConcurrencyMiddleware>();
app.UseMiddleware<SmartPackageHub.HubManagement.Api.Middleware.SocietyAccessBlockMiddleware>();
app.UseMiddleware<SmartPackageHub.HubManagement.Api.Middleware.ResidentConsentBlockMiddleware>();
app.UseAuthorization();
app.MapHealthChecks("healthz");
app.MapHealthChecks("liveness", new HealthCheckOptions
{
    Predicate = r => r.Name.Contains("self", StringComparison.Ordinal)
});
app.MapControllers();
if (string.Equals(Environment.GetEnvironmentVariable("SPH_INTEGRATION_TESTS"), "1", StringComparison.Ordinal))
{
    app.MapGet("/__integration/throw", static void () => throw new InvalidOperationException("integration boom"));
}

await app.RunAsync().ConfigureAwait(false);

/// <summary>Exposes the implicit Program class to WebApplicationFactory integration tests.</summary>
public partial class Program
{
    /// <summary>Keeps the generated entry-point type from being constructed outside the host.</summary>
    protected Program()
    {
    }
}

