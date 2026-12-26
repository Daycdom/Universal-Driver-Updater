namespace Udu.Core;

/// <summary>The sentence a user reads for each result.</summary>
public static class ResultText
{
    public static string For(DriverResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var maker = DisplayText.Clean(result.Manufacturer) is { Length: > 0 } name ? name : "the manufacturer";
        var installed = result.InstalledVersion is { } version
            ? result.Device.HasMakerDriver
                ? $"You have version {version}."
                : "It uses a driver built into Windows now."
            : result.Device.IsMissingDriver ? "No driver is installed now." : "";
        var driver = DisplayText.Clean(result.DriverName) is { Length: > 0 } title ? $" of \"{title}\"" : "";
        return (result.Kind switch
        {
            ResultKind.UpdateAvailable => result.OfferedVersion is { } offered
                ? $"Version {offered}{driver} is available from {maker}{(result.Download is null ? "'s page, where the download has to start" : "")}. {installed}"
                : $"A driver is available from {maker}. {installed}",
            ResultKind.UpToDate => $"You have the latest version that {maker} lists.",
            ResultKind.ManufacturerPage => result.LookFor is { } product
                ? product == SourceAnswer.ModelOnLabel
                    ? $"Find the model name on its label, then look for it on {maker}'s driver page. {installed}"
                    : result.IsForProduct
                        ? $"Look for this part on {maker}'s page for \"{DisplayText.Clean(product)}\". {installed}"
                        : $"Look for \"{DisplayText.Clean(product)}\" on {maker}'s driver page. {installed}"
                : driver.Length > 0
                    ? $"Download \"{DisplayText.Clean(result.DriverName)}\" from {maker}'s page for it. {installed}"
                    : $"{Capital(maker)} lists the drivers for this product on its page. {installed}",
            ResultKind.FinalVersion =>
                $"{Capital(maker)} no longer updates this product. This is its last driver. {installed}",
            ResultKind.NoneAvailable =>
                $"{Capital(maker)} does not offer a driver for this device on your version of Windows. "
                + (result.Device.IsMissingDriver ? installed : "Your current driver stays as it is."),
            ResultKind.ProvidedByWindows when result.Device.HasProblem => "Uses a driver built into Windows.",
            ResultKind.ProvidedByWindows => "Uses a driver built into Windows. Nothing to download.",
            _ => Failure(result, maker),
        }).Trim() + (result.Device.HasProblem ? Problem(result.Device) : "");
    }

    private static string Problem(Device device) => device.ProblemCode == Device.WaitsForAnother
        ? $" Windows reports that it is waiting for another device (code {device.ProblemCode}). Missing drivers for other parts can cause this."
        : $" Windows reports that it is not working (code {device.ProblemCode}). "
            + (device.ProductId is null ? "Restart the PC." : "Unplug it and plug it in again, or restart the PC.")
            + (device.UsbPort is { } socket
                ? $" It is in port {socket.Port} of USB hub {socket.Hub}. These are Windows' own numbers, and are not marked on the PC."
                : "");

    private static string Failure(DriverResult result, string maker) => result.Failure switch
    {
        CheckFailure.UnknownManufacturer => "Could not check: this device does not say who made it.",
        CheckFailure.UnsupportedManufacturer =>
            $"Could not check: this was made by {maker}, whose official site is not in our list yet.",
        CheckFailure.SourceUnreachable =>
            $"Could not check: {maker}'s site did not respond. Check your connection and try again.",
        CheckFailure.UnreadableResponse =>
            $"Could not check: {maker}'s site replied in a way this program does not understand.",
        CheckFailure.UnofficialLink =>
            $"Could not check: {maker}'s site pointed to a different company's site, so the link was blocked.",
        _ => "Could not check.",
    } + (result.Page is null ? "" : " You can look on its support page.");

    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
