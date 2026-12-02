using Skill.Extraction.Tool.Api.Common.Paging;
using Skill.Extraction.Tool.Api.Entities.Users;
using Skill.Extraction.Tool.Api.Repositories.Users;

namespace Skill.Extraction.Tool.Api.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResult<User>> ListAsync(UserQuery query, CancellationToken cancellationToken);
    Task<bool> EmailExistsAsync(string email, Guid? excludeUserId, CancellationToken cancellationToken);
    Task<User> CreateAsync(User user, CancellationToken cancellationToken);

    /// <summary>
    /// Saves <paramref name="user"/> if the stored version still equals <paramref name="expectedVersion"/>.
    /// Returns null when the user does not exist; throws <see cref="Common.Errors.PreconditionFailedException"/>
    /// when the version no longer matches.
    /// </summary>
    Task<User?> UpdateAsync(User user, Guid expectedVersion, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
