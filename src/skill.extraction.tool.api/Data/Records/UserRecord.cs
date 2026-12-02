using Skill.Extraction.Tool.Api.Entities.Users;

namespace Skill.Extraction.Tool.Api.Data.Records;

public sealed class UserRecord
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public Guid Version { get; set; }
    public List<UserSkillRecord> Skills { get; set; } = [];

    /// <summary>Copies scalar fields; skills are resolved against the catalog by the repository.</summary>
    public void CopyFrom(User user)
    {
        Id = user.Id;
        Email = user.Email;
        FirstName = user.FirstName;
        LastName = user.LastName;
        CreatedAtUtc = user.CreatedAtUtc;
        UpdatedAtUtc = user.UpdatedAtUtc;
        Version = user.Version;
    }

    /// <summary>Requires <see cref="Skills"/> and each <see cref="UserSkillRecord.Skill"/> to be loaded.</summary>
    public User ToEntity()
        => User.Load(
            Id,
            Email,
            FirstName,
            LastName,
            DateTime.SpecifyKind(CreatedAtUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(UpdatedAtUtc, DateTimeKind.Utc),
            Version,
            Skills.Select(skill => new UserSkill(skill.Skill.Name, skill.Source, skill.Confidence)));
}
