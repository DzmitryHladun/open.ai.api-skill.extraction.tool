using System.Net;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Skill.Extraction.Tool.Tests.Support;

namespace Skill.Extraction.Tool.Tests.Api;

/// <summary>Unsafe or incomplete configuration must stop the app at startup, not on first use.</summary>
[TestClass]
public sealed class StartupConfigurationTests
{
    private static Exception StartupFailure(TestApiFactory factory)
    {
        try
        {
            factory.CreateClient().Dispose();
        }
        catch (Exception ex)
        {
            return ex;
        }

        throw new AssertFailedException("The app started, but it should have refused to.");
    }

    private static IEnumerable<Exception> Chain(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            yield return current;

            if (current is AggregateException aggregate)
            {
                foreach (var inner in aggregate.InnerExceptions.SelectMany(Chain))
                {
                    yield return inner;
                }
            }
        }
    }

    [TestMethod]
    public void AuthBypassOutsideDevelopment_FailsStartup()
    {
        using var factory = new TestApiFactory("Production", new Dictionary<string, string?>
        {
            ["Auth:DisableInDevelopment"] = "true"
        });

        var failure = StartupFailure(factory);

        Assert.IsTrue(
            Chain(failure).Any(ex => ex is InvalidOperationException && ex.Message.Contains("Auth:DisableInDevelopment")),
            failure.ToString());
    }

    [TestMethod]
    public void MissingOpenAiApiKey_FailsStartup()
    {
        using var factory = new TestApiFactory(settings: new Dictionary<string, string?> { ["OpenAI:ApiKey"] = "" });

        var failure = StartupFailure(factory);

        Assert.IsTrue(
            Chain(failure).Any(ex => ex is OptionsValidationException && ex.Message.Contains("ApiKey")),
            failure.ToString());
    }

    [TestMethod]
    public void InvalidResilienceSettings_FailStartup()
    {
        using var factory = new TestApiFactory(settings: new Dictionary<string, string?>
        {
            ["OpenAI:Resilience:AttemptTimeoutSeconds"] = "60",
            ["OpenAI:Resilience:TotalTimeoutSeconds"] = "30"
        });

        var failure = StartupFailure(factory);

        Assert.IsTrue(Chain(failure).Any(ex => ex is OptionsValidationException), failure.ToString());
    }

    [TestMethod]
    public async Task AuthBypassInDevelopment_AllowsAnonymousCalls()
    {
        using var factory = new TestApiFactory("Development", new Dictionary<string, string?>
        {
            ["Auth:DisableInDevelopment"] = "true"
        });

        var response = await factory.CreateClient().GetAsync("/users");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task OpenApiDocument_IsServedOnlyInDevelopment()
    {
        using var development = new TestApiFactory("Development", new Dictionary<string, string?>
        {
            ["Auth:DisableInDevelopment"] = "true"
        });
        using var testing = new TestApiFactory();

        var developmentResponse = await development.CreateClient().GetAsync("/openapi/v1.json");
        var testingResponse = await testing.CreateAuthenticatedClient().GetAsync("/openapi/v1.json");

        Assert.AreEqual(HttpStatusCode.OK, developmentResponse.StatusCode);
        StringAssert.Contains(await developmentResponse.Content.ReadAsStringAsync(), "/cv-extractions");
        Assert.AreEqual(HttpStatusCode.NotFound, testingResponse.StatusCode);
    }
}
