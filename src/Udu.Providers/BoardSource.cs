using System.Text.RegularExpressions;
using Udu.Core;

namespace Udu.Providers;

/// <summary>Leads to a motherboard's own driver page at ASUS, MSI, ASRock or Gigabyte. Uses no network.</summary>
/// <remarks>
/// The terms of ASUS, MSI and ASRock do not allow programs to gather data from their sites, so the address is made from the
/// board's name and is not checked. The name is always shown too, for a board whose page has another address.
/// Gigabyte's addresses contain the board's revision, which most boards do not report. Only for the chipsets below does
/// one page cover all revisions. Other Gigabyte boards are found with a search.
/// </remarks>
public sealed partial class BoardSource : IDriverSource
{
    private readonly SupportPageSource _supportPage = new();

    public Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(question);

        // MSI adds its internal number: "MAG B550 TOMAHAWK (MS-7C91)".
        var (maker, role, _, computer) = question;
        var board = MsiNumber().Replace(computer.BoardModel ?? "", "").Trim();
        if (role != SourceRole.ComputerMaker || AddressFor(maker.Id, board) is not { } address
            || !HttpsLink.TryCreate(address, out var page))
        {
            return _supportPage.AskAsync(question, cancellation);
        }

        return Task.FromResult<SourceAnswer>(new SourceAnswer.ProductPage(maker.Name, page, LookFor: board, IsForProduct: true));
    }

    private static string? AddressFor(string maker, string board) => (maker, BoardName().IsMatch(board)) switch
    {
        // For ASUS laptops the board has the name of the model, such as GA402RJ, and this address works too.
        ("asus", true) => $"https://www.asus.com/supportonly/{Uri.EscapeDataString(board)}/helpdesk_download/",
        ("asrock", true) => $"https://www.asrock.com/support/index.asp?Model={Uri.EscapeDataString(board)}",

        ("gigabyte", true) when OnePageForAllRevisions().IsMatch(board) =>
            $"https://www.gigabyte.com/Motherboard/{NotInAddress().Replace(board, "-").Trim('-')}-rev-1x/support",

        // MSI laptops report only an internal number, such as MS-1562.
        ("msi", true) when !board.StartsWith("MS-", StringComparison.OrdinalIgnoreCase) && !board.Contains('/', StringComparison.Ordinal) =>
            $"https://www.msi.com/Motherboard/{NotInAddress().Replace(board, "-").Trim('-')}/support",
        _ => null,
    };

    [GeneratedRegex(@"\s*\(MS-[0-9A-Z]+\)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MsiNumber();

    // Letters, digits and what makers use between them, so that no name can lead to another part of the site.
    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9 +()/._-]{1,60}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BoardName();

    [GeneratedRegex(@"^(?:Z690|B760|X870|B850)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OnePageForAllRevisions();

    [GeneratedRegex(@"[^A-Z0-9+.]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NotInAddress();
}
