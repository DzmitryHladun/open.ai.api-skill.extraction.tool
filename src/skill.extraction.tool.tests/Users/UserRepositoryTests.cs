using Microsoft.EntityFrameworkCore;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Skill.Extraction.Tool.Api.Common.Errors;
using Skill.Extraction.Tool.Api.Common.Paging;
using Skill.Extraction.Tool.Api.Entities.Users;
using Skill.Extraction.Tool.Api.Repositories.Users;
using Skill.Extraction.Tool.Tests.Support;

namespace Skill.Extraction.Tool.Tests.Users;

[TestClass]
public sealed class UserRepositoryTests
{
    private static readonly DateTime Now = new(2024, 02, 01, 10, 0, 0, DateTimeKind.Utc);

    private SqliteTestDatabase _database = null!;

    [TestInitialize]
    public void Initialize() => _database = new SqliteTestDatabase();

    [TestCleanup]
    public void Cleanup() => _database.Dispose();

    private static UserSkill Manual(string name) => new(name, SkillSource.Manual, null);

    private UserRepository NewRepository() => new(_database.CreateContext());

    private async Task<User> SeedAsync(string email, DateTime createdAt, params UserSkill[] skills)
        => await NewRepository().CreateAsync(User.Create(email, "Alex", "Rivers", skills, createdAt), CancellationToken.None);

    [TestMethod]
    public async Task CreateAsync_PersistsUserAndSkills()
    {
        var created = await SeedAsync("person@example.com", Now,
            Manual("SQL"),
            new UserSkill("Azure", SkillSource.CvExtraction, 0.9m));

        var fetched = await NewRepository().GetByIdAsync(created.Id, CancellationToken.None);

        Assert.IsNotNull(fetched);
        Assert.AreEqual("person@example.com", fetched.Email);
        Assert.AreEqual(created.Version, fetched.Version);
        CollectionAssert.AreEqual(
            new[] { new UserSkill("Azure", SkillSource.CvExtraction, 0.9m), Manual("SQL") },
            fetched.Skills.ToList());
    }

    [TestMethod]
    public async Task CreateAsync_SameSkillDifferentSpelling_SharesOneCatalogEntry()
    {
        await SeedAsync("a@example.com", Now, Manual("Azure"));
        await SeedAsync("b@example.com", Now, Manual("azure "));

        await using var context = _database.CreateContext();
        var catalog = await context.Skills.ToListAsync();

        Assert.AreEqual(1, catalog.Count);
        Assert.AreEqual("Azure", catalog[0].Name, "The first spelling seen becomes the display name.");
        Assert.AreEqual("AZURE", catalog[0].NormalizedName);
        Assert.AreEqual(2, await context.UserSkills.CountAsync(userSkill => userSkill.SkillId == catalog[0].Id));
    }

    [TestMethod]
    public async Task UpdateAsync_AppliesFieldsAndSkillDiff()
    {
        var created = await SeedAsync("person@example.com", Now, Manual("Azure"), Manual("SQL"));
        var expectedVersion = created.Version;

        created.Update(
            "updated@example.com",
            "Jordan",
            "Vale",
            [new UserSkill("Azure", SkillSource.CvExtraction, 0.5m), Manual("C#")],
            Now.AddDays(1));

        var updated = await NewRepository().UpdateAsync(created, expectedVersion, CancellationToken.None);
        var fetched = await NewRepository().GetByIdAsync(created.Id, CancellationToken.None);

        Assert.IsNotNull(updated);
        Assert.IsNotNull(fetched);
        Assert.AreEqual("updated@example.com", fetched.Email);
        Assert.AreEqual(created.Version, fetched.Version);
        Assert.AreNotEqual(expectedVersion, fetched.Version);
        CollectionAssert.AreEqual(
            new[] { new UserSkill("Azure", SkillSource.CvExtraction, 0.5m), Manual("C#") },
            fetched.Skills.ToList());
    }

    [TestMethod]
    public async Task UpdateAsync_StaleVersion_ThrowsPreconditionFailed()
    {
        var created = await SeedAsync("person@example.com", Now);
        var staleVersion = created.Version;

        // Someone else updates first.
        var first = (await NewRepository().GetByIdAsync(created.Id, CancellationToken.None))!;
        first.Update("person@example.com", "First", "Writer", null, Now.AddMinutes(1));
        await NewRepository().UpdateAsync(first, staleVersion, CancellationToken.None);

        // A second writer still holds the old version.
        var second = (await NewRepository().GetByIdAsync(created.Id, CancellationToken.None))!;
        second.Update("person@example.com", "Second", "Writer", null, Now.AddMinutes(2));

        await Assert.ThrowsExactlyAsync<PreconditionFailedException>(() =>
            NewRepository().UpdateAsync(second, staleVersion, CancellationToken.None));
    }

