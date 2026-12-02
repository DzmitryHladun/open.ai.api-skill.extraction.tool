using Skill.Extraction.Tool.Api.Common.Paging;

namespace Skill.Extraction.Tool.Api.Repositories.Users;

/// <param name="PageSize">Number of items to return (already validated by the caller).</param>
/// <param name="After">Keyset position to continue after, or null for the first page.</param>
/// <param name="Search">Optional substring matched against email, first name and last name.</param>
/// <param name="Skill">Optional skill name; matched against the catalog's normalized name.</param>
public sealed record UserQuery(int PageSize, Cursor? After = null, string? Search = null, string? Skill = null);
