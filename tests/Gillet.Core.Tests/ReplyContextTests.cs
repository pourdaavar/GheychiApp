using System.Text.Json;
using Gillet.Core.Integrations;
using Xunit;

namespace Gillet.Core.Tests;

public class ReplyContextTests
{
    private static readonly DateTime Now = new(2026, 12, 17, 18, 0, 0);

    [Fact]
    public void KeepsSpeakerOrderAndPersianStyleWhileSkippingSensitiveMessages()
    {
        var raw = ReplyContext.Build([
            new("old private question", false, Now.AddDays(-20)),
            new("دمت گرم", true, Now.AddDays(-10)),
            new("فردا بریم؟", false, Now.AddMinutes(-7)),
            new("Your verification code is 472918", false, Now.AddMinutes(-6)),
            new("اوکی", true, Now.AddMinutes(-4)),
            new("چه ساعتی؟", false, Now.AddMinutes(-2))
        ], Now);
        Assert.NotNull(raw);
        Assert.Contains("دمت گرم", raw);
        Assert.DoesNotContain("472918", raw);
        Assert.DoesNotContain("old private question", raw);
        using var json = JsonDocument.Parse(raw);
        var root = json.RootElement;
        var history = root.GetProperty("conversation");
        Assert.Equal(2, history.GetArrayLength());
        Assert.Equal("them", history[0].GetProperty("from").GetString());
        Assert.Equal("me", history[1].GetProperty("from").GetString());
        Assert.Equal("اوکی", history[1].GetProperty("text").GetString());
        Assert.Equal("چه ساعتی؟", root.GetProperty("latestFromThem").GetString());
        Assert.Equal(2, root.GetProperty("minutesSinceLatest").GetInt32());
    }

    [Fact]
    public void RejectsSensitiveOrOutgoingLatestInsteadOfAnsweringAnOlderMessage()
    {
        var first = new ReplyTurn("hello", false, Now);
        Assert.Null(ReplyContext.Build([first, new("done", true, Now)], Now));
        Assert.Null(ReplyContext.Build([first, new("code: 432198", false, Now)], Now));
        Assert.Null(ReplyContext.Build([], Now));
    }

    [Fact]
    public void LimitsHistoryAndKeepsStyleExamplesDistinct()
    {
        var turns = Enumerable.Range(1, 40).Select(i => new ReplyTurn($"reply {i}", true, Now)).ToList();
        turns.Add(new("hello", false, Now));
        using var json = JsonDocument.Parse(ReplyContext.Build(turns, Now)!);
        var root = json.RootElement;
        Assert.Equal(10, root.GetProperty("conversation").GetArrayLength());
        Assert.Equal(3, root.GetProperty("myEarlierStyleExamples").GetArrayLength());
        Assert.Equal("reply 30", root.GetProperty("myEarlierStyleExamples")[0].GetString());
    }
}
