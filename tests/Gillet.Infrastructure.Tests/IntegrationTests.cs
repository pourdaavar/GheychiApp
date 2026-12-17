using System.Net;
using System.Text.Json;
using Gillet.Core.Integrations;
using Gillet.Infrastructure.Integrations;
using Xunit;

namespace Gillet.Infrastructure.Tests;

public class IntegrationTests
{
    private sealed class Fake(params string[] answers) : HttpMessageHandler
    {
        public List<(Uri Url, string? Auth, string Body)> Requests { get; } = [];
        public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage message, CancellationToken token)
        {
            var body = message.Content == null ? "" : await message.Content.ReadAsStringAsync(token);
            Requests.Add((message.RequestUri!, message.Headers.Authorization?.ToString(), body));
            return new HttpResponseMessage(Status) { Content = new StringContent(answers[Requests.Count - 1]) };
        }
    }

    [Fact]
    public async Task TasksKeepLocalDateAndOmitUnsetDue()
    {
        var http = new Fake("""{"id":"a"}""", """{"id":"b"}""");
        var api = new GoogleOrganizer(new HttpClient(http));
        await api.CreateAsync("token", "@default", new TaskDraft("کار", "note", new DateOnly(2026, 12, 16)), default);
        await api.CreateAsync("token", "a/b", new TaskDraft("other", "", null), default);
        Assert.Equal("Bearer token", http.Requests[0].Auth);
        Assert.Equal("2026-12-16T00:00:00Z", JsonDocument.Parse(http.Requests[0].Body).RootElement.GetProperty("due").GetString());
        Assert.DoesNotContain("due", http.Requests[1].Body);
        Assert.Contains("a%2Fb", http.Requests[1].Url.AbsoluteUri);
    }

    [Fact]
    public async Task EventsUseExclusiveAllDayEndAndKeepOffsetForTimedEvents()
    {
        var http = new Fake("""{"id":"a"}""", """{"id":"b"}""");
        var api = new GoogleOrganizer(new HttpClient(http));
        var start = new DateTimeOffset(2026, 12, 31, 9, 0, 0, TimeSpan.FromHours(3.5));
        var draft = new EventDraft("Meeting", "", "Home", start, start, true, 10, "abcde");
        await api.CreateAsync("token", "primary", draft, default);
        var allDay = JsonDocument.Parse(http.Requests[0].Body).RootElement;
        Assert.Equal("2027-01-01", allDay.GetProperty("end").GetProperty("date").GetString());
        Assert.Equal(10, allDay.GetProperty("reminders").GetProperty("overrides")[0].GetProperty("minutes").GetInt32());
        await api.CreateAsync("token", "primary", draft with { AllDay = false, End = start.AddHours(1) }, default);
        var timed = JsonDocument.Parse(http.Requests[1].Body).RootElement;
        Assert.EndsWith("+03:30", timed.GetProperty("start").GetProperty("dateTime").GetString());
        await Assert.ThrowsAsync<ArgumentException>(() => api.CreateAsync("token", "primary", draft with { AllDay = false }, default));
    }

    [Fact]
    public async Task UncertainSaveIsNeverRetried()
    {
        var http = new Fake("not-json");
        var api = new GoogleOrganizer(new HttpClient(http));
        await Assert.ThrowsAsync<SaveUnconfirmedException>(() =>
            api.CreateAsync("token", "list", new TaskDraft("title", "", null), default));
        Assert.Single(http.Requests);
    }

    [Fact]
    public async Task CalendarListFollowsPages()
    {
        var http = new Fake("""{"nextPageToken":"a+b"}""", """{"items":[{"id":"a","summary":"work"}]}""");
        var api = new GoogleOrganizer(new HttpClient(http));
        Assert.Equal("work", Assert.Single(await api.CalendarsAsync("token", default)).Name);
        Assert.Contains("pageToken=a%2Bb", http.Requests[1].Url.AbsoluteUri);
    }

    [Fact]
    public async Task ReplySeparatesTranscriptFromPreferences()
    {
        var http = new Fake("""{"choices":[{"message":{"content":" سلام "}}]}""");
        var api = new OpenRouter(new HttpClient(http));
        var input = new WritingRequest(WritingMode.Reply, "Them: خوبی؟", "Concise", "Friendly", "Persian");
        Assert.Equal("سلام", await api.GenerateAsync("secret", "provider/model", input, default));
        var request = Assert.Single(http.Requests);
        Assert.Equal("https://openrouter.ai/api/v1/chat/completions", request.Url.AbsoluteUri);
        Assert.DoesNotContain("secret", request.Body);
        var json = JsonDocument.Parse(request.Body).RootElement;
        var messages = json.GetProperty("messages");
        Assert.Contains("Concise", messages[0].GetProperty("content").GetString());
        Assert.DoesNotContain("خوبی؟", messages[0].GetProperty("content").GetString());
        Assert.Equal(input.Text, messages[1].GetProperty("content").GetString());
        Assert.Equal("provider/model", json.GetProperty("model").GetString());
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task ProviderErrorsPreserveStatus(HttpStatusCode code)
    {
        var http = new Fake("private error") { Status = code };
        var api = new OpenRouter(new HttpClient(http));
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => api.CheckAsync("key", default));
        Assert.Equal(code, error.StatusCode);
        Assert.DoesNotContain("private error", error.Message);
    }

    [Fact]
    public async Task EmptyGenerationIsRejected()
    {
        var api = new OpenRouter(new HttpClient(new Fake("""{"choices":[]}""")));
        await Assert.ThrowsAsync<JsonException>(() => api.GenerateAsync("key", "model",
            new WritingRequest(WritingMode.Write, "Hi", "", "Formal", "English"), default));
    }
}
