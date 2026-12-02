using Skill.Extraction.Tool.Api.Interfaces;
using Skill.Extraction.Tool.Api.Common.Errors;
using Skill.Extraction.Tool.Api.Common.Paging;
using Skill.Extraction.Tool.Api.Entities.Users;
using Skill.Extraction.Tool.Api.Models;
using Skill.Extraction.Tool.Api.Models.Users;
using Skill.Extraction.Tool.Api.Repositories.Users;

namespace Skill.Extraction.Tool.Api.Services.Users;

public sealed class UserService(IUserRepository repository, TimeProvider timeProvider) : IUserService
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
    private const int MaxFilterLength = 256;

    private const string DuplicateEmailMessage = "A user with this email already exists.";

    public async Task<UserResponse> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var user = User.Create(
            request.Email,
            request.FirstName,
            request.LastName,
            ToDomainSkills(request.Skills),
            timeProvider.GetUtcNow().UtcDateTime);

        if (await repository.EmailExistsAsync(user.Email, excludeUserId: null, cancellationToken))
        {
            throw new ConflictException(DuplicateEmailMessage);
        }

        var created = await repository.CreateAsync(user, cancellationToken);
        return MapToResponse(created);
    }

    public async Task<UserResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await repository.GetByIdAsync(id, cancellationToken);
        return user is null ? null : MapToResponse(user);
    }

    public async Task<PagedResponse<UserResponse>> ListAsync(
        int? pageSize,
        string? cursor,
        string? search,
        string? skill,
        CancellationToken cancellationToken)
    {
        var size = pageSize ?? DefaultPageSize;

        if (size is < 1 or > MaxPageSize)
        {
            throw new ValidationFailedException($"pageSize must be between 1 and {MaxPageSize}.");
        }

        Cursor? after = null;

        if (cursor is not null)
        {
            if (!Cursor.TryDecode(cursor, out var decoded))
            {
                throw new ValidationFailedException("cursor is invalid.");
            }

            after = decoded;
        }

        if (search?.Length > MaxFilterLength || skill?.Length > MaxFilterLength)
        {
            throw new ValidationFailedException($"Filters must be {MaxFilterLength} characters or fewer.");
        }

        var page = await repository.ListAsync(new UserQuery(size, after, search, skill), cancellationToken);
        return new PagedResponse<UserResponse>([.. page.Items.Select(MapToResponse)], page.NextCursor);
    }

    public async Task<UserResponse?> UpdateAsync(
        Guid id,
        UpdateUserRequest request,
        Guid expectedVersion,
        CancellationToken cancellationToken)
    {
        var user = await repository.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return null;
        }

        if (user.Version != expectedVersion)
        {
            throw new PreconditionFailedException("The user was modified by someone else. Reload it and try again.");
        }

        user.Update(
            request.Email,
            request.FirstName,
            request.LastName,
            ToDomainSkills(request.Skills),
            timeProvider.GetUtcNow().UtcDateTime);

        if (await repository.EmailExistsAsync(user.Email, excludeUserId: id, cancellationToken))
        {
            throw new ConflictException(DuplicateEmailMessage);
        }

        var updated = await repository.UpdateAsync(user, expectedVersion, cancellationToken);
        return updated is null ? null : MapToResponse(updated);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
        => repository.DeleteAsync(id, cancellationToken);

    private static IEnumerable<UserSkill>? ToDomainSkills(IEnumerable<SkillInput>? skills)
        => skills?.Select(skill => new UserSkill(
            skill?.Name ?? string.Empty,
            skill?.Source ?? SkillSource.Manual,
            skill?.Confidence));

    private static UserResponse MapToResponse(User user)
        => new()
        {
            Id = user.Id,
            Email = user.Email,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Skills = [.. user.Skills.Select(skill => new SkillResponse(skill.Name, skill.Source, skill.Confidence))],
            CreatedAtUtc = user.CreatedAtUtc,
            UpdatedAtUtc = user.UpdatedAtUtc,
            Version = user.Version
        };
}
