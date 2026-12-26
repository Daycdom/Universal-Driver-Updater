namespace Udu.Core;

/// <summary>Points to the manufacturer's driver page and says what to look for there. Uses no network.</summary>
public sealed class SupportPageSource : IDriverSource
{
    public Task<SourceAnswer> AskAsync(DriverQuestion question, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(question);

        var lookFor = question.Role == SourceRole.ComputerMaker
            ? question.Computer.Model ?? question.Computer.BoardModel ?? SourceAnswer.ModelOnLabel
            : question.Part.Product?.SearchName ?? question.Part.Name;
        return Task.FromResult<SourceAnswer>(new SourceAnswer.ProductPage(
            question.Manufacturer.Name, question.Manufacturer.PageFor(question.Part.Type), LookFor: lookFor));
    }
}
