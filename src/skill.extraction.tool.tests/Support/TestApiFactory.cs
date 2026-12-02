using Skill.Extraction.Tool.Api.Interfaces;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Skill.Extraction.Tool.Api.Data;
using Skill.Extraction.Tool.Api.Services.CvParsing;

namespace Skill.Extraction.Tool.Tests.Support;

/// <summary>
/// Runs the real API pipeline (auth, rate limiting, exception handling) against SQLite,
/// with a test authentication scheme and a fake CV parser.
/// </summary>
public sealed class TestApiFactory(
    string environment = TestApiFactory.DefaultEnvironment,
    IReadOnlyDictionary<string, string?>? settings = null) : WebApplicationFactory<Program>
{
    public const int CvExtractionPermitLimit = 3;

    /// <summary>Not "Development": the auth bypass must stay off so 401s can be tested.</summary>
    public const string DefaultEnvironment = "Testing";

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public FakeCvParser CvParser { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);

        var effectiveSettings = new Dictionary<string, string?>
        {
            ["OpenAI:ApiKey"] = "test-key",
            ["RateLimiting:CvExtraction:PermitLimit"] = CvExtractionPermitLimit.ToString(),
            ["RateLimiting:CvExtraction:WindowSeconds"] = "3600"
        };

        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            effectiveSettings[key] = value;
        }

        // UseSetting is visible while Program.cs is still configuring services; the in-memory
        // source is added last, so it also wins over appsettings.{Environment}.json.
        foreach (var (key, value) in effectiveSettings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(effectiveSettings));

        builder.ConfigureLogging(logging => logging.SetMinimumLevel(LogLevel.Warning));

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<SkillExtractionDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<SkillExtractionDbContext>>();
            _connection.Open();
            services.AddDbContext<SkillExtractionDbContext>(options => options.UseSqlite(_connection));

            services.RemoveAll<ICvParser>();
            services.AddSingleton<ICvParser>(CvParser);

            services.AddAuthentication(TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
        });
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using var scope = host.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SkillExtractionDbContext>().Database.EnsureCreated();

        return host;
    }

    /// <summary>A client authenticated as <paramref name="userObjectId"/>.</summary>
    public HttpClient CreateAuthenticatedClient(string? userObjectId = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Test", userObjectId ?? Guid.NewGuid().ToString());
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (disposing)
        {
            _connection.Dispose();
        }
    }
}

/// <summary>Authenticates "Authorization: Test &lt;object-id&gt;"; anything else is anonymous.</summary>
public sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();

        if (!header.StartsWith(SchemeName + " ", StringComparison.Ordinal))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var objectId = header[(SchemeName.Length + 1)..];
        var identity = new ClaimsIdentity(
            [new Claim("oid", objectId), new Claim(ClaimTypes.NameIdentifier, objectId)],
            SchemeName);

        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}
