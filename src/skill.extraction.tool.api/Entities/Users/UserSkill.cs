namespace Skill.Extraction.Tool.Api.Entities.Users;

public enum SkillSource : byte
{
    Manual = 0,
    CvExtraction = 1
}

/// <summary>A skill held by a user, with where it came from and how confident the extraction was.</summary>
public sealed record UserSkill(string Name, SkillSource Source, decimal? Confidence);

public static class SkillName
{
    public const int MaxLength = 128;

    /// <summary>
    /// Catalog key for a skill name. Must stay in sync with the SQL used by the
    /// SkillCatalogAndConcurrency migration: UPPER(LTRIM(RTRIM(Name))).
    /// </summary>
    public static string Normalize(string name) => name.Trim().ToUpperInvariant();
}
