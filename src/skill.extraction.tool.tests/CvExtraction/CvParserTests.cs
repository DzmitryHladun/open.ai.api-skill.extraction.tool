using System.Diagnostics.Metrics;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Skill.Extraction.Tool.Api.Common.Errors;
using Skill.Extraction.Tool.Api.Services.CvParsing;

namespace Skill.Extraction.Tool.Tests.CvExtraction;

[TestClass]
public sealed class CvParserTests
{
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7 test");

    private StubHandler _handler = null!;
    private ServiceProvider _services = null!;
    private CvParser _parser = null!;

    [TestInitialize]
    public void Initialize()
    {
        _handler = new StubHandler();
        _services = new ServiceCollection().AddMetrics().BuildServiceProvider();

        _parser = NewParser();
    }

    [TestCleanup]
    public void Cleanup() => _services.Dispose();

    private CvParser NewParser(double? temperature = null)
        => new(
            new HttpClient(_handler) { BaseAddress = new Uri("https://openai.test/v1/") },
            Options.Create(new OpenAiOptions
            {
                ApiKey = "test-key",
                Model = "test-model",
                BaseUrl = "https://openai.test/v1",
                Temperature = temperature
            }),
            new CvParserMetrics(_services.GetRequiredService<IMeterFactory>()),
            NullLogger<CvParser>.Instance);

    private const string ValidOutput = """{"email":"a@b.com","firstName":"A","lastName":"B","skills":[]}""";

    [TestMethod]
    public async Task ParseAsync_ConfiguredTemperature_IsSent()
    {
        _handler.Respond(HttpStatusCode.OK, SuccessBody(ValidOutput));

        await NewParser(temperature: 0.2).ParseAsync(Pdf, "cv.pdf", CancellationToken.None);

        Assert.AreEqual(0.2, JsonNode.Parse(_handler.Requests[0].Body)!["temperature"]!.GetValue<double>());
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("../../etc/passwd.pdf")]
    public async Task ParseAsync_FileName_IsSanitized(string fileName)
    {
        _handler.Respond(HttpStatusCode.OK, SuccessBody(ValidOutput));

        await _parser.ParseAsync(Pdf, fileName, CancellationToken.None);

        var sent = JsonNode.Parse(_handler.Requests[0].Body)!["input"]![0]!["content"]![0]!["filename"]!.GetValue<string>();
        Assert.IsFalse(sent.Contains('/') || sent.Contains('\\'), sent);
        Assert.IsFalse(string.IsNullOrWhiteSpace(sent));
    }

    [TestMethod]
    [DataRow("incomplete")]
    [DataRow("failed")]
    public async Task ParseAsync_NotCompleted_ThrowsExternalServiceException(string status)
    {
        var body = JsonNode.Parse(SuccessBody(ValidOutput))!;
        body["status"] = status;
        _handler.Respond(HttpStatusCode.OK, body.ToJsonString());

        await Assert.ThrowsExactlyAsync<ExternalServiceException>(() =>
            _parser.ParseAsync(Pdf, "cv.pdf", CancellationToken.None));
    }

    [TestMethod]
    [DataRow("""{"status":"completed"}""", "no output array")]
    [DataRow("""{"status":"completed","output":[]}""", "empty output")]
    [DataRow("""{"status":"completed","output":[{"content":[{"type":"output_text","text":"  "}]}]}""", "blank text")]
    [DataRow("""{"status":"completed","output":[{"content":[{"type":"output_text","text":"null"}]}]}""", "JSON null")]
    [DataRow("not json at all", "body is not JSON")]
    public async Task ParseAsync_UnusableBody_ThrowsExternalServiceException(string body, string reason)
    {
        _handler.Respond(HttpStatusCode.OK, body);

        await Assert.ThrowsExactlyAsync<ExternalServiceException>(() =>
            _parser.ParseAsync(Pdf, "cv.pdf", CancellationToken.None), reason);
    }

    [TestMethod]
    public async Task ParseAsync_MissingUsage_StillSucceeds()
    {
        var body = JsonNode.Parse(SuccessBody(ValidOutput))!.AsObject();
        body.Remove("usage");
        _handler.Respond(HttpStatusCode.OK, body.ToJsonString());

        var result = await _parser.ParseAsync(Pdf, "cv.pdf", CancellationToken.None);

        Assert.AreEqual("a@b.com", result.Email);
    }

    [TestMethod]
    public async Task ParseAsync_SkipsSkillNamesTooLongForTheDomain()
    {
        var longName = new string('x', 129);
        _handler.Respond(HttpStatusCode.OK, SuccessBody(
            $$"""{"email":"a@b.com","firstName":"A","lastName":"B","skills":[{"name":"{{longName}}","confidence":1},{"name":"Go","confidence":null}]}"""));

        var result = await _parser.ParseAsync(Pdf, "cv.pdf", CancellationToken.None);

        CollectionAssert.AreEqual(new[] { new ExtractedSkill("Go", null) }, result.Skills.ToList());
    }

    [TestMethod]
    public async Task ParseAsync_Failure_RecordsDurationWithFailureOutcome()
    {
        var outcomes = new List<string?>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == CvParserMetrics.MeterName && instrument.Name == "cv_extraction.duration")
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<double>((_, _, tags, _) =>
        {
            foreach (var tag in tags)
            {
                if (tag.Key == "outcome")
                {
                    outcomes.Add(tag.Value as string);
                }
            }
        });
        listener.Start();

        _handler.Respond(HttpStatusCode.ServiceUnavailable, "{}");

        await Assert.ThrowsExactlyAsync<ExternalServiceException>(() =>
            _parser.ParseAsync(Pdf, "cv.pdf", CancellationToken.None));

