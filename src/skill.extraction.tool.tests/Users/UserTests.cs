using Microsoft.VisualStudio.TestTools.UnitTesting;
using Skill.Extraction.Tool.Api.Common.Errors;
using Skill.Extraction.Tool.Api.Entities.Users;

namespace Skill.Extraction.Tool.Tests.Users;

[TestClass]
public sealed class UserTests
{
    private static readonly DateTime Now = new(2024, 02, 01, 12, 0, 0, DateTimeKind.Utc);

    private static UserSkill Manual(string name) => new(name, SkillSource.Manual, null);

    [TestMethod]
    public void Create_ValidInput_NormalizesAndSortsSkills()
    {
        var user = User.Create(
            " test@example.com ",
            " Jane ",
            " Doe ",
            [Manual(" SQL "), Manual("c#"), new UserSkill("Azure", SkillSource.CvExtraction, 0.876m)],
            Now);

        Assert.AreEqual("test@example.com", user.Email);
        Assert.AreEqual("Jane", user.FirstName);
        Assert.AreEqual("Doe", user.LastName);
        CollectionAssert.AreEqual(new[] { "Azure", "c#", "SQL" }, user.Skills.Select(skill => skill.Name).ToList());
        Assert.AreEqual(0.88m, user.Skills[0].Confidence, "Confidence is rounded to the stored precision.");
        Assert.AreEqual(SkillSource.CvExtraction, user.Skills[0].Source);
        Assert.AreNotEqual(Guid.Empty, user.Version);
    }

    [TestMethod]
    public void Create_NullSkills_ReturnsEmptySkills()
    {
        var user = User.Create("test@example.com", "Jane", "Doe", null, Now);

        Assert.AreEqual(0, user.Skills.Count);
    }

    [TestMethod]
    public void Create_DuplicateSkillsIgnoringCaseAndWhitespace_Throws()
    {
        var ex = Assert.ThrowsExactly<ValidationFailedException>(() =>
            User.Create("test@example.com", "Jane", "Doe", [Manual("C#"), Manual(" c# ")], Now));

        Assert.AreEqual("Duplicate skill: c#.", ex.Message);
    }

    [TestMethod]
    public void Create_InvalidEmail_Throws()
    {
        var ex = Assert.ThrowsExactly<ValidationFailedException>(() =>
            User.Create("invalid-email", "Jane", "Doe", null, Now));

        Assert.AreEqual("Email format is invalid.", ex.Message);
    }

    [TestMethod]
    public void Create_NameLongerThanColumn_Throws()
    {
        var ex = Assert.ThrowsExactly<ValidationFailedException>(() =>
            User.Create("test@example.com", new string('a', User.MaxNameLength + 1), "Doe", null, Now));

        Assert.AreEqual("FirstName must be 128 characters or fewer.", ex.Message);
    }

    [TestMethod]
    public void Create_SkillTooLong_Throws()
    {
        var ex = Assert.ThrowsExactly<ValidationFailedException>(() =>
            User.Create("test@example.com", "Jane", "Doe", [Manual(new string('a', 129))], Now));

        Assert.AreEqual("Skill name must be 128 characters or fewer.", ex.Message);
    }

    [TestMethod]
    [DataRow(-0.01)]
    [DataRow(1.01)]
    public void Create_ConfidenceOutOfRange_Throws(double confidence)
    {
        var ex = Assert.ThrowsExactly<ValidationFailedException>(() =>
            User.Create("test@example.com", "Jane", "Doe", [new UserSkill("C#", SkillSource.CvExtraction, (decimal)confidence)], Now));

        Assert.AreEqual("Skill confidence must be between 0 and 1.", ex.Message);
    }

    [TestMethod]
    public void Update_MissingFirstName_Throws()
    {
        var user = User.Create("test@example.com", "Jane", "Doe", null, Now);

        var ex = Assert.ThrowsExactly<ValidationFailedException>(() =>
            user.Update("test@example.com", " ", "Doe", null, Now));

        Assert.AreEqual("FirstName is required.", ex.Message);
    }

