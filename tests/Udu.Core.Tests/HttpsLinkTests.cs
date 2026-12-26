namespace Udu.Core.Tests;

public class HttpsLinkTests
{
    [Fact]
    public void Accepts_a_complete_https_address()
    {
        Assert.True(HttpsLink.TryCreate("https://www.dell.com/support?x=1", out var link));
        Assert.Equal("https://www.dell.com/support?x=1", link.ToString());
        Assert.Equal("www.dell.com", link.Uri.Host);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a link")]
    [InlineData("www.dell.com/support")]
    [InlineData("/support")]
    [InlineData("//www.dell.com/support")]
    [InlineData("https://")]
    [InlineData("http://www.dell.com/")]
    [InlineData("ftp://ftp.dell.com/driver.exe")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://www.dell.com@example.net/")]
    [InlineData("https://user:password@www.dell.com/")]
    public void Refuses_everything_else(string? text)
    {
        Assert.False(HttpsLink.TryCreate(text, out var link));
        Assert.Null(link);
    }
}
