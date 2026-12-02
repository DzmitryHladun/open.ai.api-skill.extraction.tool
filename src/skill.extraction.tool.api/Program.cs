using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Skill.Extraction.Tool.Api.Common.Errors;
using Skill.Extraction.Tool.Api.Endpoints.CvExtractions;
using Skill.Extraction.Tool.Api.Endpoints.Users;
using Skill.Extraction.Tool.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.AddApiAuthentication();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services
    .AddApiCors(builder.Configuration)
    .AddPersistence(builder.Configuration)
    .AddUsers()
    .AddCvExtraction()
    .AddApiRateLimiting(builder.Configuration)
    .AddObservability(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/", () => "skill.extraction.tool.api").AllowAnonymous().ExcludeFromDescription();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains(ServiceCollectionExtensions.ReadyTag)
}).AllowAnonymous();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

var users = app.MapGroup("/users").WithTags("Users");

CreateUserEndpoints.Map(users);
GetUserByIdEndpoints.Map(users);
ListUsersEndpoints.Map(users);
UpdateUserEndpoints.Map(users);
DeleteUserEndpoints.Map(users);

CreateCvExtractionEndpoint.Map(app);

app.Run();

/// <summary>Entry point; public so integration tests can use WebApplicationFactory.</summary>
public partial class Program;
