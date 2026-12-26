using System.Text;
using Udu.Cli;
using Udu.Core;
using Udu.Providers;
using Udu.Windows;

Console.OutputEncoding = Encoding.UTF8;
using var client = new OfficialSiteClient();
return new CommandLine(Console.Out, Console.Error, WindowsHardwareScanner.Scan, new OfficialSources(client, new CatalogStore(client, CatalogStore.DefaultFolder))).Run(args);
