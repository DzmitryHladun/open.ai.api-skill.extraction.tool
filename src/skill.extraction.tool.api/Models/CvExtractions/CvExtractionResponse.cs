namespace Skill.Extraction.Tool.Api.Models.CvExtractions;

/// <summary>Data extracted from a CV, meant to pre-fill the create-user form.</summary>
public sealed record CvExtractionResponse
{
    public required string Email { get; init; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public required IReadOnlyList<ExtractedSkillResponse> Skills { get; init; }
}

public sealed record ExtractedSkillResponse(string Name, decimal? Confidence);
