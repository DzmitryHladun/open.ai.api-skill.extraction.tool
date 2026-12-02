using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Skill.Extraction.Tool.Api.Common.Errors;
using Skill.Extraction.Tool.Api.Endpoints.Users;

namespace Skill.Extraction.Tool.Tests.Endpoints;

[TestClass]
public sealed class UserETagTests
{
    private static HttpRequest RequestWithIfMatch(string? value)
    {
        var context = new DefaultHttpContext();
        if (value is not null)
        {
            context.Request.Headers.IfMatch = value;
        }

        return context.Request;
    }

    [TestMethod]
    public void Format_QuotesVersionWithoutDashes()
    {
        var version = Guid.Parse("7796e8f8-2f22-431f-8238-0e834a523555");

        Assert.AreEqual("\"7796e8f82f22431f82380e834a523555\"", UserETag.Format(version));
    }

    [TestMethod]
    public void Write_SetsETagHeader()
    {
        var context = new DefaultHttpContext();
        var version = Guid.NewGuid();

        UserETag.Write(context.Response, version);

        Assert.AreEqual(UserETag.Format(version), context.Response.Headers.ETag.ToString());
    }

    [TestMethod]
    public void ReadIfMatch_RoundTripsFormattedVersion()
    {
        var version = Guid.NewGuid();

        Assert.AreEqual(version, UserETag.ReadIfMatch(RequestWithIfMatch(UserETag.Format(version))));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void ReadIfMatch_MissingHeader_ThrowsPreconditionRequired(string? value)
    {
        Assert.ThrowsExactly<PreconditionRequiredException>(() => UserETag.ReadIfMatch(RequestWithIfMatch(value)));
    }

    [TestMethod]
    [DataRow("W/\"7796e8f82f22431f82380e834a523555\"", "weak tags never match for writes")]
    [DataRow("7796e8f82f22431f82380e834a523555", "unquoted")]
    [DataRow("\"7796e8f8-2f22-431f-8238-0e834a523555\"", "dashed guid is not our format")]
    [DataRow("\"not-a-version\"", "not a guid")]
    [DataRow("*", "wildcard is not supported")]
    [DataRow("\"7796e8f82f22431f82380e834a523555\", \"00000000000000000000000000000000\"", "more than one tag")]
    public void ReadIfMatch_UnusableTag_ThrowsPreconditionFailed(string value, string reason)
    {
        Assert.ThrowsExactly<PreconditionFailedException>(() => UserETag.ReadIfMatch(RequestWithIfMatch(value)), reason);
    }
}
