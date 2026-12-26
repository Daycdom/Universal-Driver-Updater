# Uses the packaged app the way a person does: starts it, presses "Check my PC", waits for results and closes it.
param([Parameter(Mandatory)][string] $App)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$automation = [System.Windows.Automation.AutomationElement]

function Wait-For([string] $What, [int] $Seconds, [scriptblock] $Find) {
    $end = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $end) {
        if ($process.HasExited) { throw "The app stopped with code $($process.ExitCode) before: $What" }
        $found = & $Find
        if ($found) { return $found }
        Start-Sleep -Milliseconds 250
    }
    throw "Not seen within $Seconds seconds: $What"
}

function Find-ById([string] $Id) {
    $window.FindFirst("Descendants", [System.Windows.Automation.PropertyCondition]::new($automation::AutomationIdProperty, $Id))
}

$process = Start-Process (Resolve-Path $App) -PassThru
try {
    $window = Wait-For "the window" 60 {
        $automation::RootElement.FindFirst("Children",
            [System.Windows.Automation.PropertyCondition]::new($automation::ProcessIdProperty, $process.Id))
    }
    "Window: $($window.Current.Name)"

    $check = Wait-For "the button" 10 { Find-ById "Check" }
    $check.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()

    "Result: " + (Wait-For "the results" 180 {
        $status = Find-ById "Status"
        if ($status -and $status.Current.Name -match "\d+ parts? checked") { $status.Current.Name }
    })

    $window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close()
    if (-not $process.WaitForExit(15000)) { throw "The app did not close" }
    if ($process.ExitCode -ne 0) { throw "The app closed with code $($process.ExitCode)" }
}
finally {
    if (-not $process.HasExited) { $process.Kill() }
}
