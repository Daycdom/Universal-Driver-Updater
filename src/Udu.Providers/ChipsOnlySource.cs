using Udu.Core;

namespace Udu.Providers;

/// <summary>For chip makers that leave drivers to the maker of the PC or board.</summary>
/// <remarks>
/// Read on 2026-12-26. Qualcomm (qualcomm.com/drivers): "Qualcomm does not currently offer drivers or end-user support
/// for other products that include our components." MediaTek: "Please contact your device manufacturer website for
/// product driver downloads." ASMedia's site has no driver downloads.
/// </remarks>
public sealed class ChipsOnlySource : IDriverSource
{
    private readonly SupportPageSource _supportPage = new();

    public Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(question);

        // A plug-in product has a brand of its own, which may well offer a driver.
        if (question.Role == SourceRole.ProductMaker)
        {
            return Task.FromResult<SourceAnswer>(new SourceAnswer.CheckFailed(CheckFailure.UnknownManufacturer));
        }

        // Qualcomm does offer some drivers for PCs that are built around its own processors.
        return question.Part.Type == PartType.Graphics
            || string.Equals(question.Computer.Architecture, "Arm64", StringComparison.OrdinalIgnoreCase)
                ? _supportPage.AskAsync(question, cancellation)
                : Task.FromResult<SourceAnswer>(new SourceAnswer.NothingOffered(question.Manufacturer.Name));
    }
}
