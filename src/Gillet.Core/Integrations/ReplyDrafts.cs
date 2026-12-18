using System.Text.Json;

namespace Gillet.Core.Integrations;

public static class ReplyDrafts
{
    public static string[] Parse(string response)
    {
        var text = response.Trim();
        var start = text.IndexOf('[');
        var end = text.LastIndexOf(']');
        if (start >= 0 && end > start)
        {
            try
            {
                using var document = JsonDocument.Parse(text[start..(end + 1)]);
                return Clean(document.RootElement.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString()!));
            }
            catch (JsonException) { return []; }
        }
        if (text.StartsWith('[') || text.StartsWith('{')) return [];
        return Clean(text.Split('\n').Select(line =>
        {
            var value = line.TrimStart(' ', '-', '•');
            return value.Length > 2 && char.IsDigit(value[0]) && value[1] is '.' or ')'
                ? value[2..] : value;
        }));
    }

    private static string[] Clean(IEnumerable<string> drafts) => drafts
        .Select(draft => draft.Trim())
        .Where(draft => draft.Length is > 0 and <= 480 && !draft.StartsWith("```"))
        .Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToArray();

    public static string Append(string original, string reply) =>
        string.IsNullOrWhiteSpace(original) ? reply : original + " " + reply;
}
