# Verify that a newer BAM keeps the settings, installations and pairing written by an older build.
# Both executables must be EnableBamVerification builds, which accept
# --verification-profile and --verification-skip-discovery.
#
#   pwsh -NoProfile -ExecutionPolicy Bypass -File ./scripts/Test-ReleaseUpgrade.ps1 -Old <old BAM.exe> -New <new BAM.exe>
param(
    [Parameter(Mandatory)][string] $Old,
    [Parameter(Mandatory)][string] $New
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$rig = New-Item -ItemType Directory (Join-Path $root ('.local/release-upgrade-' + [guid]::NewGuid().ToString('N')))
$profile = (New-Item -ItemType Directory (Join-Path $rig.FullName 'profile')).FullName
$app = Join-Path $rig.FullName 'MaaEnd.exe'
$launcher = Join-Path $rig.FullName 'OwnLauncher.exe'
Copy-Item -LiteralPath $Old -Destination $app
Copy-Item -LiteralPath $Old -Destination $launcher
$installations = Join-Path $profile 'installations.json'
@{ SchemaVersion = 1; Programs = @(@{
    Id = [guid]::NewGuid(); Name = '升级夹具'; Kind = 1
    InstallDirectory = $rig.FullName; WorkerPaths = @($app)
    Entry = @{ OriginalPath = $app; TargetPath = $app; WorkingDirectory = $rig.FullName; Arguments = '' }
    Emulator = @{ WaitSeconds = 7; Entry = @{
        OriginalPath = $launcher; TargetPath = $launcher; WorkingDirectory = $rig.FullName; Arguments = '--instance 2'
    } }
    EmulatorMonitor = @{ ImagePath = $launcher }
}) } | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $profile 'installations.json') -Encoding utf8
$settings = Join-Path $profile 'settings.json'
$runtime = @(dotnet --list-runtimes | Where-Object { $_ -match '^Microsoft\.WindowsDesktop\.App \d' } | Select-Object -Last 1)
if ($runtime.Count -eq 0 -or $runtime[0] -notmatch '^Microsoft\.WindowsDesktop\.App (\S+) \[(.+)\]') { throw 'Windows Desktop runtime missing.' }
$runtimeDirectory = Join-Path $Matches[2] $Matches[1]
foreach ($assembly in 'UIAutomationTypes','UIAutomationClient') { Add-Type -Path (Join-Path $runtimeDirectory "$assembly.dll") }
Add-Type -Path (Join-Path $root 'scripts/DesktopSmoke.Native.cs')
function Get-BamVersion([string] $exe) {
    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
    $text = if ($info.ProductVersion) { $info.ProductVersion } else { $info.FileVersion }
    if ($text -match '^\d+\.\d+\.\d+(?:-[0-9A-Za-z.]+)?') { return $Matches[0] }
    throw "Cannot read the BAM version from $exe."
}
function Wait-Value([scriptblock] $read, [string] $failure) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while ($timer.Elapsed.TotalSeconds -lt 10) {
        $value = & $read
        if ($value) { return $value }
        Start-Sleep -Milliseconds 75
    }
    throw $failure
}
function Find-Control($scope, $property, [string] $value) {
    $scope.FindFirst([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.PropertyCondition]::new($property, $value))
}
function Test-Version([string] $exe, [string] $version, [bool] $reduceBefore, [bool] $toggle) {
    $info = [Diagnostics.ProcessStartInfo]::new($exe)
    $info.UseShellExecute = $false
    $info.WorkingDirectory = Split-Path $exe
    foreach ($arg in '--verification-profile', $profile, '--verification-skip-discovery') { $info.ArgumentList.Add($arg) }
    $process = [Diagnostics.Process]::Start($info)
    try {
        $handle = Wait-Value { $process.Refresh(); if ([BamSmokeWindow]::IsOwned($process.MainWindowHandle,$process.Id)) { $process.MainWindowHandle } } 'No owned BAM window.'
        $window = [Windows.Automation.AutomationElement]::FromHandle($handle)
        $name = [Windows.Automation.AutomationElement]::NameProperty
        $id = [Windows.Automation.AutomationElement]::AutomationIdProperty
        [void](Wait-Value { Find-Control $window $name "BAM $version" } 'Version label missing.')
        [void](Wait-Value { Find-Control $window $name '升级夹具' } 'Managed installation is missing.')
        [void](Wait-Value { $pair = Find-Control $window $id 'ScriptEmulatorAction'; if ($pair -and $pair.Current.IsEnabled) { $pair } } 'Pair is unavailable.')
        $nav = Wait-Value { Find-Control (Find-Control $window $name '主导航') $name '设置' } 'Settings navigation missing.'
        $nav.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        $item = Wait-Value { Find-Control $window $id 'ReduceMotion' } 'Reduce motion setting missing.'
        $pattern = $item.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern)
        if (($pattern.Current.ToggleState -eq 'On') -ne $reduceBefore) { throw 'Settings preservation check failed.' }
        if ($toggle) { $pattern.Toggle() }
        if (-not $process.CloseMainWindow() -or -not $process.WaitForExit(5000) -or $process.ExitCode) { throw 'BAM did not close normally.' }
    } finally {
        if (-not $process.HasExited) { $process.Kill(); [void]$process.WaitForExit(3000) }
        $process.Dispose()
    }
}
$oldVersion = Get-BamVersion $Old
$newVersion = Get-BamVersion $New
if ($oldVersion -eq $newVersion) { throw 'Select two different BAM versions.' }
Test-Version $Old $oldVersion $false $true
$backup = Join-Path $rig.FullName 'old-profile-backup'
Copy-Item -LiteralPath $profile -Destination $backup -Recurse
$initialSettings = (Get-FileHash $settings).Hash
$initialInstallations = (Get-FileHash $installations).Hash
Test-Version $New $newVersion $true $true
if ((Get-FileHash $installations).Hash -ne $initialInstallations -or
    (Get-FileHash "$settings.bak").Hash -ne $initialSettings -or
    (Get-FileHash $settings).Hash -eq $initialSettings) { throw 'BAM settings backup or installation preservation failed.' }
Move-Item -LiteralPath $profile -Destination (Join-Path $rig.FullName 'new-profile')
Copy-Item -LiteralPath $backup -Destination $profile -Recurse
Test-Version $Old $oldVersion $true $false
if ((Get-FileHash $settings).Hash -ne $initialSettings -or (Get-FileHash $installations).Hash -ne $initialInstallations) {
    throw 'Rollback did not preserve the backup payload.'
}
"PASS $oldVersion settings read by $newVersion with the prior settings backup, installation/pair/monitor bytes preserved, $oldVersion opens the restored snapshot."
