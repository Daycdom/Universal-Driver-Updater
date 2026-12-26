# Writes the notices that go with the download: ours, then those of the exact .NET version that was packaged.
param([Parameter(Mandatory)][string] $Destination)

$ErrorActionPreference = "Stop"
$libraries = (Get-Content "src/Udu.App/bin/Release/net10.0-windows/win-x64/Udu.App.deps.json" -Raw | ConvertFrom-Json).libraries
$known = "^(Udu\.\w+|runtimepack\.Microsoft\.(NETCore|WindowsDesktop)\.App\.Runtime\.win-x64|System\.Management)/"
$unknown = $libraries.PSObject.Properties.Name -notmatch $known
if ($unknown) { throw "Check the licence of $unknown, and add it to docs/licences/README.txt" }

$packages = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $HOME ".nuget/packages" }
$runtime = @($libraries.PSObject.Properties.Name) -match "NETCore" -replace "^runtimepack\.", ""
$notices = Join-Path $packages $runtime[0].ToLowerInvariant() "THIRD-PARTY-NOTICES.TXT"
$line = "`n" + "=" * 100 + "`n"
$parts = "docs/licences/README.txt", $notices, "docs/licences/wpf.txt" | ForEach-Object { Get-Content $_ -Raw }
Set-Content $Destination ($parts -join $line)