        CollectionAssert.AreEqual(new[] { "failure" }, outcomes);
    }

    private static string SuccessBody(string outputJson, int inputTokens = 1200, int outputTokens = 80)
        => new JsonObject
        {
            ["status"] = "completed",
            ["output"] = new JsonArray(new JsonObject
            {
                ["type"] = "message",
                ["content"] = new JsonArray(new JsonObject { ["type"] = "output_text", ["text"] = outputJson })
            }),
            ["usage"] = new JsonObject { ["input_tokens"] = inputTokens, ["output_tokens"] = outputTokens }
        }.ToJsonString();

    [TestMethod]
    public async Task ParseAsync_SendsPdfInlineWithStrictSchema_AndNeverUsesFilesApi()
    {
        _handler.Respond(HttpStatusCode.OK, SuccessBody("""{"email":"a@b.com","firstName":"A","lastName":"B","skills":[]}"""));

        await _parser.ParseAsync(Pdf, "my cv.pdf", CancellationToken.None);

        Assert.AreEqual(1, _handler.Requests.Count);
        var (uri, body) = _handler.Requests[0];
        Assert.AreEqual("https://openai.test/v1/responses", uri.ToString());

        var json = JsonNode.Parse(body)!;
        var file = json["input"]![0]!["content"]![0]!;
        Assert.AreEqual("input_file", file["type"]!.GetValue<string>());
        Assert.AreEqual("my cv.pdf", file["filename"]!.GetValue<string>());
        Assert.AreEqual($"data:application/pdf;base64,{Convert.ToBase64String(Pdf)}", file["file_data"]!.GetValue<string>());
        Assert.AreEqual("json_schema", json["text"]!["format"]!["type"]!.GetValue<string>());
        Assert.IsTrue(json["text"]!["format"]!["strict"]!.GetValue<bool>());
        Assert.IsNull(json["temperature"], "Temperature is omitted unless configured.");
        Assert.IsFalse(_handler.Requests.Any(request => request.Uri.AbsolutePath.Contains("/files")));
    }

    [TestMethod]
    public async Task ParseAsync_NormalizesFieldsAndSkills()
    {
        _handler.Respond(HttpStatusCode.OK, SuccessBody("""
            {"email":" a@b.com ","firstName":"  ","lastName":null,
             "skills":[{"name":" C# ","confidence":0.934},{"name":"c#","confidence":0.5},{"name":"","confidence":1},{"name":"SQL","confidence":1.7}]}
            """));

        var result = await _parser.ParseAsync(Pdf, "cv.pdf", CancellationToken.None);

        Assert.AreEqual("a@b.com", result.Email);
        Assert.IsNull(result.FirstName);
        Assert.IsNull(result.LastName);
        CollectionAssert.AreEqual(
            new[] { new ExtractedSkill("C#", 0.93m), new ExtractedSkill("SQL", 1m) },
            result.Skills.ToList());
    }

    [TestMethod]
    public async Task ParseAsync_UpstreamError_ThrowsWithoutLeakingBody()
    {
        _handler.Respond(HttpStatusCode.InternalServerError, """{"error":{"message":"secret upstream detail sk-123"}}""");

        var ex = await Assert.ThrowsExactlyAsync<ExternalServiceException>(() =>
            _parser.ParseAsync(Pdf, "cv.pdf", CancellationToken.None));

        Assert.IsFalse(ex.Message.Contains("secret", StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual(502, ex.StatusCode);
    }

    [TestMethod]
    public async Task ParseAsync_OutputNotJson_ThrowsExternalServiceException()
    {
        _handler.Respond(HttpStatusCode.OK, SuccessBody("this is not json"));

        await Assert.ThrowsExactlyAsync<ExternalServiceException>(() =>
            _parser.ParseAsync(Pdf, "cv.pdf", CancellationToken.None));
    }

    [TestMethod]
    public async Task ParseAsync_Refusal_ThrowsUnprocessable()
    {
        var body = new JsonObject
        {
            ["status"] = "completed",
            ["output"] = new JsonArray(new JsonObject
            {
                ["content"] = new JsonArray(new JsonObject { ["type"] = "refusal", ["refusal"] = "I can't help with that." })
            })
        }.ToJsonString();
        _handler.Respond(HttpStatusCode.OK, body);

        await Assert.ThrowsExactlyAsync<UnprocessableContentException>(() =>
            _parser.ParseAsync(Pdf, "cv.pdf", CancellationToken.None));
    }

    [TestMethod]
    public async Task ParseAsync_RecordsTokenUsage()
    {
        var recorded = new Dictionary<string, long>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == CvParserMetrics.MeterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, _, _) =>
            recorded[instrument.Name] = recorded.GetValueOrDefault(instrument.Name) + value);
        listener.Start();

        _handler.Respond(HttpStatusCode.OK, SuccessBody("""{"email":"a@b.com","firstName":"A","lastName":"B","skills":[]}""", inputTokens: 321, outputTokens: 45));

        await _parser.ParseAsync(Pdf, "cv.pdf", CancellationToken.None);

        Assert.AreEqual(321, recorded["cv_extraction.input_tokens"]);
        Assert.AreEqual(45, recorded["cv_extraction.output_tokens"]);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private HttpStatusCode _status = HttpStatusCode.OK;
        private string _body = "{}";

        public List<(Uri Uri, string Body)> Requests { get; } = [];

        public void Respond(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add((request.RequestUri!, body));
            return new HttpResponseMessage(_status) { Content = new StringContent(_body, Encoding.UTF8, "application/json") };
        }
    }
}
