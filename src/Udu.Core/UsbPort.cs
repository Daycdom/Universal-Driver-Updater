using System.Globalization;
using System.Text.RegularExpressions;

namespace Udu.Core;

/// <summary>The socket a USB device is in, as Windows numbers it. The numbers are not printed on the PC.</summary>
public sealed partial record UsbPort(int Port, int Hub)
{
    /// <summary>Reads Windows' own form, such as "Port_#0008.Hub_#0001". Null for anything else.</summary>
    public static UsbPort? Parse(string? location) =>
        PortAndHub().Match(location ?? "") is { Success: true } match
            ? new(Number(match.Groups[1]), Number(match.Groups[2]))
            : null;

    private static int Number(Group digits) => int.Parse(digits.Value, NumberStyles.None, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^Port_#([0-9]{4})\.Hub_#([0-9]{4})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PortAndHub();
}
