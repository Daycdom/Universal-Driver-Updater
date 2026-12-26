using System.Net;

namespace Udu.Core.Tests;

public class OfficialSiteClientTests
{
    private static readonly Manufacturer Dell = ManufacturerList.Default.ByName("Dell")!;

    [Fact]
    public async Task Follows_redirects_inside_the_manufacturers_sites()
    {
        using var network = new FakeNetwork(new()
        {
            ["https://dell.com/a"] = "https://www.dell.com/b",
            ["https://www.dell.com/b"] = "/c",
            ["https://www.dell.com/c"] = null,
        });
        using var client = new OfficialSiteClient(network);

        using var response = await client.OpenAsync(Dell, Link("https://dell.com/a"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["https://dell.com/a", "https://www.dell.com/b", "https://www.dell.com/c"], network.Visited);
    }

    [Theory]
    [InlineData("https://example.net/driver.exe")]
    [InlineData("//example.net/driver.exe")]
    [InlineData("http://www.dell.com/driver.exe")]
    [InlineData("ftp://www.dell.com/driver.exe")]
    [InlineData("https://www.dell.com@example.net/")]
    [InlineData("https://www.dell.com.example.net/")]
    public async Task Never_visits_another_site_after_a_redirect(string target)
    {
        using var network = new FakeNetwork(new() { ["https://dell.com/a"] = target });
        using var client = new OfficialSiteClient(network);

        await Assert.ThrowsAsync<UnofficialLinkException>(() => client.OpenAsync(Dell, Link("https://dell.com/a")));
        Assert.Single(network.Visited);
    }

    [Fact]
    public async Task Never_visits_an_unofficial_link_at_all()
    {
        using var network = new FakeNetwork([]);
        using var client = new OfficialSiteClient(network);

        await Assert.ThrowsAsync<UnofficialLinkException>(() => client.OpenAsync(Dell, Link("https://example.net/")));
        Assert.Empty(network.Visited);
    }

    [Fact]
    public async Task Gives_up_on_endless_redirects()
    {
        using var network = new FakeNetwork(new() { ["https://dell.com/a"] = "https://dell.com/a" });
        using var client = new OfficialSiteClient(network);

        await Assert.ThrowsAsync<HttpRequestException>(() => client.OpenAsync(Dell, Link("https://dell.com/a")));
        Assert.InRange(network.Visited.Count, 2, 20);
    }

    [Fact]
    public void The_real_client_does_not_follow_redirects_by_itself()
    {
        using var handler = new SocketsHttpHandler();
        using var client = new OfficialSiteClient(handler);

        Assert.False(handler.AllowAutoRedirect);
    }

    [Fact]
    public async Task Reads_a_page_and_reports_one_that_is_missing()
    {
        using var network = new FakeNetwork(new() { ["https://dell.com/a"] = "/b", ["https://dell.com/b"] = null });
        using var client = new OfficialSiteClient(network);
        Assert.Equal("Page: caf\u00e9", await client.ReadPageAsync(Dell, Link("https://dell.com/a")));

        using var broken = new OfficialSiteClient(new FixedAnswer(HttpStatusCode.NotFound, 1));
        await Assert.ThrowsAsync<HttpRequestException>(() => broken.ReadPageAsync(Dell, Link("https://dell.com/a")));
    }

    [Fact]
    public async Task Stops_reading_a_page_that_is_far_too_large()
    {
        using var client = new OfficialSiteClient(new FixedAnswer(HttpStatusCode.OK, 17 * 1024 * 1024));

        await Assert.ThrowsAsync<InvalidDataException>(() => client.ReadPageAsync(Dell, Link("https://dell.com/a")));
    }

    private static HttpsLink Link(string text) =>
        HttpsLink.TryCreate(text, out var link) ? link : throw new ArgumentException(text);

    /// <summary>Maps an address to where it redirects, or to null for a normal page.</summary>
    private sealed class FakeNetwork(Dictionary<string, string?> pages) : HttpMessageHandler
    {
        public List<string> Visited { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var address = request.RequestUri!.AbsoluteUri;
            Visited.Add(address);
            var target = pages[address];
            var response = new HttpResponseMessage(target is null ? HttpStatusCode.OK : HttpStatusCode.Found);
            if (target is not null)
            {
                response.Headers.TryAddWithoutValidation("Location", target);
            }
            else
            {
                response.Content = new StringContent("Page: caf\u00e9");
            }

            return Task.FromResult(response);
        }
    }

    private sealed class FixedAnswer(HttpStatusCode status, int size) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(new byte[size]) });
    }
}
