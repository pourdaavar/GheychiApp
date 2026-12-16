using System.Globalization;
using System.Text.Json.Nodes;
using Gheychi.Core.Integrations;

namespace Gheychi.Infrastructure.Integrations;

public sealed class GoogleOrganizer(HttpClient client) : CloudApi(client), IGoogleTasksService, IGoogleCalendarService
{
    private const string Tasks = "https://tasks.googleapis.com/tasks/v1/";
    private const string Calendar = "https://www.googleapis.com/calendar/v3/";

    public Task<IReadOnlyList<Destination>> ListsAsync(string token, CancellationToken ct) =>
        Destinations(Tasks + "users/@me/lists?maxResults=100", "title", token, ct);

    public Task<IReadOnlyList<Destination>> CalendarsAsync(string token, CancellationToken ct) =>
        Destinations(Calendar + "users/me/calendarList?minAccessRole=writer", "summary", token, ct);

    private async Task<IReadOnlyList<Destination>> Destinations(string url, string label, string token, CancellationToken ct)
    {
        var items = new List<Destination>();
        string? page = null;
        do
        {
            var data = await SendAsync(page == null ? url : url + "&pageToken=" + Uri.EscapeDataString(page), token, ct);
            if (data.TryGetProperty("items", out var rows))
                foreach (var row in rows.EnumerateArray())
                    items.Add(new Destination(row.GetProperty("id").GetString()!, row.GetProperty(label).GetString()!));
            page = data.TryGetProperty("nextPageToken", out var next) ? next.GetString() : null;
        } while (!string.IsNullOrEmpty(page));
        return items;
    }

    public Task CreateAsync(string token, string list, TaskDraft draft, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draft.Title);
        var body = new JsonObject { ["title"] = draft.Title, ["notes"] = draft.Notes };
        if (draft.Due is { } due)
            body["due"] = due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00Z";
        return Insert(Tasks + "lists/" + Uri.EscapeDataString(list) + "/tasks", token, body, ct);
    }

    public Task CreateAsync(string token, string calendar, EventDraft draft, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(draft.Title);
        if (draft.AllDay ? draft.End.Date < draft.Start.Date : draft.End <= draft.Start)
            throw new ArgumentException(nameof(draft.End));

        JsonObject When(DateTimeOffset at, bool end) => draft.AllDay
            ? new() { ["date"] = at.Date.AddDays(end ? 1 : 0).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) }
            : new() { ["dateTime"] = at.ToString("O", CultureInfo.InvariantCulture) };

        var body = new JsonObject
        {
            ["id"] = draft.Id, ["summary"] = draft.Title, ["description"] = draft.Notes,
            ["location"] = draft.Location, ["start"] = When(draft.Start, false), ["end"] = When(draft.End, true),
            ["reminders"] = draft.ReminderMinutes is int minutes
                ? new JsonObject { ["useDefault"] = false, ["overrides"] = new JsonArray(
                    new JsonObject { ["method"] = "popup", ["minutes"] = minutes }) }
                : new JsonObject { ["useDefault"] = true }
        };
        return Insert(Calendar + "calendars/" + Uri.EscapeDataString(calendar) + "/events", token, body, ct);
    }

    private async Task Insert(string url, string token, JsonObject body, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            var result = await SendAsync(url, token, ct, body);
            if (result.TryGetProperty("id", out var id) && !string.IsNullOrEmpty(id.GetString())) return;
        }
        catch (HttpRequestException ex) when ((int?)ex.StatusCode is >= 400 and < 500 and not (408 or 409)) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException or InvalidOperationException) { }
        throw new SaveUnconfirmedException();
    }
}
