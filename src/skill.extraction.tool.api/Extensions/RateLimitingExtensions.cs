using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Identity.Web;

namespace Skill.Extraction.Tool.Api.Extensions;

public static class RateLimitingExtensions
{
    public const string CvExtractionPolicy = "cv-extraction";

    /// <summary>
    /// Limits the paid CV extraction endpoint per caller: by Entra object id when authenticated,
    /// otherwise by client IP. Configured under <c>RateLimiting:CvExtraction</c>.
    /// </summary>
    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("RateLimiting:CvExtraction");
        var permitLimit = section.GetValue("PermitLimit", 10);
        var window = TimeSpan.FromSeconds(section.GetValue("WindowSeconds", 60));

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(CvExtractionPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    PartitionKey(httpContext),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = window,
                        QueueLimit = 0
                    }));

            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                var problemDetails = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problemDetails.TryWriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many requests",
                        Detail = "Too many CV extractions. Try again later.",
                        Instance = context.HttpContext.Request.Path
                    }
                });
            };
        });

        return services;
    }

    private static string PartitionKey(HttpContext httpContext)
    {
        var user = httpContext.User;

        if (user.Identity?.IsAuthenticated == true)
        {
            var id = user.GetObjectId() ?? user.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!string.IsNullOrEmpty(id))
            {
                return $"user:{id}";
            }
        }

        return $"ip:{httpContext.Connection.RemoteIpAddress}";
    }
}
