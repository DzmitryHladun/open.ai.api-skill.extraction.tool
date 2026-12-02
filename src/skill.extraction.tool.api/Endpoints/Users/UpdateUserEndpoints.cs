using Skill.Extraction.Tool.Api.Models.Users;
using Skill.Extraction.Tool.Api.Interfaces;

namespace Skill.Extraction.Tool.Api.Endpoints.Users;

public static class UpdateUserEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPut("/{id:guid}", async (
            Guid id,
            UpdateUserRequest request,
            IUserService service,
            HttpRequest httpRequest,
            HttpResponse httpResponse,
            CancellationToken cancellationToken) =>
        {
            var expectedVersion = UserETag.ReadIfMatch(httpRequest);
            var user = await service.UpdateAsync(id, request, expectedVersion, cancellationToken);

            if (user is null)
            {
                return Results.NotFound();
            }

            UserETag.Write(httpResponse, user.Version);
            return Results.Ok(user);
        })
        .WithName("UpdateUser")
        .WithDescription("Requires an If-Match header with the ETag returned by GET /users/{id}.")
        .Produces<UserResponse>()
        .Produces(StatusCodes.Status404NotFound)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status409Conflict)
        .ProducesProblem(StatusCodes.Status412PreconditionFailed)
        .ProducesProblem(StatusCodes.Status428PreconditionRequired);
    }
}
