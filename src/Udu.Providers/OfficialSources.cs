using Udu.Core;

namespace Udu.Providers;

/// <summary>Asks the module for each manufacturer, or points to the support page of one without a module.</summary>
public sealed class OfficialSources(OfficialSiteClient client) : IDriverSource
{
    private readonly SupportPageSource _supportPages = new();
    private readonly Dictionary<string, IDriverSource> _modules = new()
    {
        ["amd"] = new AmdSource(client),
        ["intel"] = new IntelSource(),
        ["nvidia"] = new NvidiaSource(),
    };

    public Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(question);

        return _modules.GetValueOrDefault(question.Manufacturer.Id, _supportPages).AskAsync(question, cancellation);
    }
}
