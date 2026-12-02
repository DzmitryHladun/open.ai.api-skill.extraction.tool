using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Skill.Extraction.Tool.Api.Common.Errors;
using Skill.Extraction.Tool.Api.Endpoints.Users;
using Skill.Extraction.Tool.Api.Models;
using Skill.Extraction.Tool.Api.Models.CvExtractions;
using Skill.Extraction.Tool.Api.Models.Users;
using Skill.Extraction.Tool.Api.Services.CvParsing;
using Skill.Extraction.Tool.Tests.Support;

namespace Skill.Extraction.Tool.Tests.Api;

[TestClass]
public sealed class ApiTests
{
    private static TestApiFactory _factory = null!;

    [ClassInitialize]
    public static void ClassInitialize(TestContext _) => _factory = new TestApiFactory();

    [ClassCleanup]
    public static void ClassCleanup() => _factory.Dispose();

    [TestInitialize]
    public void ResetParser()
    {
        _factory.CvParser.Throw = null;
        _factory.CvParser.Result = new CvParsingResult("person@example.com", "Alex", "Rivers", [new ExtractedSkill("C#", 0.9m)]);
    }

    private static string UniqueEmail() => $"{Guid.NewGuid():N}@example.com";

    private static object CreateBody(string email) => new
    {
        email,
        firstName = "Jane",
        lastName = "Doe",
        skills = new object[] { new { name = "Azure" }, new { name = "C#", source = "CvExtraction", confidence = 0.8 } }
    };

