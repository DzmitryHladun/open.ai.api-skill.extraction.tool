using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Identity.Web;

namespace Skill.Extraction.Tool.Api.Extensions;

public static class AuthenticationExtensions
{
    public const string DisableAuthKey = "Auth:DisableInDevelopment";

    /// <summary>
    /// Entra ID bearer-token authentication. Every endpoint requires an authenticated caller unless
    /// it opts out with AllowAnonymous. <c>Auth:DisableInDevelopment</c> lifts that requirement for
    /// local work and is rejected outside the Development environment.
    /// </summary>
    public static WebApplicationBuilder AddApiAuthentication(this WebApplicationBuilder builder)
    {
        var disableAuth = builder.Configuration.GetValue<bool>(DisableAuthKey);

        if (disableAuth && !builder.Environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                $"{DisableAuthKey} is only allowed in the Development environment (current: {builder.Environment.EnvironmentName}).");
        }

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));

        builder.Services.AddAuthorization(options =>
        {
            if (!disableAuth)
            {
                options.FallbackPolicy = new AuthorizationPolicyBuilder()
                    .RequireAuthenticatedUser()
                    .Build();
            }
        });

        return builder;
    }
}
