using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Skill.Extraction.Tool.Api.Services.CvParsing;

/// <summary>Instruments for CV extraction latency and token usage (cost tracking).</summary>
public sealed class CvParserMetrics
{
    public const string MeterName = "SkillExtraction.CvParser";

    private readonly Histogram<double> _duration;
    private readonly Counter<long> _inputTokens;
    private readonly Counter<long> _outputTokens;

    public CvParserMetrics(IMeterFactory meterFactory)
    {
        var meter = meterFactory.Create(MeterName);
        _duration = meter.CreateHistogram<double>("cv_extraction.duration", unit: "s", description: "Duration of CV extraction calls.");
        _inputTokens = meter.CreateCounter<long>("cv_extraction.input_tokens", unit: "{token}", description: "Input tokens billed for CV extraction.");
        _outputTokens = meter.CreateCounter<long>("cv_extraction.output_tokens", unit: "{token}", description: "Output tokens billed for CV extraction.");
    }

    public void Record(TimeSpan duration, string model, bool success, long? inputTokens, long? outputTokens)
    {
        var tags = new TagList
        {
            { "model", model },
            { "prompt_version", CvExtractionPrompt.Version },
            { "outcome", success ? "success" : "failure" }
        };

        _duration.Record(duration.TotalSeconds, tags);

        if (inputTokens is { } input)
        {
            _inputTokens.Add(input, tags);
        }

        if (outputTokens is { } output)
        {
            _outputTokens.Add(output, tags);
        }
    }
}
