using System.Globalization;
using System.Text;

namespace Skill.Extraction.Tool.Api.Common.Paging;

/// <summary>
/// Opaque keyset cursor over (CreatedAtUtc, Id). Encoded as base64url of "ticks|guid".
/// </summary>
public readonly record struct Cursor(DateTime CreatedAtUtc, Guid Id)
{
    public string Encode()
    {
        var raw = $"{CreatedAtUtc.Ticks.ToString(CultureInfo.InvariantCulture)}|{Id:N}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static bool TryDecode(string? value, out Cursor cursor)
    {
        cursor = default;

        if (string.IsNullOrWhiteSpace(value) || value.Length > 128)
        {
            return false;
        }

        try
        {
            var base64 = value.Replace('-', '+').Replace('_', '/');
            base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
            var raw = Encoding.UTF8.GetString(Convert.FromBase64String(base64));
            var parts = raw.Split('|');

            if (parts.Length != 2
                || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ticks)
                || ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks
                || !Guid.TryParseExact(parts[1], "N", out var id))
            {
                return false;
            }

            cursor = new Cursor(new DateTime(ticks, DateTimeKind.Utc), id);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
