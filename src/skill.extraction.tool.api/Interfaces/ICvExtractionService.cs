using Skill.Extraction.Tool.Api.Models.CvExtractions;

namespace Skill.Extraction.Tool.Api.Interfaces;

public interface ICvExtractionService
{
    Task<CvExtractionResponse> ExtractAsync(Stream fileStream, string fileName, long fileSize, CancellationToken cancellationToken);
}
