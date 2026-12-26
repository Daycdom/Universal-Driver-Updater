using System.Net;

namespace Udu.Core;

/// <summary>Reads pages from a manufacturer's own sites and refuses to follow a redirect anywhere else.</summary>
public sealed class OfficialSiteClient : IDisposable
{
    private const int MaxRedirects = 8;
    private readonly HttpClient _client;

    public OfficialSiteClient()
        : this(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All })
    {
    }

    /// <summary>For tests, which replace the network.</summary>
    public OfficialSiteClient(HttpMessageHandler handler)
    {
        if (handler is SocketsHttpHandler sockets)
        {
            // Each redirect must be checked here before it is followed.
            sockets.AllowAutoRedirect = false;
        }

        _client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
        _client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) UniversalDriverUpdater");
        _client.DefaultRequestHeaders.Accept.ParseAdd("*/*");
        _client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.8");
    }

    public void Dispose() => _client.Dispose();

    /// <summary>Opens a page. The caller disposes the response.</summary>
    /// <exception cref="UnofficialLinkException">The link or a redirect leads away from the manufacturer's sites.</exception>
    /// <exception cref="HttpRequestException">The site cannot be reached, or redirects without end.</exception>
    public async Task<HttpResponseMessage> OpenAsync(
        Manufacturer manufacturer, HttpsLink link, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(manufacturer);
        ArgumentNullException.ThrowIfNull(link);

        for (var redirects = 0; redirects <= MaxRedirects; redirects++)
        {
            if (!manufacturer.Owns(link))
            {
                throw new UnofficialLinkException($"{link.Uri.Host} is not one of {manufacturer.Name}'s sites.");
            }

            var response = await _client.GetAsync(link.Uri, HttpCompletionOption.ResponseHeadersRead, cancellation)
                .ConfigureAwait(false);
            if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308)
                || response.Headers.Location is not { } location)
            {
                return response;
            }

            response.Dispose();
            var next = new Uri(link.Uri, location);
            if (!HttpsLink.TryCreate(next.AbsoluteUri, out var target))
            {
                throw new UnofficialLinkException($"{manufacturer.Name}'s site redirected to an unsafe address.");
            }

            link = target;
        }

        throw new HttpRequestException($"{manufacturer.Name}'s site redirected too many times.");
    }
}

/// <summary>A link leads away from the manufacturer's own sites.</summary>
public sealed class UnofficialLinkException : Exception
{
    public UnofficialLinkException()
    {
    }

    public UnofficialLinkException(string message)
        : base(message)
    {
    }

    public UnofficialLinkException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
