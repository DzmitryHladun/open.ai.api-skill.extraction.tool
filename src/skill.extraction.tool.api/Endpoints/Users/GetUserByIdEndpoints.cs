using Skill.Extraction.Tool.Api.Models.Users;
using Skill.Extraction.Tool.Api.Interfaces;

namespace Skill.Extraction.Tool.Api.Endpoints.Users;

public static class GetUserByIdEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/{id:guid}", async (Guid id, IUserService service, HttpResponse response, CancellationToken cancellationToken) =>
        {
            var user = await service.GetByIdAsync(id, cancellationToken);

            if (user is null)
            {
                return Results.NotFound();
            }

            UserETag.Write(response, user.Version);
            return Results.Ok(user);
        })
        .WithName("GetUserById")
        .Produces<UserResponse>()
        .Produces(StatusCodes.Status404NotFound);
    }
}
