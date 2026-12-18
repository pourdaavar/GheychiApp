using Gillet.Core.Integrations;
using Xunit;

namespace Gillet.Core.Tests;

public class ReplyDraftsTests
{
    [Fact]
    public void KeepsThreeUniqueAlternativesInProviderOrder()
    {
        var choices = ReplyDrafts.Parse("""[" سلام ", "سلام", "", null, "Yes", "YES", "Later", "extra"]""");
        Assert.Equal(new[] { "سلام", "Yes", "Later" }, choices);
    }

    [Fact]
    public void AcceptsPlainAndNumberedRepliesButDoesNotLeakPartialJson()
    {
        Assert.Equal(new[] { "Hi" }, ReplyDrafts.Parse("Hi"));
        Assert.Equal(new[] { "Yes", "No" }, ReplyDrafts.Parse("1. Yes\n2) No"));
        Assert.Empty(ReplyDrafts.Parse("[\"unfinished"));
    }

    [Fact]
    public void PreservesExistingText()
    {
        Assert.Equal("Hi", ReplyDrafts.Append("", "Hi"));
        Assert.Equal("Hey there", ReplyDrafts.Append("Hey", "there"));
    }
}
