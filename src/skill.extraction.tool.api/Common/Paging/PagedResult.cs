namespace Skill.Extraction.Tool.Api.Common.Paging;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, string? NextCursor);
