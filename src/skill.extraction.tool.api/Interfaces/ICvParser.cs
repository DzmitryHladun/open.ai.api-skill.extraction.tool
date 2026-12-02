using Skill.Extraction.Tool.Api.Services.CvParsing;

namespace Skill.Extraction.Tool.Api.Interfaces;

public interface ICvParser
{
    /// <summary>
    /// Extracts candidate data from a PDF. Throws <see cref="Common.Errors.ExternalServiceException"/>
    /// when the extraction service fails or returns an unusable response.
    /// </summary>
    Task<CvParsingResult> ParseAsync(ReadOnlyMemory<byte> pdf, string fileName, CancellationToken cancellationToken);
}
