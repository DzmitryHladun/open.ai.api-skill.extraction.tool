using Microsoft.Net.Http.Headers;
using Skill.Extraction.Tool.Api.Common.Errors;

namespace Skill.Extraction.Tool.Api.Endpoints.Users;

/// <summary>Maps the user's concurrency version to and from HTTP entity tags.</summary>
internal static class UserETag
{
    public static string Format(Guid version) => $"\"{version:N}\"";

    public static void Write(HttpResponse response, Guid version)
        => response.Headers.ETag = Format(version);

    /// <summary>
    /// Reads the version from If-Match. Throws 428 when the header is missing and
    /// 412 when it cannot match any version (weak or malformed tags).
    /// </summary>
    public static Guid ReadIfMatch(HttpRequest request)
    {
        var header = request.Headers.IfMatch.ToString();

        if (string.IsNullOrWhiteSpace(header))
        {
            throw new PreconditionRequiredException("The If-Match header is required. Use the ETag from GET /users/{id}.");
        }

        if (EntityTagHeaderValue.TryParseList([header], out var tags)
            && tags.Count == 1
            && !tags[0].IsWeak
            && Guid.TryParseExact(tags[0].Tag.ToString().Trim('"'), "N", out var version))
        {
            return version;
        }

        throw new PreconditionFailedException("The If-Match header does not match the current version.");
    }
}
