using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Gillet.Core.Integrations;

public readonly record struct ReplyTurn(string Text, bool FromMe, DateTime At);

public static class ReplyContext
{
    // Only the caller's active thread. The last turn must be the actual target, never a fallback.
    public static string? Build(IReadOnlyList<ReplyTurn> turns, DateTime now)
    {
        if (turns.Count == 0 || turns[^1].FromMe || !MessageDetails.CanSuggest(turns[^1].Text))
            return null;

        var latest = turns[^1];
        var recent = new JsonArray();
        var examples = new JsonArray();
        var budget = 4500 - latest.Text.Length;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = turns.Count - 2; i >= Math.Max(0, turns.Count - 25); i--)
        {
            var turn = turns[i];
            if (turn.Text.Length > budget || !MessageDetails.CanSuggest(turn.Text)) continue;
            if (recent.Count < 10 && latest.At - turn.At <= TimeSpan.FromDays(7))
            {
                recent.Insert(0, new JsonObject
                {
                    ["from"] = turn.FromMe ? "me" : "them",
                    ["text"] = turn.Text,
                    ["minutesBeforeLatest"] = Math.Max(0, (int)(latest.At - turn.At).TotalMinutes)
                });
                if (turn.FromMe) seen.Add(turn.Text);
            }
            else if (turn.FromMe && examples.Count < 3 && turn.Text.Length <= 240 && seen.Add(turn.Text))
                examples.Add((JsonNode?)turn.Text);
            else continue;
            budget -= turn.Text.Length;
        }

        var transcript = new JsonObject
        {
            ["myEarlierStyleExamples"] = examples,
            ["conversation"] = recent,
            ["latestFromThem"] = latest.Text,
            ["minutesSinceLatest"] = Math.Max(0, (int)(now - latest.At).TotalMinutes)
        };

        // Keep Persian readable to the model instead of expanding each character into a Unicode escape.
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
            transcript.WriteTo(writer);
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}
