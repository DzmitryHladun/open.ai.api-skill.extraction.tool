using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Polly.CircuitBreaker;
using Polly.Timeout;
using Skill.Extraction.Tool.Api.Common.Errors;

namespace Skill.Extraction.Tool.Tests.Common;

[TestClass]
public sealed class GlobalExceptionHandlerTests
{
    private ServiceProvider _services = null!;

    [TestInitialize]
    public void Initialize()
        => _services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();

    [TestCleanup]
    public void Cleanup() => _services.Dispose();

    private async Task<(int Status, JsonElement Body)> HandleAsync(Exception exception)
    {
        var context = new DefaultHttpContext { RequestServices = _services };
        context.Request.Path = "/users";
        context.Response.Body = new MemoryStream();

        var handler = new GlobalExceptionHandler(
            _services.GetRequiredService<IProblemDetailsService>(),
            NullLogger<GlobalExceptionHandler>.Instance);

        var handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);
        Assert.IsTrue(handled, "The handler must always produce a response.");

        context.Response.Body.Position = 0;
        using var document = await JsonDocument.ParseAsync(context.Response.Body);
        return (context.Response.StatusCode, document.RootElement.Clone());
    }

    public static IEnumerable<object[]> ApiExceptions =>
    [
        [new ValidationFailedException("Email is required."), 400],
        [new ConflictException("A user with this email already exists."), 409],
        [new PreconditionFailedException("stale"), 412],
        [new PreconditionRequiredException("If-Match required"), 428],
        [new UnprocessableContentException("No email in CV."), 422],
        [new ExternalServiceException("Upstream failed."), 502]
    ];

    [TestMethod]
    [DynamicData(nameof(ApiExceptions))]
    public async Task ApiException_UsesItsStatusAndMessage(Exception exception, int expectedStatus)
    {
        var (status, body) = await HandleAsync(exception);

        Assert.AreEqual(expectedStatus, status);
        Assert.AreEqual(expectedStatus, body.GetProperty("status").GetInt32());
        Assert.AreEqual(exception.Message, body.GetProperty("detail").GetString());
        Assert.AreEqual("/users", body.GetProperty("instance").GetString());
    }

    public static IEnumerable<object[]> InfrastructureExceptions =>
    [
        [new TimeoutRejectedException("attempt timed out after 60s"), 504],
        [new BrokenCircuitException("circuit is open"), 503],
        [new HttpRequestException("No such host is known. (api.openai.com:443)"), 502],
        [new InvalidOperationException("Sequence contains no elements at internal secret path"), 500]
    ];

    [TestMethod]
    [DynamicData(nameof(InfrastructureExceptions))]
    public async Task InfrastructureException_MapsStatusWithoutLeakingInternals(Exception exception, int expectedStatus)
    {
        var (status, body) = await HandleAsync(exception);

        Assert.AreEqual(expectedStatus, status);
        var detail = body.GetProperty("detail").GetString();
        Assert.IsFalse(string.IsNullOrWhiteSpace(detail));
        Assert.AreNotEqual(exception.Message, detail, "Internal exception messages must not reach the caller.");
    }

    [TestMethod]
    public async Task BadHttpRequest_KeepsFrameworkStatus()
    {
        var (status, _) = await HandleAsync(new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge));

        Assert.AreEqual(413, status);
    }
}
