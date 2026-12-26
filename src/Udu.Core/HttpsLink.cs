using System.Diagnostics.CodeAnalysis;

namespace Udu.Core;

/// <summary>A web address that is always complete and always HTTPS.</summary>
/// <remarks>This does not prove that the site is official. The official-site list does that.</remarks>
public sealed record HttpsLink
{
    private HttpsLink(Uri uri) => Uri = uri;

    public Uri Uri { get; }

    public static bool TryCreate(string? text, [NotNullWhen(true)] out HttpsLink? link)
    {
        link = null;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length > 0) // "https://dell.com@example.net" goes to example.net.
        {
            return false;
        }

        link = new HttpsLink(uri);
        return true;
    }

    public override string ToString() => Uri.AbsoluteUri;
}
