using Skill.Extraction.Tool.Api.Interfaces;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Skill.Extraction.Tool.Api.Common.Errors;
using Skill.Extraction.Tool.Api.Common.Paging;
using Skill.Extraction.Tool.Api.Data;
using Skill.Extraction.Tool.Api.Data.Records;
using Skill.Extraction.Tool.Api.Entities.Users;

namespace Skill.Extraction.Tool.Api.Repositories.Users;

public sealed class UserRepository(SkillExtractionDbContext dbContext) : IUserRepository
{
    private const string DuplicateEmailMessage = "A user with this email already exists.";
    private const string StaleVersionMessage = "The user was modified by someone else. Reload it and try again.";

    private readonly SkillExtractionDbContext _dbContext = dbContext;

    public async Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var record = await UsersWithSkills()
            .AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == id, cancellationToken);

        return record?.ToEntity();
    }

    public async Task<PagedResult<User>> ListAsync(UserQuery query, CancellationToken cancellationToken)
    {
        var users = UsersWithSkills().AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            users = users.Where(user =>
                user.Email.Contains(search)
                || user.FirstName.Contains(search)
                || user.LastName.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(query.Skill))
        {
            var normalizedSkill = SkillName.Normalize(query.Skill);
            users = users.Where(user => user.Skills.Any(userSkill => userSkill.Skill.NormalizedName == normalizedSkill));
        }

        if (query.After is { } after)
        {
            users = users.Where(user =>
                user.CreatedAtUtc > after.CreatedAtUtc
                || (user.CreatedAtUtc == after.CreatedAtUtc && user.Id.CompareTo(after.Id) > 0));
        }

        var page = await users
            .OrderBy(user => user.CreatedAtUtc)
            .ThenBy(user => user.Id)
            .Take(query.PageSize + 1)
            .AsSplitQuery()
            .ToListAsync(cancellationToken);

        string? nextCursor = null;

        if (page.Count > query.PageSize)
        {
            page.RemoveAt(page.Count - 1);
            var last = page[^1];
            nextCursor = new Cursor(last.CreatedAtUtc, last.Id).Encode();
        }

        return new PagedResult<User>([.. page.Select(record => record.ToEntity())], nextCursor);
    }

    public Task<bool> EmailExistsAsync(string email, Guid? excludeUserId, CancellationToken cancellationToken)
    {
        var normalizedEmail = email.Trim();
        return _dbContext.Users.AnyAsync(
            user => user.Email == normalizedEmail && (excludeUserId == null || user.Id != excludeUserId),
            cancellationToken);
    }

    public Task<User> CreateAsync(User user, CancellationToken cancellationToken)
        => SaveWithSkillRetryAsync(async () =>
        {
            var record = new UserRecord();
            record.CopyFrom(user);
            record.Skills = await ResolveSkillsAsync(user, cancellationToken);

            _dbContext.Users.Add(record);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return record.ToEntity();
        });

    public Task<User?> UpdateAsync(User user, Guid expectedVersion, CancellationToken cancellationToken)
        => SaveWithSkillRetryAsync(async () =>
        {
            var record = await UsersWithSkills()
                .FirstOrDefaultAsync(existing => existing.Id == user.Id, cancellationToken);

            if (record is null)
            {
                return null;
            }

            if (record.Version != expectedVersion)
            {
                throw new PreconditionFailedException(StaleVersionMessage);
            }

            record.CopyFrom(user);

            // Guard against a concurrent write between the read above and SaveChanges.
            _dbContext.Entry(record).Property(existing => existing.Version).OriginalValue = expectedVersion;

            SyncSkills(record, await ResolveSkillsAsync(user, cancellationToken));

            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                throw new PreconditionFailedException(StaleVersionMessage, ex);
            }

            return record.ToEntity();
        });

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        // UserSkills rows are removed by the database's cascading foreign key.
        var deleted = await _dbContext.Users
            .Where(user => user.Id == id)
            .ExecuteDeleteAsync(cancellationToken);

        return deleted > 0;
    }

    private IQueryable<UserRecord> UsersWithSkills()
        => _dbContext.Users
            .Include(user => user.Skills)
            .ThenInclude(userSkill => userSkill.Skill);

    /// <summary>
    /// Maps the user's skills onto catalog entries, adding entries for names not seen before.
    /// New entries are only tracked here; they are inserted by the caller's SaveChanges.
    /// </summary>
    private async Task<List<UserSkillRecord>> ResolveSkillsAsync(User user, CancellationToken cancellationToken)
    {
        if (user.Skills.Count == 0)
        {
            return [];
        }

        var keys = user.Skills.Select(skill => SkillName.Normalize(skill.Name)).ToList();

        var catalog = await _dbContext.Skills
            .Where(skill => keys.Contains(skill.NormalizedName))
            .ToDictionaryAsync(skill => skill.NormalizedName, cancellationToken);

        var result = new List<UserSkillRecord>(user.Skills.Count);

        foreach (var skill in user.Skills)
        {
            var key = SkillName.Normalize(skill.Name);

            if (!catalog.TryGetValue(key, out var skillRecord))
            {
                skillRecord = new SkillRecord { Id = Guid.NewGuid(), Name = skill.Name, NormalizedName = key };
                _dbContext.Skills.Add(skillRecord);
                catalog[key] = skillRecord;
            }

            result.Add(new UserSkillRecord
            {
                UserId = user.Id,
                SkillId = skillRecord.Id,
                Skill = skillRecord,
                Source = skill.Source,
                Confidence = skill.Confidence
            });
        }

        return result;
    }

    /// <summary>Applies the desired skill set as a diff so unchanged rows are not deleted and re-inserted.</summary>
    private static void SyncSkills(UserRecord record, List<UserSkillRecord> desired)
    {
        var desiredById = desired.ToDictionary(skill => skill.SkillId);
        record.Skills.RemoveAll(existing => !desiredById.ContainsKey(existing.SkillId));

        foreach (var skill in desired)
        {
            var existing = record.Skills.Find(current => current.SkillId == skill.SkillId);

            if (existing is null)
            {
                record.Skills.Add(skill);
            }
            else
            {
                existing.Source = skill.Source;
                existing.Confidence = skill.Confidence;
            }
        }
    }

    /// <summary>
    /// Runs a save once more if a concurrent request inserted the same catalog skill first,
    /// and turns a duplicate email into a 409.
    /// </summary>
    private async Task<T> SaveWithSkillRetryAsync<T>(Func<Task<T>> save)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await save();
            }
            catch (DbUpdateException ex) when (attempt == 1
                && IsUniqueViolation(ex, SkillExtractionDbContext.SkillNormalizedNameIndex))
            {
                _dbContext.ChangeTracker.Clear();
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex, SkillExtractionDbContext.UserEmailIndex))
            {
                _dbContext.ChangeTracker.Clear();
                throw new ConflictException(DuplicateEmailMessage, ex);
            }
        }
    }

    private static bool IsUniqueViolation(DbUpdateException exception, string indexName)
        => exception.InnerException is SqlException { Number: 2601 or 2627 } sqlException
            && sqlException.Message.Contains(indexName, StringComparison.OrdinalIgnoreCase);
}
