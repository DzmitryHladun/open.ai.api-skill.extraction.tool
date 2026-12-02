using Skill.Extraction.Tool.Api.Models;
using Skill.Extraction.Tool.Api.Models.Users;

namespace Skill.Extraction.Tool.Api.Interfaces;

public interface IUserService
{
    Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);
    Task<UserResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResponse<UserResponse>> ListAsync(int? pageSize, string? cursor, string? search, string? skill, CancellationToken cancellationToken);
    Task<UserResponse?> UpdateAsync(Guid id, UpdateUserRequest request, Guid expectedVersion, CancellationToken cancellationToken);
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