    private static async Task<ProblemDetails> ReadProblemAsync(HttpResponseMessage response)
    {
        Assert.AreEqual("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return (await response.Content.ReadFromJsonAsync<ProblemDetails>())!;
    }

    private static MultipartFormDataContent PdfForm(byte[] content, string fileName = "cv.pdf")
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    [TestMethod]
    public async Task Users_WithoutToken_Returns401()
    {
        var response = await _factory.CreateClient().GetAsync("/users");

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task HealthLive_IsAnonymous()
    {
        var response = await _factory.CreateClient().GetAsync("/health/live");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task HealthReady_ChecksDatabase()
    {
        var response = await _factory.CreateClient().GetAsync("/health/ready");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [TestMethod]
    public async Task CreateUser_ReturnsCreatedWithETag_AndDuplicateEmailReturns409()
    {
        var client = _factory.CreateAuthenticatedClient();
        var email = UniqueEmail();

        var created = await client.PostAsJsonAsync("/users", CreateBody(email));
        var duplicate = await client.PostAsJsonAsync("/users", CreateBody(email));

        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        var user = (await created.Content.ReadFromJsonAsync<UserResponse>(JsonOptions))!;
        Assert.AreEqual($"\"{user.Version:N}\"", created.Headers.ETag?.ToString());
        Assert.AreEqual(2, user.Skills.Count);

        Assert.AreEqual(HttpStatusCode.Conflict, duplicate.StatusCode);
        var problem = await ReadProblemAsync(duplicate);
        Assert.AreEqual("A user with this email already exists.", problem.Detail);
    }

    [TestMethod]
    public async Task CreateUser_InvalidEmail_Returns400Problem()
    {
        var response = await _factory.CreateAuthenticatedClient().PostAsJsonAsync("/users", CreateBody("not-an-email"));

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.AreEqual("Email format is invalid.", (await ReadProblemAsync(response)).Detail);
    }

    [TestMethod]
    public async Task UpdateUser_EnforcesIfMatch()
    {
        var client = _factory.CreateAuthenticatedClient();
        var email = UniqueEmail();
        var created = await client.PostAsJsonAsync("/users", CreateBody(email));
        var user = (await created.Content.ReadFromJsonAsync<UserResponse>(JsonOptions))!;
        var etag = created.Headers.ETag!.ToString();
        var update = new { email, firstName = "Janet", lastName = "Doe" };

        // Missing If-Match.
        var missing = await client.PutAsJsonAsync($"/users/{user.Id}", update);
        Assert.AreEqual(HttpStatusCode.PreconditionRequired, missing.StatusCode);

        // Correct If-Match.
        var ok = await SendPutAsync(client, user.Id, update, etag);
        Assert.AreEqual(HttpStatusCode.OK, ok.StatusCode);
        Assert.AreNotEqual(etag, ok.Headers.ETag?.ToString());

        // Reusing the old ETag is now stale.
        var stale = await SendPutAsync(client, user.Id, update, etag);
        Assert.AreEqual(HttpStatusCode.PreconditionFailed, stale.StatusCode);
        await ReadProblemAsync(stale);
    }

    [TestMethod]
    public async Task ListUsers_ReturnsPageEnvelope()
    {
        var client = _factory.CreateAuthenticatedClient();
        await client.PostAsJsonAsync("/users", CreateBody(UniqueEmail()));
        await client.PostAsJsonAsync("/users", CreateBody(UniqueEmail()));

        var page = await client.GetFromJsonAsync<PagedResponse<UserResponse>>("/users?pageSize=1", JsonOptions);
        var badPageSize = await client.GetAsync("/users?pageSize=1000");

        Assert.IsNotNull(page);
        Assert.AreEqual(1, page.Items.Count);
        Assert.IsNotNull(page.NextCursor);
        Assert.AreEqual(HttpStatusCode.BadRequest, badPageSize.StatusCode);
    }

    [TestMethod]
    public async Task CvExtraction_ValidPdf_ReturnsExtractedData()
    {
        var response = await _factory.CreateAuthenticatedClient()
            .PostAsync("/cv-extractions", PdfForm(Encoding.ASCII.GetBytes("%PDF-1.7 test")));

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<CvExtractionResponse>(JsonOptions))!;
        Assert.AreEqual("person@example.com", body.Email);
        Assert.AreEqual(new ExtractedSkillResponse("C#", 0.9m), body.Skills.Single());
    }

    [TestMethod]
    public async Task CvExtraction_NotAPdf_Returns400()
    {
        var response = await _factory.CreateAuthenticatedClient()
            .PostAsync("/cv-extractions", PdfForm(Encoding.ASCII.GetBytes("plain text")));

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.AreEqual("The file is not a valid PDF.", (await ReadProblemAsync(response)).Detail);
    }

    [TestMethod]
    public async Task CvExtraction_UpstreamFailure_Returns502WithGenericMessage()
    {
        _factory.CvParser.Throw = new ExternalServiceException("The CV extraction service failed. Try again later.");

        var response = await _factory.CreateAuthenticatedClient()
            .PostAsync("/cv-extractions", PdfForm(Encoding.ASCII.GetBytes("%PDF-1.7 test")));

        Assert.AreEqual(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.AreEqual("The CV extraction service failed. Try again later.", (await ReadProblemAsync(response)).Detail);
    }

    [TestMethod]
    public async Task CvExtraction_UnexpectedError_Returns500WithoutDetails()
    {
        _factory.CvParser.Throw = new InvalidOperationException("internal secret");

        var response = await _factory.CreateAuthenticatedClient()
            .PostAsync("/cv-extractions", PdfForm(Encoding.ASCII.GetBytes("%PDF-1.7 test")));

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.IsFalse(body.Contains("secret", StringComparison.OrdinalIgnoreCase), body);
    }

    [TestMethod]
    public async Task CvExtraction_FileTooLarge_IsRejectedBeforeParsing()
    {
        var large = new byte[7 * 1024 * 1024];
        "%PDF-"u8.CopyTo(large);
        var callsBefore = _factory.CvParser.Calls;

        var response = await _factory.CreateAuthenticatedClient().PostAsync("/cv-extractions", PdfForm(large));

        // Kestrel answers 413 (request size limit). TestServer has no request size limit,
        // so here the multipart length limit rejects the body with 400 instead.
        CollectionAssert.Contains(new[] { HttpStatusCode.RequestEntityTooLarge, HttpStatusCode.BadRequest }, response.StatusCode);
        Assert.AreEqual(callsBefore, _factory.CvParser.Calls);
    }

    [TestMethod]
    public async Task CvExtraction_IsRateLimitedPerUser()
    {
        var client = _factory.CreateAuthenticatedClient();
        var statuses = new List<HttpStatusCode>();

        for (var i = 0; i <= TestApiFactory.CvExtractionPermitLimit; i++)
        {
            var response = await client.PostAsync("/cv-extractions", PdfForm(Encoding.ASCII.GetBytes("%PDF-1.7 test")));
            statuses.Add(response.StatusCode);
        }

        Assert.IsTrue(statuses.Take(TestApiFactory.CvExtractionPermitLimit).All(status => status == HttpStatusCode.OK), string.Join(", ", statuses));
        Assert.AreEqual(HttpStatusCode.TooManyRequests, statuses[^1]);

        // A different user still has their own budget.
        var other = await _factory.CreateAuthenticatedClient()
            .PostAsync("/cv-extractions", PdfForm(Encoding.ASCII.GetBytes("%PDF-1.7 test")));
        Assert.AreEqual(HttpStatusCode.OK, other.StatusCode);
    }

    [TestMethod]
    public async Task CvExtraction_RateLimited_ReturnsProblemWithRetryAfter()
    {
        var client = _factory.CreateAuthenticatedClient();
        HttpResponseMessage? response = null;

        for (var i = 0; i <= TestApiFactory.CvExtractionPermitLimit; i++)
        {
            response = await client.PostAsync("/cv-extractions", PdfForm(Encoding.ASCII.GetBytes("%PDF-1.7 test")));
        }

        Assert.AreEqual(HttpStatusCode.TooManyRequests, response!.StatusCode);
        Assert.IsNotNull(response.Headers.RetryAfter, "Clients need Retry-After to back off.");
        Assert.AreEqual("Too many CV extractions. Try again later.", (await ReadProblemAsync(response)).Detail);
    }

    [TestMethod]
    public async Task CvExtraction_WithoutFile_Returns400()
    {
        var response = await _factory.CreateAuthenticatedClient()
            .PostAsync("/cv-extractions", new MultipartFormDataContent { { new StringContent("x"), "notAFile" } });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.AreEqual("File is required.", (await ReadProblemAsync(response)).Detail);
    }

    [TestMethod]
    public async Task CvExtraction_WithoutToken_Returns401AndNeverCallsParser()
    {
        var callsBefore = _factory.CvParser.Calls;

        var response = await _factory.CreateClient()
            .PostAsync("/cv-extractions", PdfForm(Encoding.ASCII.GetBytes("%PDF-1.7 test")));

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.AreEqual(callsBefore, _factory.CvParser.Calls);
    }

    [TestMethod]
    public async Task CvExtraction_MissingNameInCv_Returns422()
    {
        _factory.CvParser.Result = new CvParsingResult("person@example.com", null, "Rivers", []);

        var response = await _factory.CreateAuthenticatedClient()
            .PostAsync("/cv-extractions", PdfForm(Encoding.ASCII.GetBytes("%PDF-1.7 test")));

        Assert.AreEqual(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.AreEqual("Could not find a first name in the CV.", (await ReadProblemAsync(response)).Detail);
    }

    [TestMethod]
    public async Task GetUser_ReturnsUserWithETag_And404WhenMissing()
    {
        var client = _factory.CreateAuthenticatedClient();
        var created = await client.PostAsJsonAsync("/users", CreateBody(UniqueEmail()));
        var user = (await created.Content.ReadFromJsonAsync<UserResponse>(JsonOptions))!;

        var found = await client.GetAsync($"/users/{user.Id}");
        var missing = await client.GetAsync($"/users/{Guid.NewGuid()}");

        Assert.AreEqual(HttpStatusCode.OK, found.StatusCode);
        Assert.AreEqual(created.Headers.ETag?.ToString(), found.Headers.ETag?.ToString());
        Assert.AreEqual(user.Email, (await found.Content.ReadFromJsonAsync<UserResponse>(JsonOptions))!.Email);
        Assert.AreEqual(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [TestMethod]
    public async Task GetUser_NonGuidId_Returns404()
    {
        var response = await _factory.CreateAuthenticatedClient().GetAsync("/users/not-a-guid");

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task DeleteUser_Returns204ThenGoneAnd404()
    {
        var client = _factory.CreateAuthenticatedClient();
        var created = await client.PostAsJsonAsync("/users", CreateBody(UniqueEmail()));
        var user = (await created.Content.ReadFromJsonAsync<UserResponse>(JsonOptions))!;

        var deleted = await client.DeleteAsync($"/users/{user.Id}");
        var fetched = await client.GetAsync($"/users/{user.Id}");
        var deletedAgain = await client.DeleteAsync($"/users/{user.Id}");

        Assert.AreEqual(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, fetched.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, deletedAgain.StatusCode);
    }

    [TestMethod]
    public async Task UpdateUser_UnknownId_Returns404()
    {
        var response = await SendPutAsync(
            _factory.CreateAuthenticatedClient(),
            Guid.NewGuid(),
            new { email = UniqueEmail(), firstName = "A", lastName = "B" },
            UserETag.Format(Guid.NewGuid()));

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task UpdateUser_WeakETag_Returns412()
    {
        var client = _factory.CreateAuthenticatedClient();
        var email = UniqueEmail();
        var created = await client.PostAsJsonAsync("/users", CreateBody(email));
        var user = (await created.Content.ReadFromJsonAsync<UserResponse>(JsonOptions))!;

        var response = await SendPutAsync(client, user.Id, new { email, firstName = "A", lastName = "B" }, "W/" + UserETag.Format(user.Version));

        Assert.AreEqual(HttpStatusCode.PreconditionFailed, response.StatusCode);
    }

    [TestMethod]
    public async Task UpdateUser_EmailOfAnotherUser_Returns409()
    {
        var client = _factory.CreateAuthenticatedClient();
        var takenEmail = UniqueEmail();
        await client.PostAsJsonAsync("/users", CreateBody(takenEmail));
        var created = await client.PostAsJsonAsync("/users", CreateBody(UniqueEmail()));
        var user = (await created.Content.ReadFromJsonAsync<UserResponse>(JsonOptions))!;

        var response = await SendPutAsync(client, user.Id, new { email = takenEmail, firstName = "A", lastName = "B" }, created.Headers.ETag!.ToString());

        Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
    }

    [TestMethod]
    public async Task ListUsers_FollowingNextCursor_VisitsEveryUserOnce()
    {
        var client = _factory.CreateAuthenticatedClient();
        var marker = Guid.NewGuid().ToString("N")[..8];
        var expected = new List<Guid>();

        for (var i = 0; i < 5; i++)
        {
            var created = await client.PostAsJsonAsync("/users", CreateBody($"{marker}-{i}@example.com"));
            expected.Add((await created.Content.ReadFromJsonAsync<UserResponse>(JsonOptions))!.Id);
        }

        var seen = new List<Guid>();
        string? cursor = null;

        do
        {
            var url = $"/users?pageSize=2&search={marker}" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
            var page = (await client.GetFromJsonAsync<PagedResponse<UserResponse>>(url, JsonOptions))!;
            seen.AddRange(page.Items.Select(user => user.Id));
            cursor = page.NextCursor;
        }
        while (cursor is not null && seen.Count < 20);

        CollectionAssert.AreEqual(expected, seen, "Pages follow creation order without gaps or repeats.");
    }

    [TestMethod]
    public async Task ListUsers_InvalidCursor_Returns400()
    {
        var response = await _factory.CreateAuthenticatedClient().GetAsync("/users?cursor=garbage!!");

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.AreEqual("cursor is invalid.", (await ReadProblemAsync(response)).Detail);
    }

    [TestMethod]
    public async Task ListUsers_SkillFilter_IgnoresCaseAndWhitespace()
    {
        var client = _factory.CreateAuthenticatedClient();
        var skill = $"Skill{Guid.NewGuid():N}"[..20];
        var email = UniqueEmail();
        await client.PostAsJsonAsync("/users", new { email, firstName = "A", lastName = "B", skills = new[] { new { name = skill } } });

        var page = await client.GetFromJsonAsync<PagedResponse<UserResponse>>(
            $"/users?skill={Uri.EscapeDataString($"  {skill.ToLowerInvariant()} ")}", JsonOptions);

        Assert.AreEqual(email, page!.Items.Single().Email);
    }

    [TestMethod]
    public async Task Json_SerializesEnumsAsStrings()
    {
        var response = await _factory.CreateAuthenticatedClient().PostAsJsonAsync("/users", CreateBody(UniqueEmail()));
        var raw = await response.Content.ReadAsStringAsync();

        StringAssert.Contains(raw, "\"source\":\"CvExtraction\"");
        StringAssert.Contains(raw, "\"source\":\"Manual\"");
    }

    [TestMethod]
    public async Task CreateUser_UnknownSkillSource_Returns400()
    {
        var response = await _factory.CreateAuthenticatedClient().PostAsJsonAsync("/users", new
        {
            email = UniqueEmail(),
            firstName = "A",
            lastName = "B",
            skills = new[] { new { name = "C#", source = "Telepathy" } }
        });

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [TestMethod]
    public async Task Root_IsAnonymous()
    {
        var response = await _factory.CreateClient().GetAsync("/");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    private static Task<HttpResponseMessage> SendPutAsync(HttpClient client, Guid id, object body, string ifMatch)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, $"/users/{id}") { Content = JsonContent.Create(body) };
        request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        return client.SendAsync(request);
    }
}
