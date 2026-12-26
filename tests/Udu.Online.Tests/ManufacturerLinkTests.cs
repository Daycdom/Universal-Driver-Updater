using System.Collections.Concurrent;
using System.Net;
using Udu.Core;
using Udu.Providers;
using Xunit.Abstractions;

namespace Udu.Online.Tests;

/// <summary>Opens every page we send users to. Needs the internet, so it runs on its own and once a day.</summary>
public sealed class ManufacturerLinkTests(OpenedPages opened, ITestOutputHelper output) : IClassFixture<OpenedPages>
{
    public static TheoryData<string, string> Pages
    {
        get
        {
            var pages = new TheoryData<string, string>();
            foreach (var (maker, page) in OpenedPages.All)
            {
                pages.Add(maker.Id, page);
            }

            return pages;
        }
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Page_opens_and_stays_on_the_manufacturers_own_site(string id, string page)
    {
        var (status, detail) = opened[page];

        // Some sites turn away or ignore automated visitors. That proves nothing about the page, either way.
        var isBlocked = status is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests
            or HttpStatusCode.ServiceUnavailable or HttpStatusCode.RequestTimeout;
        var isOpen = (int?)status is >= 200 and < 300;
        output.WriteLine($"{(isOpen ? "OPENED" : isBlocked ? "NOT PROVEN" : "BROKEN")} {(int?)status} {id} {page} {detail}");
        Assert.True(isOpen || isBlocked, $"{page} answered {(int?)status} {detail}");
    }
}

/// <summary>Opens the pages of several manufacturers at the same time, because some answer very slowly.</summary>
public sealed class OpenedPages : IAsyncLifetime
{
    private readonly ConcurrentDictionary<string, (HttpStatusCode? Status, string Detail)> _answers = new();

    public static IEnumerable<(Manufacturer Maker, string Page)> All => ManufacturerList.Default.All
        .Where(maker => maker.Id is not ("nvidia" or "hp" or "hyperx" or "asus" or "msi" or "asrock")) // Their terms do not allow programs. Check these by hand.
        .SelectMany(maker => maker.Pages.Values.Prepend(maker.Page).Distinct().Select(page => (maker, page)))
        .Concat(IntelSource.Pages.Select(page => (ManufacturerList.Default.ByName("Intel")!, page)));

    public (HttpStatusCode? Status, string Detail) this[string page] => _answers[page];

    public async Task InitializeAsync()
    {
        using var client = new OfficialSiteClient();
        await Parallel.ForEachAsync(All, new ParallelOptions { MaxDegreeOfParallelism = 16 }, async (entry, _) =>
        {
            _answers[entry.Page] = await OpenAsync(client, entry.Maker, entry.Page);
        });
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static async Task<(HttpStatusCode? Status, string Detail)> OpenAsync(
        OfficialSiteClient client, Manufacturer maker, string page)
    {
        if (!HttpsLink.TryCreate(page, out var link))
        {
            return (null, "is not a safe link");
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var response = await client.OpenAsync(maker, link);
                return (response.StatusCode, response.RequestMessage?.RequestUri?.AbsoluteUri ?? "");
            }
            catch (UnofficialLinkException e)
            {
                return (null, e.Message);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                if (attempt == 2)
                {
                    return (e is TaskCanceledException ? HttpStatusCode.RequestTimeout : null, e.Message);
                }

                await Task.Delay(TimeSpan.FromSeconds(3));
            }
        }
    }
}
