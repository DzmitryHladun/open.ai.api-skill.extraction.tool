namespace Skill.Extraction.Tool.Api.Services.CvParsing;

/// <summary>Raw extraction output. Fields are null when the model could not find them.</summary>
public sealed record CvParsingResult(
    string? Email,
    string? FirstName,
    string? LastName,
    IReadOnlyList<ExtractedSkill> Skills);

/// <param name="Name">Skill name as found in the CV.</param>
/// <param name="Confidence">Model's confidence, 0..1.</param>
public sealed record ExtractedSkill(string Name, decimal? Confidence);
