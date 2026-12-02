namespace Skill.Extraction.Tool.Api.Models;

/// <param name="Items">The current page.</param>
/// <param name="NextCursor">Pass as <c>cursor</c> to get the next page; null on the last page.</param>
public sealed record PagedResponse<T>(IReadOnlyList<T> Items, string? NextCursor);
