namespace Skill.Extraction.Tool.Api.Models.Users;

public sealed record CreateUserRequest
{
    public required string Email { get; init; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public List<SkillInput>? Skills { get; init; }
}
