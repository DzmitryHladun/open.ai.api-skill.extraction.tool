using Skill.Extraction.Tool.Api.Interfaces;
using Skill.Extraction.Tool.Api.Models;
using Skill.Extraction.Tool.Api.Models.Users;
using Skill.Extraction.Tool.Api.Services.Users;

namespace Skill.Extraction.Tool.Api.Endpoints.Users;

public static class ListUsersEndpoints
{
    public static void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/", async (
            IUserService service,
            CancellationToken cancellationToken,
            int? pageSize,
            string? cursor,
            string? search,
            string? skill) =>
        {
            var page = await service.ListAsync(pageSize, cursor, search, skill, cancellationToken);
            return Results.Ok(page);
        })
        .WithName("ListUsers")
        .WithDescription($"Keyset-paged list ordered by creation time. pageSize defaults to {UserService.DefaultPageSize} (max {UserService.MaxPageSize}).")
        .Produces<PagedResponse<UserResponse>>()
        .ProducesValidationProblem();
    }
}