    [TestMethod]
    public async Task UpdateAsync_MissingUser_ReturnsNull()
    {
        var user = User.Create("ghost@example.com", "No", "One", null, Now);

        var result = await NewRepository().UpdateAsync(user, user.Version, CancellationToken.None);

        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task DeleteAsync_RemovesUserAndSkillLinksButKeepsCatalog()
    {
        var created = await SeedAsync("person@example.com", Now, Manual("Azure"));

        var deleted = await NewRepository().DeleteAsync(created.Id, CancellationToken.None);

        Assert.IsTrue(deleted);
        Assert.IsNull(await NewRepository().GetByIdAsync(created.Id, CancellationToken.None));
        Assert.IsFalse(await NewRepository().DeleteAsync(created.Id, CancellationToken.None));

        await using var context = _database.CreateContext();
        Assert.AreEqual(0, await context.UserSkills.CountAsync());
        Assert.AreEqual(1, await context.Skills.CountAsync());
    }

    [TestMethod]
    public async Task EmailExistsAsync_RespectsExcludedUser()
    {
        var created = await SeedAsync("person@example.com", Now);
        var repository = NewRepository();

        Assert.IsTrue(await repository.EmailExistsAsync("person@example.com", null, CancellationToken.None));
        Assert.IsFalse(await repository.EmailExistsAsync("person@example.com", created.Id, CancellationToken.None));
        Assert.IsFalse(await repository.EmailExistsAsync("other@example.com", null, CancellationToken.None));
    }

    [TestMethod]
    public async Task ListAsync_PagesInCreationOrderWithoutGapsOrDuplicates()
    {
        // Three users share a timestamp, so the Id tie-breaker is exercised.
        var times = new[] { Now, Now, Now, Now.AddMinutes(1), Now.AddMinutes(2) };
        var expected = new List<Guid>();

        foreach (var (time, index) in times.Select((time, index) => (time, index)))
        {
            expected.Add((await SeedAsync($"user{index}@example.com", time)).Id);
        }

        var seen = new List<Guid>();
        Cursor? after = null;
        var pages = 0;

        do
        {
            var page = await NewRepository().ListAsync(new UserQuery(2, after), CancellationToken.None);
            seen.AddRange(page.Items.Select(user => user.Id));
            pages++;

            after = page.NextCursor is null ? null : (Cursor.TryDecode(page.NextCursor, out var next) ? next : throw new AssertFailedException("Cursor did not round-trip."));
        }
        while (after is not null && pages < 10);

        Assert.AreEqual(3, pages);
        CollectionAssert.AreEquivalent(expected, seen);
        Assert.AreEqual(seen.Count, seen.Distinct().Count());
    }

    [TestMethod]
    public async Task ListAsync_FiltersBySkillAndSearch()
    {
        await SeedAsync("ada@example.com", Now, Manual("Azure"), Manual("C#"));
        await SeedAsync("bob@example.com", Now.AddMinutes(1), Manual("SQL"));
        await SeedAsync("cyd@example.com", Now.AddMinutes(2), Manual("c#"));

        var bySkill = await NewRepository().ListAsync(new UserQuery(10, Skill: " C# "), CancellationToken.None);
        var bySearch = await NewRepository().ListAsync(new UserQuery(10, Search: "bob"), CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "ada@example.com", "cyd@example.com" }, bySkill.Items.Select(user => user.Email).ToList());
        CollectionAssert.AreEqual(new[] { "bob@example.com" }, bySearch.Items.Select(user => user.Email).ToList());
        Assert.IsNull(bySkill.NextCursor);
    }

    [TestMethod]
    public async Task ListAsync_EmptyDatabase_ReturnsEmptyLastPage()
    {
        var page = await NewRepository().ListAsync(new UserQuery(10), CancellationToken.None);

        Assert.AreEqual(0, page.Items.Count);
        Assert.IsNull(page.NextCursor);
    }

    [TestMethod]
    public async Task ListAsync_ExactlyOnePageOfUsers_HasNoNextCursor()
    {
        await SeedAsync("a@example.com", Now);
        await SeedAsync("b@example.com", Now.AddMinutes(1));

        var page = await NewRepository().ListAsync(new UserQuery(2), CancellationToken.None);

        Assert.AreEqual(2, page.Items.Count);
        Assert.IsNull(page.NextCursor, "No extra round trip to an empty page.");
    }

