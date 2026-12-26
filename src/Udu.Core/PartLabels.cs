namespace Udu.Core;

public static class PartLabels
{
    /// <summary>The name of the group, as a user knows it.</summary>
    public static string Label(this PartType type) => type switch
    {
        PartType.ProcessorAndChipset => "Processor and chipset",
        PartType.WiredInternet => "Wired internet",
        PartType.WiFi => "Wi-Fi",
        PartType.Usb => "USB",
        PartType.Camera => "Camera or scanner",
        PartType.CardReader => "Card reader",
        PartType.Fingerprint => "Fingerprint reader",
        PartType.OtherInput => "Other input",
        PartType.WindowsComponent => "Windows",
        _ => type.ToString(),
    };
}
