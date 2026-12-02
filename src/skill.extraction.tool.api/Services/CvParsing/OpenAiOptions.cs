using System.ComponentModel.DataAnnotations;

namespace Skill.Extraction.Tool.Api.Services.CvParsing;

public sealed class OpenAiOptions
{
    public const string SectionName = "OpenAI";

    [Required(AllowEmptyStrings = false)]
    public string ApiKey { get; set; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    public string Model { get; set; } = string.Empty;

    [Required, Url]
    public string BaseUrl { get; set; } = "https://api.openai.com/v1";

    /// <summary>Optional; omitted from the request when null (GPT-5 reasoning models reject it).</summary>
    [Range(0.0, 2.0)]
    public double? Temperature { get; set; }

    public OpenAiResilienceOptions Resilience { get; set; } = new();
}

public sealed class OpenAiResilienceOptions
{
    /// <summary>Timeout for a single attempt.</summary>
    public int AttemptTimeoutSeconds { get; set; } = 60;

    /// <summary>Timeout across all attempts, including retry delays.</summary>
    public int TotalTimeoutSeconds { get; set; } = 150;

    public int MaxRetryAttempts { get; set; } = 2;
}
