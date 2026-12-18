namespace Gillet.Core.Integrations;

public enum GoogleFeature { Tasks, Calendar }
public record Destination(string Id, string Name);
public record TaskDraft(string Title, string Notes, DateOnly? Due);
public record EventDraft(string Title, string Notes, string Location, DateTimeOffset Start,
    DateTimeOffset End, bool AllDay, int? ReminderMinutes, string Id);
public enum WritingMode { Write, Rewrite, Reply, Shorten, Details }
public record WritingRequest(WritingMode Mode, string Text, string Instructions, string Tone, string Language);

public interface ISecureCredentialStore
{
    string? Read();
    void Store(string? key);
}

public interface IGoogleAuthorizationService
{
    string? AccountName { get; }
    Task<string> TokenAsync(GoogleFeature feature);
    Task DisconnectAsync();
}

public interface IGoogleTasksService
{
    Task<IReadOnlyList<Destination>> ListsAsync(string token, CancellationToken ct);
    Task CreateAsync(string token, string list, TaskDraft draft, CancellationToken ct);
}

public interface IGoogleCalendarService
{
    Task<IReadOnlyList<Destination>> CalendarsAsync(string token, CancellationToken ct);
    Task CreateAsync(string token, string calendar, EventDraft draft, CancellationToken ct);
}

public interface IMessageGenerationService
{
    Task CheckAsync(string key, CancellationToken ct);
    Task<string[]> ModelsAsync(string key, CancellationToken ct);
    Task<string> GenerateAsync(string key, string model, WritingRequest request, CancellationToken ct);
}

public sealed class SaveUnconfirmedException : Exception;
