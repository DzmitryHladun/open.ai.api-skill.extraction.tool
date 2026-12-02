namespace Skill.Extraction.Tool.Api.Data.Records;

/// <summary>Skill catalog entry, shared by all users holding the skill.</summary>
public sealed class SkillRecord
{
    public Guid Id { get; set; }

    /// <summary>Display name, as first seen.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Catalog key; see <see cref="Entities.Users.SkillName.Normalize"/>.</summary>
    public string NormalizedName { get; set; } = string.Empty;
}
