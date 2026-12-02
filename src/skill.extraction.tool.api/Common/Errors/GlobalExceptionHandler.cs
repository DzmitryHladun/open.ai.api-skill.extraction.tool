using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Skill.Extraction.Tool.Api.Common.Errors;

/// <summary>
/// Maps exceptions to RFC 9457 problem details. Only messages from <see cref="ApiException"/>
/// reach the caller; everything else gets a generic message and is logged.
/// </summary>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, detail) = exception switch
        {
            ApiException api => (api.StatusCode, api.Title, api.Message),
            BadHttpRequestException bad => (bad.StatusCode, "Bad request", "The request could not be read."),
            TimeoutRejectedException => (StatusCodes.Status504GatewayTimeout, "Upstream timeout", "The CV extraction service did not respond in time."),
            BrokenCircuitException => (StatusCodes.Status503ServiceUnavailable, "Upstream unavailable", "The CV extraction service is temporarily unavailable."),
            HttpRequestException => (StatusCodes.Status502BadGateway, "Upstream service error", "The CV extraction service could not be reached."),
            OperationCanceledException when httpContext.RequestAborted.IsCancellationRequested => (499, "Client closed request", "The request was cancelled."),
            _ => (StatusCodes.Status500InternalServerError, "Server error", "An unexpected error occurred.")
        };

        if (status >= 500)
        {
            logger.LogError(exception, "Request {Method} {Path} failed with {StatusCode}",
                httpContext.Request.Method, httpContext.Request.Path, status);
        }
        else
        {
            logger.LogInformation("Request {Method} {Path} rejected with {StatusCode}: {Detail}",
                httpContext.Request.Method, httpContext.Request.Path, status, detail);
        }

        httpContext.Response.StatusCode = status;

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = detail,
                Instance = httpContext.Request.Path
            }
        });
    }
}
