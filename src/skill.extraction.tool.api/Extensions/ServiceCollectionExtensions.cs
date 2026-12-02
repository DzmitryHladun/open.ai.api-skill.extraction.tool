using Skill.Extraction.Tool.Api.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Skill.Extraction.Tool.Api.Data;
using Skill.Extraction.Tool.Api.Repositories.Users;
using Skill.Extraction.Tool.Api.Services.CvExtraction;
using Skill.Extraction.Tool.Api.Services.CvParsing;
using Skill.Extraction.Tool.Api.Services.Users;

namespace Skill.Extraction.Tool.Api.Extensions;

public static class ServiceCollectionExtensions
{
    public const string ReadyTag = "ready";

    public static IServiceCollection AddApiCors(this IServiceCollection services, IConfiguration configuration)
    {
        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        services.AddCors(options =>
        {
            options.AddDefaultPolicy(policy =>
                policy.WithOrigins(origins)
                    .WithHeaders("Content-Type", "Authorization", "If-Match")
                    .WithExposedHeaders("ETag", "Location", "Retry-After")
                    .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS"));
        });

        return services;
    }

    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("SkillExtractionDb");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Connection string 'SkillExtractionDb' is not configured.");
        }

        services.AddDbContext<SkillExtractionDbContext>(options =>
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));

        services.AddHealthChecks()
            .AddDbContextCheck<SkillExtractionDbContext>(tags: [ReadyTag]);

        return services;
    }

    public static IServiceCollection AddUsers(this IServiceCollection services)
    {
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUserService, UserService>();
        return services;
    }

    public static IServiceCollection AddCvExtraction(this IServiceCollection services)
    {
        services.AddOptions<OpenAiOptions>()
            .BindConfiguration(OpenAiOptions.SectionName)
            .ValidateDataAnnotations()
            .Validate(
                options => options.Resilience is { AttemptTimeoutSeconds: > 0, MaxRetryAttempts: >= 1 }
                    && options.Resilience.TotalTimeoutSeconds >= options.Resilience.AttemptTimeoutSeconds,
                "OpenAI:Resilience requires AttemptTimeoutSeconds > 0, MaxRetryAttempts >= 1 and TotalTimeoutSeconds >= AttemptTimeoutSeconds.")
            .ValidateOnStart();

        services.AddSingleton<CvParserMetrics>();
        services.AddScoped<ICvExtractionService, CvExtractionService>();

        services.AddHttpClient<ICvParser, CvParser>((serviceProvider, client) =>
            {
                var options = serviceProvider.GetRequiredService<IOptions<OpenAiOptions>>().Value;
                client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
                client.DefaultRequestHeaders.Authorization = new("Bearer", options.ApiKey);
                // The resilience pipeline owns timeouts; keep HttpClient's own timeout out of its way.
                client.Timeout = TimeSpan.FromSeconds(options.Resilience.TotalTimeoutSeconds + 30);
            })
            .AddStandardResilienceHandler()
            .Configure((HttpStandardResilienceOptions resilience, IServiceProvider serviceProvider) =>
            {
                var settings = serviceProvider.GetRequiredService<IOptions<OpenAiOptions>>().Value.Resilience;
                var attemptTimeout = TimeSpan.FromSeconds(settings.AttemptTimeoutSeconds);

                resilience.AttemptTimeout.Timeout = attemptTimeout;
                resilience.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(settings.TotalTimeoutSeconds);
                resilience.Retry.MaxRetryAttempts = settings.MaxRetryAttempts;
                // Polly requires the sampling window to be at least twice the attempt timeout.
                resilience.CircuitBreaker.SamplingDuration = attemptTimeout * 2;
            });

        return services;
    }

    public static IServiceCollection AddObservability(this IServiceCollection services, IConfiguration configuration)
    {
        var openTelemetry = services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("skill-extraction-api"))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddMeter(CvParserMetrics.MeterName));

        // Export only when a collector is configured, so local runs don't try to reach localhost:4317.
        if (!string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            openTelemetry.UseOtlpExporter();
        }

        return services;
    }
}
