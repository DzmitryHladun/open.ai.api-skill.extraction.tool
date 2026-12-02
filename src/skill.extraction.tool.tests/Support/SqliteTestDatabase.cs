using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Skill.Extraction.Tool.Api.Data;

namespace Skill.Extraction.Tool.Tests.Support;

/// <summary>
/// In-memory SQLite database that lives as long as this object. Unlike the EF InMemory provider,
/// it enforces unique indexes, foreign keys and concurrency tokens.
/// </summary>
public sealed class SqliteTestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;

    public SqliteTestDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    /// <summary>Each call returns a fresh context (like a new request scope) over the same database.</summary>
    public SkillExtractionDbContext CreateContext()
        => new(new DbContextOptionsBuilder<SkillExtractionDbContext>()
            .UseSqlite(_connection)
            .Options);

    public void Dispose() => _connection.Dispose();
}
