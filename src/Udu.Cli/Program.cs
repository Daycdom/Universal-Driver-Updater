using System.Text;
using Udu.Cli;
using Udu.Windows;

Console.OutputEncoding = Encoding.UTF8;
return new CommandLine(Console.Out, Console.Error, WindowsHardwareScanner.Scan).Run(args);
