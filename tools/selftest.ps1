# Runs the in-game integration test (see Source/RimCiv/SelfTest.cs) in a throwaway data folder,
# so the player's saves, config and mod list are never touched.
param(
    [string]$DataDir,
    [int]$Days = 30,
    [string[]]$ExtraMods = @(),
    [string]$ModsFrom,  # take the mod list from an existing ModsConfig.xml (read-only)
    [switch]$Load,      # reopen the save a previous run in this DataDir left behind
    [int]$LoadDays = 0, # with -Load: keep the loaded game running this many days
    [double]$Coverage = 0, # planet coverage for the new test world (0: the quick test's default, 0.3)
    [int]$TimeoutMinutes = 0,  # 0: 3 minutes to load plus 1 per game day
    [Parameter(Mandatory = $true)]
    [string]$RimWorldDir
)

$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force "$DataDir\Config" | Out-Null

$mods = @("brrainz.harmony", "ludeon.rimworld", "ludeon.rimworld.royalty", "ludeon.rimworld.ideology",
          "ludeon.rimworld.biotech", "ludeon.rimworld.anomaly", "ludeon.rimworld.odyssey") + $ExtraMods + @("rimciv.core")
if ($ModsFrom) {
    [xml]$config = Get-Content $ModsFrom -Raw
    $mods = @($config.ModsConfigData.activeMods.li) + @("rimciv.core")
}
$items = ($mods | Select-Object -Unique | ForEach-Object { "    <li>$_</li>" }) -join "`n"
@"
<?xml version="1.0" encoding="utf-8"?>
<ModsConfigData>
  <version>1.6.4630 rev467</version>
  <activeMods>
$items
  </activeMods>
</ModsConfigData>
"@ | Out-File "$DataDir\Config\ModsConfig.xml" -Encoding utf8

$log = Join-Path $DataDir "test.log"
if (Test-Path $log) { Remove-Item $log }
$mode = if ($Load) { "-rimcivload -rimcivdays=$LoadDays" } else { "-quicktest -rimcivtest=$Days" + $(if ($Coverage -gt 0) { " -rimcivcoverage=$($Coverage.ToString([Globalization.CultureInfo]::InvariantCulture))" } else { "" }) }
# Quoted: the scratch path may contain spaces, and Start-Process joins these into one command line.
$arguments = "$mode `"-savedatafolder=$DataDir`" -logfile `"$log`" -popupwindow -screen-width 1024 -screen-height 720"
$process = Start-Process -FilePath (Join-Path $RimWorldDir "RimWorldWin64.exe") -ArgumentList $arguments -PassThru
Write-Output "Started pid $($process.Id), log: $log"
if ($TimeoutMinutes -le 0) { $TimeoutMinutes = if ($Load) { 3 + $LoadDays } else { 3 + $Days } }
if (-not $process.WaitForExit($TimeoutMinutes * 60000)) {
    Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
    Write-Output "TIMEOUT: stopped after $TimeoutMinutes minutes"
    exit 1
}
Write-Output "Exited with $($process.ExitCode)"

