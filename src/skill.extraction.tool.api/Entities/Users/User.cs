using System.Net.Mail;
using Skill.Extraction.Tool.Api.Common.Errors;

namespace Skill.Extraction.Tool.Api.Entities.Users;

public sealed class User
{
    public const int MaxEmailLength = 256;
    public const int MaxNameLength = 128;

    private List<UserSkill> _skills = [];

    public Guid Id { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public Guid Version { get; private set; }

    public IReadOnlyList<UserSkill> Skills => _skills.AsReadOnly();

    public static User Create(string email, string firstName, string lastName, IEnumerable<UserSkill>? skills, DateTime utcNow)
    {
        Validate(email, firstName, lastName);

        return new User
        {
            Id = Guid.NewGuid(),
            Email = NormalizeEmail(email),
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            CreatedAtUtc = utcNow,
            UpdatedAtUtc = utcNow,
            Version = Guid.NewGuid(),
            _skills = NormalizeSkills(skills)
        };
    }

    /// <summary>
    /// Rehydrates a user from storage. Deliberately does not validate: stored data must
    /// stay readable even if validation rules become stricter later.
    /// </summary>
    internal static User Load(
        Guid id,
        string email,
        string firstName,
        string lastName,
        DateTime createdAtUtc,
        DateTime updatedAtUtc,
        Guid version,
        IEnumerable<UserSkill> skills)
        => new()
        {
            Id = id,
            Email = email,
            FirstName = firstName,
            LastName = lastName,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = updatedAtUtc,
            Version = version,
            _skills = [.. skills.OrderBy(skill => skill.Name, StringComparer.OrdinalIgnoreCase)]
        };

    public void Update(string email, string firstName, string lastName, IEnumerable<UserSkill>? skills, DateTime utcNow)
    {
        Validate(email, firstName, lastName);
        var normalizedSkills = NormalizeSkills(skills);

        Email = NormalizeEmail(email);
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        _skills = normalizedSkills;
        UpdatedAtUtc = utcNow;
        Version = Guid.NewGuid();
    }

    private static void Validate(string email, string firstName, string lastName)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new ValidationFailedException("Email is required.");
        }

        if (string.IsNullOrWhiteSpace(firstName))
        {
            throw new ValidationFailedException("FirstName is required.");
        }

        if (string.IsNullOrWhiteSpace(lastName))
        {
            throw new ValidationFailedException("LastName is required.");
        }

        var normalizedEmail = email.Trim();

        if (normalizedEmail.Length > MaxEmailLength)
        {
            throw new ValidationFailedException($"Email must be {MaxEmailLength} characters or fewer.");
        }

        if (firstName.Trim().Length > MaxNameLength)
        {
            throw new ValidationFailedException($"FirstName must be {MaxNameLength} characters or fewer.");
        }

        if (lastName.Trim().Length > MaxNameLength)
        {
            throw new ValidationFailedException($"LastName must be {MaxNameLength} characters or fewer.");
        }

        try
        {
            var mailAddress = new MailAddress(normalizedEmail);

            if (!string.Equals(mailAddress.Address, normalizedEmail, StringComparison.OrdinalIgnoreCase))
            {
                throw new ValidationFailedException("Email format is invalid.");
            }
        }
        catch (FormatException)
        {
            throw new ValidationFailedException("Email format is invalid.");
        }
    }

    private static string NormalizeEmail(string email)
        => email.Trim();

    private static List<UserSkill> NormalizeSkills(IEnumerable<UserSkill>? skills)
    {
        if (skills is null)
        {
            return [];
        }

        var normalized = new List<UserSkill>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var skill in skills)
        {
            if (skill is null || string.IsNullOrWhiteSpace(skill.Name))
            {
                throw new ValidationFailedException("Skill name is required.");
            }

            var trimmed = skill.Name.Trim();

            if (trimmed.Length > SkillName.MaxLength)
            {
                throw new ValidationFailedException($"Skill name must be {SkillName.MaxLength} characters or fewer.");
            }

            if (!Enum.IsDefined(skill.Source))
            {
                throw new ValidationFailedException($"Skill source is invalid: {skill.Source}.");
            }

            if (skill.Confidence is < 0m or > 1m)
            {
                throw new ValidationFailedException("Skill confidence must be between 0 and 1.");
            }

            if (!seen.Add(SkillName.Normalize(trimmed)))
            {
                throw new ValidationFailedException($"Duplicate skill: {trimmed}.");
            }

            normalized.Add(skill with { Name = trimmed, Confidence = RoundConfidence(skill.Confidence) });
        }

        return [.. normalized.OrderBy(skill => skill.Name, StringComparer.OrdinalIgnoreCase)];
    }

    // Stored as decimal(3,2).
    private static decimal? RoundConfidence(decimal? confidence)
        => confidence is null ? null : Math.Round(confidence.Value, 2, MidpointRounding.AwayFromZero);
}
