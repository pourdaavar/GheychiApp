using System.Globalization;
using System.Text.Json;
using Gillet.Core.Services;

namespace Gillet.Core.Integrations;

public sealed record MessageDetails(string? Title, DateOnly? Date, TimeOnly? Time, string? Location)
{
    // Keep automatic uploads conservative. Manual editors retain their sensitive-content warning.
    public static bool CanSuggest(string text) =>
        !string.IsNullOrWhiteSpace(text) && text.Length <= 2000 &&
        text.Count(char.IsDigit) < 6 && OtpDetector.Find(text) == null;

    public static MessageDetails Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException();
        string? Read(string name, int limit)
        {
            if (!root.TryGetProperty(name, out var item) || item.ValueKind != JsonValueKind.String) return null;
            var text = item.GetString()!.Trim();
            return text.Length > 0 && text.Length <= limit && !text.Any(char.IsControl) ? text : null;
        }

        var date = DateOnly.TryParseExact(Read("date", 10), "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var day) && day.Year is >= 1900 and <= 2100 ? day : (DateOnly?)null;
        var time = TimeOnly.TryParseExact(Read("time", 5), "HH:mm", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var clock) ? clock : (TimeOnly?)null;
        return new(Read("title", 120), date, time, Read("location", 200));
    }
}
