using Microsoft.EntityFrameworkCore;
using Skill.Extraction.Tool.Api.Data.Records;
using Skill.Extraction.Tool.Api.Entities.Users;

namespace Skill.Extraction.Tool.Api.Data;

public sealed class SkillExtractionDbContext(DbContextOptions<SkillExtractionDbContext> options) : DbContext(options)
{
    public const string SkillNormalizedNameIndex = "IX_Skills_NormalizedName";
    public const string UserEmailIndex = "IX_Users_Email";

    public DbSet<UserRecord> Users => Set<UserRecord>();
    public DbSet<UserSkillRecord> UserSkills => Set<UserSkillRecord>();
    public DbSet<SkillRecord> Skills => Set<SkillRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<UserRecord>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(user => user.Id);

            entity.Property(user => user.Email)
                .IsRequired()
                .HasMaxLength(User.MaxEmailLength);

            entity.Property(user => user.FirstName)
                .IsRequired()
                .HasMaxLength(User.MaxNameLength);

            entity.Property(user => user.LastName)
                .IsRequired()
                .HasMaxLength(User.MaxNameLength);

            entity.Property(user => user.CreatedAtUtc)
                .IsRequired();

            entity.Property(user => user.UpdatedAtUtc)
                .IsRequired();

            // Application-managed token (not SQL rowversion) so the same model works on SQL Server and SQLite.
            entity.Property(user => user.Version)
                .IsConcurrencyToken();

            entity.HasIndex(user => user.Email)
                .IsUnique()
                .HasDatabaseName(UserEmailIndex);

            entity.HasIndex(user => user.LastName);

            // Keyset paging order.
            entity.HasIndex(user => new { user.CreatedAtUtc, user.Id });
        });

        modelBuilder.Entity<SkillRecord>(entity =>
        {
            entity.ToTable("Skills");
            entity.HasKey(skill => skill.Id);

            entity.Property(skill => skill.Name)
                .IsRequired()
                .HasMaxLength(SkillName.MaxLength);

            entity.Property(skill => skill.NormalizedName)
                .IsRequired()
                .HasMaxLength(SkillName.MaxLength);

            entity.HasIndex(skill => skill.NormalizedName)
                .IsUnique()
                .HasDatabaseName(SkillNormalizedNameIndex);
        });

        modelBuilder.Entity<UserSkillRecord>(entity =>
        {
            entity.ToTable("UserSkills");
            entity.HasKey(userSkill => new { userSkill.UserId, userSkill.SkillId });

            entity.Property(userSkill => userSkill.Source)
                .HasConversion<byte>();

            entity.Property(userSkill => userSkill.Confidence)
                .HasPrecision(3, 2);

            entity.HasOne<UserRecord>()
                .WithMany(user => user.Skills)
                .HasForeignKey(userSkill => userSkill.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(userSkill => userSkill.Skill)
                .WithMany()
                .HasForeignKey(userSkill => userSkill.SkillId)
                .OnDelete(DeleteBehavior.Restrict);

            // Supports "who has skill X" lookups.
            entity.HasIndex(userSkill => userSkill.SkillId);
        });
    }
}