    [TestMethod]
    public void Update_ChangesVersionAndTimestamp()
    {
        var user = User.Create("test@example.com", "Jane", "Doe", null, Now);
        var originalVersion = user.Version;

        user.Update("test@example.com", "Janet", "Doe", null, Now.AddMinutes(1));

        Assert.AreNotEqual(originalVersion, user.Version);
        Assert.AreEqual(Now.AddMinutes(1), user.UpdatedAtUtc);
        Assert.AreEqual(Now, user.CreatedAtUtc);
    }

    [TestMethod]
    public void Load_DoesNotValidateStoredData()
    {
        // Data written under older, looser rules must still load.
        var user = User.Load(Guid.NewGuid(), "not-an-email", "", "Doe", Now, Now, Guid.NewGuid(), []);

        Assert.AreEqual("not-an-email", user.Email);
    }

    [TestMethod]
    public void Create_SetsCreatedAndUpdatedToTheSameInstant()
    {
        var user = User.Create("test@example.com", "Jane", "Doe", null, Now);

        Assert.AreEqual(Now, user.CreatedAtUtc);
        Assert.AreEqual(Now, user.UpdatedAtUtc);
    }

    [TestMethod]
    public void Create_EmailLongerThanColumn_Throws()
    {
        var email = new string('a', User.MaxEmailLength - "@example.com".Length + 1) + "@example.com";

        var ex = Assert.ThrowsExactly<ValidationFailedException>(() => User.Create(email, "Jane", "Doe", null, Now));

        Assert.AreEqual("Email must be 256 characters or fewer.", ex.Message);
    }

    [TestMethod]
    [DataRow("Jane Doe <jane@example.com>")]
    [DataRow("jane@")]
    [DataRow("@example.com")]
    public void Create_EmailNotABareAddress_Throws(string email)
    {
        Assert.ThrowsExactly<ValidationFailedException>(() => User.Create(email, "Jane", "Doe", null, Now));
    }

    [TestMethod]
    public void Create_BlankSkillName_Throws()
    {
        var ex = Assert.ThrowsExactly<ValidationFailedException>(() =>
            User.Create("test@example.com", "Jane", "Doe", [Manual("  ")], Now));

        Assert.AreEqual("Skill name is required.", ex.Message);
    }

    [TestMethod]
    public void Create_UndefinedSkillSource_Throws()
    {
        Assert.ThrowsExactly<ValidationFailedException>(() =>
            User.Create("test@example.com", "Jane", "Doe", [new UserSkill("C#", (SkillSource)42, null)], Now));
    }

    [TestMethod]
    public void Update_InvalidInput_LeavesUserUnchanged()
    {
        var user = User.Create("test@example.com", "Jane", "Doe", [Manual("C#")], Now);
        var version = user.Version;

        Assert.ThrowsExactly<ValidationFailedException>(() =>
            user.Update("broken", "Janet", "Doe", [Manual("Go")], Now.AddMinutes(1)));

        Assert.AreEqual("test@example.com", user.Email);
        Assert.AreEqual("Jane", user.FirstName);
        Assert.AreEqual("C#", user.Skills.Single().Name);
        Assert.AreEqual(version, user.Version);
    }

    [TestMethod]
    public void Skills_CannotBeModifiedThroughTheReadOnlyView()
    {
        var user = User.Create("test@example.com", "Jane", "Doe", [Manual("C#")], Now);

        Assert.ThrowsExactly<NotSupportedException>(() => ((IList<UserSkill>)user.Skills).Add(Manual("Go")));
    }

    [TestMethod]
    [DataRow(" azure ", "AZURE")]
    [DataRow("C#", "C#")]
    [DataRow("node.js", "NODE.JS")]
    public void SkillName_Normalize_TrimsAndUppercases(string input, string expected)
    {
        Assert.AreEqual(expected, SkillName.Normalize(input));
    }
}
