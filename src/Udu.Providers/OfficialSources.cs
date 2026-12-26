using Udu.Core;

namespace Udu.Providers;

/// <summary>Asks the module for each manufacturer, or points to the support page of one without a module.</summary>
/// <remarks>HP has none on purpose: like NVIDIA's, its terms do not allow programs to gather data from its sites.</remarks>
public sealed class OfficialSources(OfficialSiteClient client, CatalogStore catalogs) : IDriverSource
{
    private readonly SupportPageSource _supportPages = new();
    private readonly Dictionary<string, IDriverSource> _modules = new()
    {
        ["amd"] = new AmdSource(client),
        ["asmedia"] = new ChipsOnlySource(),
        ["asrock"] = new BoardSource(),
        ["asus"] = new BoardSource(),
        ["dell"] = new DellSource(catalogs),
        ["gigabyte"] = new BoardSource(),
        ["intel"] = new IntelSource(),
        ["lenovo"] = new LenovoSource(catalogs),
        ["mediatek"] = new ChipsOnlySource(),
        ["msi"] = new BoardSource(),
        ["nvidia"] = new NvidiaSource(),
        ["qualcomm"] = new ChipsOnlySource(),
    };

    public Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(question);

        return _modules.GetValueOrDefault(question.Manufacturer.Id, _supportPages).AskAsync(question, cancellation);
    }
}