    [TestMethod]
    public async Task ListAsync_SearchMatchesFirstAndLastNameSubstrings()
    {
        // Same-case data on purpose: SQLite compares case-sensitively here, while SQL Server's
        // default case-insensitive collation also matches "Arianson" in production.
        await NewRepository().CreateAsync(User.Create("x@example.com", "Marianne", "Stone", null, Now), CancellationToken.None);
        await NewRepository().CreateAsync(User.Create("y@example.com", "Bob", "Darian", null, Now.AddMinutes(1)), CancellationToken.None);
        await NewRepository().CreateAsync(User.Create("z@example.com", "Carl", "Smith", null, Now.AddMinutes(2)), CancellationToken.None);

        var page = await NewRepository().ListAsync(new UserQuery(10, Search: "arian"), CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "x@example.com", "y@example.com" }, page.Items.Select(user => user.Email).ToList());
    }

    [TestMethod]
    public async Task ListAsync_FiltersCombineWithPaging()
    {
        for (var i = 0; i < 4; i++)
        {
            await SeedAsync($"dev{i}@example.com", Now.AddMinutes(i), Manual("Go"));
        }

        await SeedAsync("other@example.com", Now.AddMinutes(10), Manual("Rust"));

        var first = await NewRepository().ListAsync(new UserQuery(3, Skill: "go"), CancellationToken.None);
        Assert.IsTrue(Cursor.TryDecode(first.NextCursor, out var next));
        var second = await NewRepository().ListAsync(new UserQuery(3, next, Skill: "go"), CancellationToken.None);

        Assert.AreEqual(3, first.Items.Count);
        Assert.AreEqual("dev3@example.com", second.Items.Single().Email);
        Assert.IsNull(second.NextCursor);
    }

    [TestMethod]
    public async Task UpdateAsync_ChangingOnlySkillProvenance_UpdatesInPlace()
    {
        var created = await SeedAsync("person@example.com", Now, Manual("Azure"));
        var version = created.Version;

        created.Update(created.Email, created.FirstName, created.LastName,
            [new UserSkill("azure", SkillSource.CvExtraction, 0.75m)], Now.AddMinutes(1));
        await NewRepository().UpdateAsync(created, version, CancellationToken.None);

        await using var context = _database.CreateContext();
        var link = await context.UserSkills.Include(userSkill => userSkill.Skill).SingleAsync();
        Assert.AreEqual(SkillSource.CvExtraction, link.Source);
        Assert.AreEqual(0.75m, link.Confidence);
        Assert.AreEqual("Azure", link.Skill.Name, "The catalog keeps the first spelling it saw.");
        Assert.AreEqual(1, await context.Skills.CountAsync());
    }

    [TestMethod]
    public async Task UpdateAsync_RemovingAllSkills_LeavesCatalogIntact()
    {
        var created = await SeedAsync("person@example.com", Now, Manual("Azure"), Manual("Go"));
        var version = created.Version;

        created.Update(created.Email, created.FirstName, created.LastName, null, Now.AddMinutes(1));
        var updated = await NewRepository().UpdateAsync(created, version, CancellationToken.None);

        Assert.AreEqual(0, updated!.Skills.Count);
        await using var context = _database.CreateContext();
        Assert.AreEqual(0, await context.UserSkills.CountAsync());
        Assert.AreEqual(2, await context.Skills.CountAsync());
    }

    [TestMethod]
    public async Task DeleteAsync_OnlyRemovesTheTargetUser()
    {
        var keep = await SeedAsync("keep@example.com", Now, Manual("Go"));
        var remove = await SeedAsync("remove@example.com", Now.AddMinutes(1), Manual("Go"));

        await NewRepository().DeleteAsync(remove.Id, CancellationToken.None);

        var kept = await NewRepository().GetByIdAsync(keep.Id, CancellationToken.None);
        Assert.IsNotNull(kept);
        Assert.AreEqual("Go", kept.Skills.Single().Name);
    }

    [TestMethod]
    public async Task GetByIdAsync_ReturnsUtcTimestamps()
    {
        var created = await SeedAsync("person@example.com", Now);

        var fetched = await NewRepository().GetByIdAsync(created.Id, CancellationToken.None);

        Assert.AreEqual(DateTimeKind.Utc, fetched!.CreatedAtUtc.Kind);
        Assert.AreEqual(Now, fetched.CreatedAtUtc);
    }
}
