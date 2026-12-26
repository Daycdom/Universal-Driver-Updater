using System.Xml;
using Udu.Core;

namespace Udu.Providers;

internal static class CatalogXml
{
    /// <exception cref="InvalidDataException">The text is not XML.</exception>
    public static XmlDocument Load(byte[] content)
    {
        try
        {
            using var stream = new MemoryStream(content);
            using var reader = XmlReader.Create(
                stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            var document = new XmlDocument { XmlResolver = null };
            document.Load(reader);
            return document;
        }
        catch (XmlException e)
        {
            throw new InvalidDataException("A catalog is damaged.", e);
        }
    }
}

internal static class WindowsRelease
{
    private const int FirstWindows11Build = 22000;

    /// <summary>10 or 11, or null for any other or unknown version. Both call themselves 10.0.</summary>
    public static int? Of(ComputerInfo computer) =>
        Version.TryParse(computer.WindowsVersion, out var version) && version.Major == 10
            ? version.Build >= FirstWindows11Build ? 11 : 10
            : null;
}
