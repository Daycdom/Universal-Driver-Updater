using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Udu.App;

/// <summary>Text that screen readers always find. They can miss a normal TextBlock inside a list.</summary>
public sealed class ReadableText : TextBlock
{
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(TextBlock owner) : TextBlockAutomationPeer(owner)
    {
        protected override bool IsControlElementCore() => true;

        protected override bool IsContentElementCore() => true;
    }
}
