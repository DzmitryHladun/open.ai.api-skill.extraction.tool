using Skill.Extraction.Tool.Api.Interfaces;
using Skill.Extraction.Tool.Api.Common.Errors;
using Skill.Extraction.Tool.Api.Models.CvExtractions;
using Skill.Extraction.Tool.Api.Services.CvParsing;

namespace Skill.Extraction.Tool.Api.Services.CvExtraction;

public sealed class CvExtractionService(ICvParser cvParser) : ICvExtractionService
{
    public const long MaxFileSizeBytes = 5 * 1024 * 1024;

    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();

    public async Task<CvExtractionResponse> ExtractAsync(
        Stream fileStream,
        string fileName,
        long fileSize,
        CancellationToken cancellationToken)
    {
        ValidateFileMetadata(fileName, fileSize);

        var pdf = await ReadBoundedAsync(fileStream, cancellationToken);

        if (!pdf.AsSpan().StartsWith(PdfSignature))
        {
            throw new ValidationFailedException("The file is not a valid PDF.");
        }

        var parsed = await cvParser.ParseAsync(pdf, fileName, cancellationToken);

        return new CvExtractionResponse
        {
            Email = Required(parsed.Email, "an email address"),
            FirstName = Required(parsed.FirstName, "a first name"),
            LastName = Required(parsed.LastName, "a last name"),
            Skills = [.. parsed.Skills.Select(skill => new ExtractedSkillResponse(skill.Name, skill.Confidence))]
        };
    }

    private static void ValidateFileMetadata(string fileName, long fileSize)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ValidationFailedException("File name is required.");
        }

        if (fileSize <= 0)
        {
            throw new ValidationFailedException("File is empty.");
        }

        if (fileSize > MaxFileSizeBytes)
        {
            throw new ValidationFailedException("File size must be 5 MB or less.");
        }

        if (!string.Equals(Path.GetExtension(fileName), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            throw new ValidationFailedException("Only PDF files are supported.");
        }
    }

    /// <summary>Reads the stream without trusting the declared size.</summary>
    private static async Task<byte[]> ReadBoundedAsync(Stream stream, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;

        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxFileSizeBytes)
            {
                throw new ValidationFailedException("File size must be 5 MB or less.");
            }

            buffer.Write(chunk, 0, read);
        }

        if (buffer.Length == 0)
        {
            throw new ValidationFailedException("File is empty.");
        }

        return buffer.ToArray();
    }

    private static string Required(string? value, string description)
        => string.IsNullOrWhiteSpace(value)
            ? throw new UnprocessableContentException($"Could not find {description} in the CV.")
            : value;
}
