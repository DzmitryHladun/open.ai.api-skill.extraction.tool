using Skill.Extraction.Tool.Api.Interfaces;
using Skill.Extraction.Tool.Api.Services.CvParsing;

namespace Skill.Extraction.Tool.Tests.Support;

public sealed class FakeCvParser : ICvParser
{
    public CvParsingResult Result { get; set; } = new("person@example.com", "Alex", "Rivers", []);
    public Exception? Throw { get; set; }
    public int Calls { get; private set; }

    public Task<CvParsingResult> ParseAsync(ReadOnlyMemory<byte> pdf, string fileName, CancellationToken cancellationToken)
    {
        Calls++;
        return Throw is null ? Task.FromResult(Result) : Task.FromException<CvParsingResult>(Throw);
    }
}
