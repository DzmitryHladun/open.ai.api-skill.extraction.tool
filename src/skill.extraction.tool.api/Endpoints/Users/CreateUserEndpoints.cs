using Skill.Extraction.Tool.Api.Models.Users;
using Skill.Extraction.Tool.Api.Interfaces;

namespace Skill.Extraction.Tool.Api.Endpoints.Users;

public static class CreateUserEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/", async (CreateUserRequest request, IUserService service, HttpResponse response, CancellationToken cancellationToken) =>
        {
            var user = await service.CreateAsync(request, cancellationToken);
            UserETag.Write(response, user.Version);
            return Results.Created($"/users/{user.Id}", user);
        })
        .WithName("CreateUser")
        .Produces<UserResponse>(StatusCodes.Status201Created)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
