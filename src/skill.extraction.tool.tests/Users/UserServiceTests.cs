using Microsoft.Extensions.Time.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Skill.Extraction.Tool.Api.Common.Errors;
using Skill.Extraction.Tool.Api.Entities.Users;
using Skill.Extraction.Tool.Api.Models.Users;
using Skill.Extraction.Tool.Api.Repositories.Users;
using Skill.Extraction.Tool.Api.Services.Users;
using Skill.Extraction.Tool.Tests.Support;

namespace Skill.Extraction.Tool.Tests.Users;

[TestClass]
public sealed class UserServiceTests
{
    private SqliteTestDatabase _database = null!;
    private FakeTimeProvider _time = null!;
    private UserService _service = null!;

    [TestInitialize]
    public void Initialize()
    {
        _database = new SqliteTestDatabase();
        _time = new FakeTimeProvider(new DateTimeOffset(2024, 02, 01, 10, 0, 0, TimeSpan.Zero));
        _service = NewService();
    }

    [TestCleanup]
    public void Cleanup() => _database.Dispose();

    private UserService NewService() => new(new UserRepository(_database.CreateContext()), _time);

    private static CreateUserRequest CreateRequest(string email = "test@example.com", params SkillInput[] skills)
        => new() { Email = email, FirstName = "Jane", LastName = "Doe", Skills = [.. skills] };

    private static UpdateUserRequest UpdateRequest(string email, string firstName)
        => new() { Email = email, FirstName = firstName, LastName = "Doe" };

    [TestMethod]
    public async Task CreateAsync_ValidRequest_ReturnsResponse()
    {
        var response = await _service.CreateAsync(
            CreateRequest(skills: [new SkillInput { Name = "SQL" }, new SkillInput { Name = "Azure", Source = SkillSource.CvExtraction, Confidence = 0.7m }]),
            CancellationToken.None);

        Assert.AreEqual("test@example.com", response.Email);
        Assert.AreNotEqual(Guid.Empty, response.Id);
        Assert.AreNotEqual(Guid.Empty, response.Version);
        Assert.AreEqual(_time.GetUtcNow().UtcDateTime, response.CreatedAtUtc);
        CollectionAssert.AreEqual(
            new[] { new SkillResponse("Azure", SkillSource.CvExtraction, 0.7m), new SkillResponse("SQL", SkillSource.Manual, null) },
            response.Skills.ToList());
    }

