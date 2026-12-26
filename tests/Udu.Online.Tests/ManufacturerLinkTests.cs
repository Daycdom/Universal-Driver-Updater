using System.Net;
using Udu.Core;
using Xunit.Abstractions;

namespace Udu.Online.Tests;

/// <summary>Opens every page we send users to. Needs the internet, so it runs on its own and once a day.</summary>
public sealed class ManufacturerLinkTests(ITestOutputHelper output) : IDisposable
{
    private readonly OfficialSiteClient _client = new();

    public static TheoryData<string, string> Pages
    {
        get
        {
            var pages = new TheoryData<string, string>();
            foreach (var maker in ManufacturerList.Default.All)
            {
                foreach (var page in maker.Pages.Values.Prepend(maker.Page))
                {
                    pages.Add(maker.Id, page);
                }
            }

            return pages;
        }
    }

    public void Dispose() => _client.Dispose();

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Page_opens_and_stays_on_the_manufacturers_own_site(string id, string page)
    {
        var maker = ManufacturerList.Default.All.Single(m => m.Id == id);
        Assert.True(HttpsLink.TryCreate(page, out var link));

        using var response = await OpenAsync(maker, link);

        // Some sites turn away automated visitors. That proves that the site is there, but not the page.
        var isBlocked = response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests
            or HttpStatusCode.ServiceUnavailable;
        output.WriteLine($"{(isBlocked ? "NOT PROVEN" : "OK")} {(int)response.StatusCode} {id} {response.RequestMessage?.RequestUri}");
        Assert.True(isBlocked || response.IsSuccessStatusCode, $"{page} answered {(int)response.StatusCode}.");
    }

    private async Task<HttpResponseMessage> OpenAsync(Manufacturer maker, HttpsLink link)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await _client.OpenAsync(maker, link);
            }
            catch (Exception e) when (attempt < 3 && (e is HttpRequestException or TaskCanceledException))
            {
                await Task.Delay(TimeSpan.FromSeconds(2 * attempt));
            }
        }
    }
}
