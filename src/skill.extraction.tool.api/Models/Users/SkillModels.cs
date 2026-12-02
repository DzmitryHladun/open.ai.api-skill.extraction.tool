using Skill.Extraction.Tool.Api.Entities.Users;

namespace Skill.Extraction.Tool.Api.Models.Users;

public sealed record SkillInput
{
    public required string Name { get; init; }

    /// <summary>Defaults to <see cref="SkillSource.Manual"/>.</summary>
    public SkillSource? Source { get; init; }

    /// <summary>0..1; usually only set for skills that came from CV extraction.</summary>
    public decimal? Confidence { get; init; }
}

public sealed record SkillResponse(string Name, SkillSource Source, decimal? Confidence);
