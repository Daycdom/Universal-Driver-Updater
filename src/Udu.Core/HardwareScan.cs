namespace Udu.Core;

/// <summary>Everything one scan found.</summary>
public sealed record HardwareScan(ComputerInfo Computer, IReadOnlyList<Device> Devices);

/// <summary>The PC itself. A value is null when the PC does not report it or reports only placeholder text.</summary>
public sealed record ComputerInfo
{
    // PC and motherboard makers leave these in place when they do not fill in the real value.
    private static readonly HashSet<string> Placeholders = new(StringComparer.OrdinalIgnoreCase)
    {
        "To be filled by O.E.M.", "To be filled by OEM", "O.E.M.", "OEM", "Default string", "Default",
        "System manufacturer", "System Product Name", "System Version", "System SKU", "SKU", "SKU Number",
        "Base Board", "BaseBoard", "Not Applicable", "Not Available", "Not Specified", "N/A", "NA", "None",
        "Unknown", "Undefined", "Invalid", "Empty", "All Series", "Type1ProductConfigId",
        "Type1Sku0", "x.x", "0", "0123456789", "123456789",
    };

    private readonly string? _maker;
    private readonly string? _model;
    private readonly string? _modelCode;
    private readonly string? _boardMaker;
    private readonly string? _boardModel;
    private readonly string? _processor;

    public string? Maker { get => _maker; init => _maker = Real(value); }

    public string? Model { get => _model; init => _model = Real(value); }

    /// <summary>The maker's own code for the model (SKU). This is the same on every PC of the model.</summary>
    public string? ModelCode { get => _modelCode; init => _modelCode = Real(value); }

    public string? BoardMaker { get => _boardMaker; init => _boardMaker = Real(value); }

    public string? BoardModel { get => _boardModel; init => _boardModel = Real(value); }

    public string? Processor { get => _processor; init => _processor = Real(value); }

    /// <summary>True for a laptop or tablet. Null when the PC does not say.</summary>
    public bool? IsPortable { get; init; }

    /// <summary>The full Windows version, such as 10.0.26100.0.</summary>
    public string? WindowsVersion { get; init; }

    /// <summary>The processor type Windows runs on, such as X64.</summary>
    public string? Architecture { get; init; }

    private static string? Real(string? value)
    {
        var text = value?.Trim().Trim('\0');
        return string.IsNullOrWhiteSpace(text) || Placeholders.Contains(text) || text.All(c => c is '.' or '-' or '*')
            ? null
            : text;
    }
}
