using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Skill.Extraction.Tool.Api.Common.Paging;

namespace Skill.Extraction.Tool.Tests.Common;

[TestClass]
public sealed class CursorTests
{
    [TestMethod]
    public void EncodeThenDecode_RoundTripsExactly()
    {
        var original = new Cursor(new DateTime(2026, 11, 27, 13, 2, 22, DateTimeKind.Utc).AddTicks(7966495), Guid.NewGuid());

        Assert.IsTrue(Cursor.TryDecode(original.Encode(), out var decoded));
        Assert.AreEqual(original, decoded);
        Assert.AreEqual(DateTimeKind.Utc, decoded.CreatedAtUtc.Kind);
    }

    [TestMethod]
    public void Encode_IsUrlSafe()
    {
        // Enough samples to hit base64 characters '+', '/' and '=' padding in the plain alphabet.
        for (var i = 0; i < 200; i++)
        {
            var encoded = new Cursor(DateTime.UtcNow.AddTicks(i), Guid.NewGuid()).Encode();

            Assert.IsFalse(encoded.IndexOfAny(['+', '/', '=']) >= 0, encoded);
            Assert.AreEqual(encoded, Uri.EscapeDataString(encoded), "Cursor must not need URL escaping.");
        }
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("not base64 at all!")]
    [DataRow("aGVsbG8")] // "hello": valid base64, wrong shape
    public void TryDecode_RejectsGarbage(string? value)
    {
        Assert.IsFalse(Cursor.TryDecode(value, out var cursor));
        Assert.AreEqual(default, cursor);
    }

    [TestMethod]
    [DataRow("abc|00000000000000000000000000000000", "ticks not a number")]
    [DataRow("-1|00000000000000000000000000000000", "negative ticks")]
    [DataRow("99999999999999999999|00000000000000000000000000000000", "ticks beyond DateTime.MaxValue")]
    [DataRow("638000000000000000|not-a-guid", "bad guid")]
    [DataRow("638000000000000000", "missing separator")]
    [DataRow("638000000000000000|00000000000000000000000000000000|extra", "too many parts")]
    public void TryDecode_RejectsMalformedPayload(string payload, string reason)
    {
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(payload));

        Assert.IsFalse(Cursor.TryDecode(encoded, out _), reason);
    }

    [TestMethod]
    public void TryDecode_RejectsOversizedInput()
    {
        Assert.IsFalse(Cursor.TryDecode(new string('A', 129), out _));
    }
}
