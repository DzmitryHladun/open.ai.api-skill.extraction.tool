using Skill.Extraction.Tool.Api.Interfaces;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Skill.Extraction.Tool.Api.Common.Errors;
using Skill.Extraction.Tool.Api.Entities.Users;

namespace Skill.Extraction.Tool.Api.Services.CvParsing;

/// <summary>
/// Extracts CV data with the OpenAI Responses API. The PDF is sent inline (base64), so no copy
/// is stored in OpenAI file storage. BaseAddress, auth header and resilience are configured on
/// the typed HttpClient at registration.
/// </summary>
public sealed class CvParser(
    HttpClient httpClient,
    IOptions<OpenAiOptions> options,
    CvParserMetrics metrics,
    ILogger<CvParser> logger) : ICvParser
{
    internal const string ResponsesPath = "responses";
    private const int MaxLoggedBodyLength = 2048;
    private const string GenericFailureMessage = "The CV extraction service failed. Try again later.";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly OpenAiOptions _options = options.Value;

    public async Task<CvParsingResult> ParseAsync(ReadOnlyMemory<byte> pdf, string fileName, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        long? inputTokens = null;
        long? outputTokens = null;
        var success = false;

        try
        {
            using var content = new StringContent(CreateRequestBody(pdf, fileName).ToJsonString(), System.Text.Encoding.UTF8, "application/json");
            using var response = await httpClient.PostAsync(ResponsesPath, content, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "OpenAI request failed with status {StatusCode}. Body: {Body}",
                    (int)response.StatusCode,
                    Truncate(responseBody));
                throw new ExternalServiceException(GenericFailureMessage);
            }

            var parsed = ParseResponse(responseBody, out inputTokens, out outputTokens);
            success = true;
            return parsed;
        }
        finally
        {
            stopwatch.Stop();
            metrics.Record(stopwatch.Elapsed, _options.Model, success, inputTokens, outputTokens);
            logger.LogInformation(
                "CV extraction finished: success={Success}, model={Model}, promptVersion={PromptVersion}, durationMs={DurationMs}, inputTokens={InputTokens}, outputTokens={OutputTokens}",
                success, _options.Model, CvExtractionPrompt.Version, stopwatch.ElapsedMilliseconds, inputTokens, outputTokens);
        }
    }

    private CvParsingResult ParseResponse(string responseBody, out long? inputTokens, out long? outputTokens)
    {
        inputTokens = null;
        outputTokens = null;

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(responseBody);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "OpenAI response was not valid JSON. Body: {Body}", Truncate(responseBody));
            throw new ExternalServiceException(GenericFailureMessage, ex);
        }

        using (document)
        {
            var root = document.RootElement;

            if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
            {
                inputTokens = TryGetInt64(usage, "input_tokens");
                outputTokens = TryGetInt64(usage, "output_tokens");
            }

            if (root.TryGetProperty("status", out var status)
                && status.ValueKind == JsonValueKind.String
                && status.GetString() is { } statusText
                && statusText != "completed")
            {
                logger.LogWarning("OpenAI response status was {Status}.", statusText);
                throw new ExternalServiceException(GenericFailureMessage);
            }

            var (text, refusal) = ExtractOutput(root);

            if (refusal is not null)
            {
                logger.LogWarning("OpenAI refused CV extraction: {Refusal}", Truncate(refusal));
                throw new UnprocessableContentException("The CV could not be processed.");
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                logger.LogWarning("OpenAI response did not contain output text.");
                throw new ExternalServiceException(GenericFailureMessage);
            }

            AiResult? aiResult;
            try
            {
                aiResult = JsonSerializer.Deserialize<AiResult>(text, JsonOptions);
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "OpenAI output did not match the extraction schema.");
                throw new ExternalServiceException(GenericFailureMessage, ex);
            }

            if (aiResult is null)
            {
                logger.LogWarning("OpenAI output was empty JSON.");
                throw new ExternalServiceException(GenericFailureMessage);
            }

            return new CvParsingResult(
                NullIfBlank(aiResult.Email),
                NullIfBlank(aiResult.FirstName),
                NullIfBlank(aiResult.LastName),
                NormalizeSkills(aiResult.Skills));
        }
    }

    private JsonObject CreateRequestBody(ReadOnlyMemory<byte> pdf, string fileName)
    {
        var body = new JsonObject
        {
            ["model"] = _options.Model,
            ["input"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["content"] = new JsonArray(
                    new JsonObject
                    {
                        ["type"] = "input_file",
                        ["filename"] = string.IsNullOrWhiteSpace(fileName) ? "cv.pdf" : Path.GetFileName(fileName),
                        ["file_data"] = $"data:application/pdf;base64,{Convert.ToBase64String(pdf.Span)}"
                    },
                    new JsonObject
                    {
                        ["type"] = "input_text",
                        ["text"] = CvExtractionPrompt.Text
                    })
            }),
            ["text"] = new JsonObject
            {
                ["format"] = new JsonObject
                {
                    ["type"] = "json_schema",
                    ["name"] = CvExtractionPrompt.SchemaName,
                    ["strict"] = true,
                    ["schema"] = CvExtractionPrompt.Schema()
                }
            }
        };

        if (_options.Temperature is { } temperature)
        {
            body["temperature"] = temperature;
        }

        return body;
    }

    private static (string? Text, string? Refusal) ExtractOutput(JsonElement root)
    {
        if (!root.TryGetProperty("output", out var output) || output.ValueKind != JsonValueKind.Array)
        {
            return (null, null);
        }

        foreach (var item in output.EnumerateArray())
        {
            if (!item.TryGetProperty("content", out var contentArray) || contentArray.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var content in contentArray.EnumerateArray())
            {
                var type = content.TryGetProperty("type", out var typeElement) ? typeElement.GetString() : null;

                if (type == "output_text" && content.TryGetProperty("text", out var text))
                {
                    return (text.GetString(), null);
                }

                if (type == "refusal" && content.TryGetProperty("refusal", out var refusal))
                {
                    return (null, refusal.GetString() ?? "refused");
                }
            }
        }

        return (null, null);
    }

    private static IReadOnlyList<ExtractedSkill> NormalizeSkills(IEnumerable<AiSkill?>? skills)
    {
        if (skills is null)
        {
            return [];
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var normalized = new List<ExtractedSkill>();

        foreach (var skill in skills)
        {
            var name = skill?.Name?.Trim();

            // Skip entries the domain would reject rather than failing the whole extraction.
            if (string.IsNullOrEmpty(name) || name.Length > SkillName.MaxLength)
            {
                continue;
            }

            if (seen.Add(SkillName.Normalize(name)))
            {
                normalized.Add(new ExtractedSkill(name, NormalizeConfidence(skill!.Confidence)));
            }
        }

        return normalized;
    }

    private static decimal? NormalizeConfidence(double? confidence)
        => confidence is null || double.IsNaN(confidence.Value)
            ? null
            : Math.Round((decimal)Math.Clamp(confidence.Value, 0d, 1d), 2, MidpointRounding.AwayFromZero);

    private static long? TryGetInt64(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.TryGetInt64(out var number) ? number : null;

    private static string? NullIfBlank(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string Truncate(string value)
        => value.Length <= MaxLoggedBodyLength ? value : value[..MaxLoggedBodyLength] + "…";

    private sealed class AiResult
    {
        public string? Email { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public List<AiSkill?>? Skills { get; set; }
    }

    private sealed class AiSkill
    {
        public string? Name { get; set; }
        public double? Confidence { get; set; }
    }
}