    [TestMethod]
    public async Task CreateAsync_DuplicateEmail_ThrowsConflict()
    {
        await _service.CreateAsync(CreateRequest(), CancellationToken.None);

        await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            NewService().CreateAsync(CreateRequest(), CancellationToken.None));
    }

    [TestMethod]
    public async Task UpdateAsync_WhenUserNotFound_ReturnsNull()
    {
        var response = await _service.UpdateAsync(Guid.NewGuid(), UpdateRequest("test@example.com", "Jane"), Guid.NewGuid(), CancellationToken.None);

        Assert.IsNull(response);
    }

    [TestMethod]
    public async Task UpdateAsync_WrongVersion_ThrowsPreconditionFailed()
    {
        var created = await _service.CreateAsync(CreateRequest(), CancellationToken.None);

        await Assert.ThrowsExactlyAsync<PreconditionFailedException>(() =>
            NewService().UpdateAsync(created.Id, UpdateRequest("test@example.com", "Janet"), Guid.NewGuid(), CancellationToken.None));
    }

    [TestMethod]
    public async Task UpdateAsync_EmailTakenByAnotherUser_ThrowsConflict()
    {
        await _service.CreateAsync(CreateRequest("taken@example.com"), CancellationToken.None);
        var other = await NewService().CreateAsync(CreateRequest("other@example.com"), CancellationToken.None);

        await Assert.ThrowsExactlyAsync<ConflictException>(() =>
            NewService().UpdateAsync(other.Id, UpdateRequest("taken@example.com", "Jane"), other.Version, CancellationToken.None));
    }

    [TestMethod]
    public async Task UpdateAsync_CorrectVersion_ReturnsNewVersion()
    {
        var created = await _service.CreateAsync(CreateRequest(), CancellationToken.None);
        _time.Advance(TimeSpan.FromMinutes(5));

        var updated = await NewService().UpdateAsync(created.Id, UpdateRequest("test@example.com", "Janet"), created.Version, CancellationToken.None);

        Assert.IsNotNull(updated);
        Assert.AreEqual("Janet", updated.FirstName);
        Assert.AreNotEqual(created.Version, updated.Version);
        Assert.AreEqual(created.CreatedAtUtc.AddMinutes(5), updated.UpdatedAtUtc);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(101)]
    public async Task ListAsync_PageSizeOutOfRange_ThrowsValidation(int pageSize)
    {
        await Assert.ThrowsExactlyAsync<ValidationFailedException>(() =>
            _service.ListAsync(pageSize, null, null, null, CancellationToken.None));
    }

    [TestMethod]
    public async Task ListAsync_GarbageCursor_ThrowsValidation()
    {
        var ex = await Assert.ThrowsExactlyAsync<ValidationFailedException>(() =>
            _service.ListAsync(null, "not-a-cursor!", null, null, CancellationToken.None));

        Assert.AreEqual("cursor is invalid.", ex.Message);
    }

    [TestMethod]
    public async Task ListAsync_FilterTooLong_ThrowsValidation()
    {
        await Assert.ThrowsExactlyAsync<ValidationFailedException>(() =>
            _service.ListAsync(null, null, new string('a', 257), null, CancellationToken.None));
    }

    [TestMethod]
    public async Task ListAsync_DefaultPageSize_AndCursorReachesNextPage()
    {
        for (var i = 0; i < UserService.DefaultPageSize + 1; i++)
        {
            await NewService().CreateAsync(CreateRequest($"user{i:D2}@example.com"), CancellationToken.None);
            _time.Advance(TimeSpan.FromSeconds(1));
        }

        var first = await NewService().ListAsync(null, null, null, null, CancellationToken.None);
        var second = await NewService().ListAsync(null, first.NextCursor, null, null, CancellationToken.None);

        Assert.AreEqual(UserService.DefaultPageSize, first.Items.Count);
        Assert.IsNotNull(first.NextCursor);
        Assert.AreEqual("user25@example.com", second.Items.Single().Email);
        Assert.IsNull(second.NextCursor);
    }

    [TestMethod]
    public async Task GetByIdAsync_ReturnsUserOrNull()
    {
        var created = await _service.CreateAsync(CreateRequest(), CancellationToken.None);

        var found = await NewService().GetByIdAsync(created.Id, CancellationToken.None);
        var missing = await NewService().GetByIdAsync(Guid.NewGuid(), CancellationToken.None);

        Assert.AreEqual(created, found! with { Skills = created.Skills });
        Assert.IsNull(missing);
    }

    [TestMethod]
    public async Task DeleteAsync_ReturnsWhetherAUserWasRemoved()
    {
        var created = await _service.CreateAsync(CreateRequest(), CancellationToken.None);

        Assert.IsTrue(await NewService().DeleteAsync(created.Id, CancellationToken.None));
        Assert.IsFalse(await NewService().DeleteAsync(created.Id, CancellationToken.None));
    }

    [TestMethod]
    public async Task CreateAsync_InvalidSkill_ThrowsAndSavesNothing()
    {
        var request = CreateRequest(skills: [new SkillInput { Name = "C#" }, new SkillInput { Name = "c# " }]);

        await Assert.ThrowsExactlyAsync<ValidationFailedException>(() => _service.CreateAsync(request, CancellationToken.None));

        var page = await NewService().ListAsync(null, null, null, null, CancellationToken.None);
        Assert.AreEqual(0, page.Items.Count);
    }

    [TestMethod]
    public async Task CreateAsync_SkillWithoutSource_DefaultsToManual()
    {
        var response = await _service.CreateAsync(
            CreateRequest(skills: [new SkillInput { Name = "Go", Confidence = 0.4m }]),
            CancellationToken.None);

        Assert.AreEqual(new SkillResponse("Go", SkillSource.Manual, 0.4m), response.Skills.Single());
    }

    [TestMethod]
    public async Task UpdateAsync_KeepingOwnEmail_IsNotAConflict()
    {
        var created = await _service.CreateAsync(CreateRequest("me@example.com"), CancellationToken.None);

        var updated = await NewService().UpdateAsync(created.Id, UpdateRequest("me@example.com", "New"), created.Version, CancellationToken.None);

        Assert.AreEqual("New", updated!.FirstName);
    }
}
