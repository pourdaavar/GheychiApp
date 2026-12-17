using Gillet.Core.Integrations;
using Xunit;

namespace Gillet.Core.Tests;

public class MessageDetailsTests
{
    [Fact]
    public void ValidatesDetailsIndependently()
    {
        var details = MessageDetails.Parse("""{"title":"  خرید ","date":"2027-02-29","time":"14:45","location":"  "}""");
        Assert.Equal("خرید", details.Title);
        Assert.Null(details.Date);
        Assert.Equal(new TimeOnly(14, 45), details.Time);
        Assert.Null(details.Location);
        var valid = MessageDetails.Parse("""{"date":"2028-02-29","time":"25:00","location":"Tehran"}""");
        Assert.Equal(new DateOnly(2028, 2, 29), valid.Date);
        Assert.Equal("Tehran", valid.Location);
        Assert.Null(valid.Time);
    }

    [Fact]
    public void NoAutomaticUploadOfCodesOrLongNumbers()
    {
        Assert.False(MessageDetails.CanSuggest("Your verification code is 482913"));
        Assert.False(MessageDetails.CanSuggest("۱۲۳۴۵۶"));
        Assert.False(MessageDetails.CanSuggest(" "));
        Assert.True(MessageDetails.CanSuggest("Meet for lunch tomorrow?"));
    }
}
