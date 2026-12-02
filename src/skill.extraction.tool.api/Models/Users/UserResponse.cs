namespace Skill.Extraction.Tool.Api.Models.Users;

public sealed record UserResponse
{
    public required Guid Id { get; init; }
    public required string Email { get; init; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public required IReadOnlyList<SkillResponse> Skills { get; init; }
    public required DateTime CreatedAtUtc { get; init; }
    public required DateTime UpdatedAtUtc { get; init; }

    /// <summary>Concurrency token; send it back in the If-Match header when updating.</summary>
    public required Guid Version { get; init; }
}
