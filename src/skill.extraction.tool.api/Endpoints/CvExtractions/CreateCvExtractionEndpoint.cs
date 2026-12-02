using Skill.Extraction.Tool.Api.Interfaces;
using Microsoft.AspNetCore.Mvc;
using Skill.Extraction.Tool.Api.Common.Errors;
using Skill.Extraction.Tool.Api.Extensions;
using Skill.Extraction.Tool.Api.Models.CvExtractions;
using Skill.Extraction.Tool.Api.Services.CvExtraction;

namespace Skill.Extraction.Tool.Api.Endpoints.CvExtractions;

public static class CreateCvExtractionEndpoint
{
    // File limit plus headroom for multipart boundaries and headers.
    private const long MaxRequestBytes = CvExtractionService.MaxFileSizeBytes + 1024 * 1024;

    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/cv-extractions", async (IFormFile? file, ICvExtractionService service, CancellationToken cancellationToken) =>
        {
            if (file is null)
            {
                throw new ValidationFailedException("File is required.");
            }

            await using var stream = file.OpenReadStream();
            var response = await service.ExtractAsync(stream, file.FileName, file.Length, cancellationToken);
            return Results.Ok(response);
        })
        .WithName("CreateCvExtraction")
        .WithTags("CV extraction")
        .WithDescription("Extracts email, name and skills from a PDF CV (max 5 MB). Nothing is stored.")
        // Bearer-token auth is not sent automatically by browsers, so antiforgery tokens are not needed.
        .DisableAntiforgery()
        .WithMetadata(new RequestSizeLimitAttribute(MaxRequestBytes))
        .WithFormOptions(multipartBodyLengthLimit: MaxRequestBytes)
        .RequireRateLimiting(RateLimitingExtensions.CvExtractionPolicy)
        .Accepts<IFormFile>("multipart/form-data")
        .Produces<CvExtractionResponse>()
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
        .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
        .ProducesProblem(StatusCodes.Status429TooManyRequests)
        .ProducesProblem(StatusCodes.Status502BadGateway)
        .ProducesProblem(StatusCodes.Status503ServiceUnavailable)
        .ProducesProblem(StatusCodes.Status504GatewayTimeout);
    }
}
