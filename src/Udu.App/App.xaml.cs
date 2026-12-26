using System.IO;
using System.Windows;
using Udu.Core;
using Udu.Providers;
using Udu.Windows;

namespace Udu.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var client = new OfficialSiteClient();
        Exit += (_, _) => client.Dispose();
        var drivers = new OfficialSources(client, new CatalogStore(client, CatalogStore.DefaultFolder));

        // Like the udu command, the app can show the result for a scan that was saved on another PC.
        Func<HardwareScan> scan = e.Args is ["--from", var file]
            ? () => ScanFile.Read(File.ReadAllText(file))
            : WindowsHardwareScanner.Scan;

        // Drivers for another PC must not be installed on this one.
        var downloads = e.Args.Length > 0
            ? null
            : new Downloads(new Installers(new DriverDownload(
                client, new SignatureReader(), Path.Combine(DownloadFolder.Find(), "Universal Driver Updater"))));
        new MainWindow(new MainViewModel(scan, new DriverChecker(ManufacturerList.Default, drivers), downloads)).Show();
    }
}
