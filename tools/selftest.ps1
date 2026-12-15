# Runs the in-game integration test (see Source/RimCiv/SelfTest.cs) in a throwaway data folder,
# so the player's saves, config and mod list are never touched.
param(
    [string]$DataDir,
    [ValidateRange(1, 10000)][int]$Days = 30,
    [switch]$Unlimited,
    [ValidateRange(4,40)][int]$CapPerTown,
    [switch]$NoImmigration,
    [switch]$Observe,    # skip scripted interventions, export daily faction statistics
    [string[]]$ExtraMods = @(),
    [string]$ModsFrom,  # read an existing ModsConfig.xml or saved .rml list
    [switch]$Load,      # reopen the save a previous run in this DataDir left behind
    [ValidateRange(0, 10000)][int]$LoadDays = 0, # with -Load: continue and save again
    [ValidateRange(0, 1)][double]$Coverage = 0, # planet coverage for the new test world (0: the quick test's default, 0.3)
    [int]$TimeoutMinutes = 0,  # 0: 3 minutes to load plus 1 per game day
    [Parameter(Mandatory = $true)]
    [string]$RimWorldDir
)

$ErrorActionPreference = "Stop"
$game = (Resolve-Path -LiteralPath $RimWorldDir).Path
$version = (Get-Content -LiteralPath "$game\Version.txt" -First 1).Trim()
if ($version -notmatch '^1\.[67]\.') { throw "Unsupported version: $version" }
$waylith = $version.StartsWith('1.7.')
$exe = if ($waylith) { "$game\RimWorld.exe" } else { "$game\RimWorldWin64.exe" }
if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Missing $exe" }
if ($Load -and ($Observe -or $ModsFrom -or $ExtraMods -or $Coverage)) { throw "Reload uses the existing world and mod list." }
if (!$Load -and $LoadDays) { throw "-LoadDays requires -Load." }
if (Get-Process -Name RimWorld,RimWorldWin64 -ErrorAction SilentlyContinue) { throw "Close RimWorld before a self-test." }
if (!$DataDir) {
    if ($Load) { throw "Specify the previous test profile with -DataDir." }
    $DataDir = Join-Path (Split-Path $PSScriptRoot -Parent) "test-runs\$(Get-Date -Format yyyyMMdd-HHmmss)"
}
if (!$Load -and (Test-Path -LiteralPath $DataDir) -and (Get-ChildItem -LiteralPath $DataDir -Force)) {
    throw "Use a new or empty test directory."
}
if (!$Load) { New-Item -ItemType Directory -Force "$DataDir\Config" | Out-Null }
$DataDir = (Resolve-Path -LiteralPath $DataDir).Path
$log = Join-Path $DataDir "test.log"
$report = Join-Path $DataDir "rimciv_selftest.txt"
$save = Join-Path $DataDir "Saves\rimciv_selftest.rws"
$configPath = Join-Path $DataDir "Config\ModsConfig.xml"
$personal = "$HOME\AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios"
if ($DataDir.TrimEnd('\') -eq $personal) { throw "Use a disposable test profile." }
$waylithLogs = Join-Path $personal "Logs"
$archive = Join-Path $DataDir ("before-" + (Get-Date -Format yyyyMMdd-HHmmss))
$mode = "-quicktest -rimcivtest=$Days"
if ($Observe) { $mode += " -rimcivobserve" }
if ($Coverage -gt 0) { $mode += " -rimcivcoverage=$($Coverage.ToString([Globalization.CultureInfo]::InvariantCulture))" }
if ($Load) {
    if (!(Test-Path -LiteralPath $save) -or !(Test-Path -LiteralPath $report) -or !(Test-Path -LiteralPath $configPath)) {
        throw "Missing self-test save, report or configuration."
    }
    $last = Select-String -LiteralPath $report -Pattern '^end AUDIT ' | Select-Object -Last 1
    if (!$last -or $last.Line -notmatch 'accounted=(\d+) .* OK$' -or !(Select-String -LiteralPath $report -Pattern '^done$' -Quiet)) {
        throw "No completed self-test audit."
    }
    $mode = "-rimcivload -rimcivdays=$LoadDays -rimcivexpected=$($Matches[1])"
    New-Item -ItemType Directory -Path $archive | Out-Null
    Copy-Item -LiteralPath $report,$save,$configPath -Destination $archive
    if (Test-Path -LiteralPath $log) { Copy-Item -LiteralPath $log -Destination $archive }
}
$previousLines = if ($Load) { (Get-Content -LiteralPath $report).Count } else { 0 }

if (!$Load) {
    $mods = @("brrainz.harmony", "ludeon.rimworld")
    if ($ModsFrom) {
        [xml]$config = Get-Content -LiteralPath $ModsFrom -Raw -Encoding UTF8
        $ids = if ($config.savedModList) { $config.savedModList.modList.ids.li } else { $config.ModsConfigData.activeMods.li }
        if (!$ids) { throw "Empty or invalid mod list" }
        $mods += $ids
    } else {
        foreach ($name in "Royalty","Ideology","Biotech","Anomaly","Odyssey") {
            if (Test-Path -LiteralPath "$game\Data\$name\About\About.xml") { $mods += "ludeon.rimworld.$name" }
        }
    }
    $mods += @($ExtraMods) + @("rimciv.core")
    $mods = $mods | ForEach-Object { $_.Trim().ToLowerInvariant() } | Select-Object -Unique
    $items = ($mods | ForEach-Object { "    <li>$([Security.SecurityElement]::Escape($_))</li>" }) -join "`n"
@"
<?xml version="1.0" encoding="utf-8"?>
<ModsConfigData>
  <version>$version</version>
  <activeMods>
$items
  </activeMods>
</ModsConfigData>
"@ | Out-File -LiteralPath $configPath -Encoding utf8
}
$requested = ([xml](Get-Content -LiteralPath $configPath -Raw -Encoding UTF8)).ModsConfigData.activeMods.li
if ($requested -contains 'torann.rimwar' -or $requested -contains 'helldan.economicsdemography') {
    throw "The list contains Rim War or Economics & Demography, incompatible with RimCiv."
}

if ($Unlimited -and $CapPerTown) { throw "Choose either Unlimited or CapPerTown." }
if ($Unlimited) { $mode += " -rimcivunlimited" }
if ($CapPerTown) { $mode += " -rimcivcap=$CapPerTown" }
if ($NoImmigration) { $mode += " -rimcivnoimmigration" }
$arguments = "$mode `"-savedatafolder=$DataDir`""
if ($waylith) {
    # Waylith rotates a global Player.log even with an isolated save folder.
    if (Test-Path -LiteralPath $waylithLogs) {
        New-Item -ItemType Directory -Force $archive | Out-Null
        Get-ChildItem -LiteralPath $waylithLogs -Filter "Player*.log" | Copy-Item -Destination $archive
    }
    $arguments += " -headless"
} else {
    $arguments += " -logfile `"$log`" -popupwindow -screen-width 1024 -screen-height 720"
}
$startedAt = [DateTime]::UtcNow
$process = Start-Process -FilePath $exe -WorkingDirectory $game -ArgumentList $arguments -WindowStyle Hidden -PassThru
Write-Output "Started pid $($process.Id), log: $log"
if ($TimeoutMinutes -le 0) { $TimeoutMinutes = if ($Load) { 3 + $LoadDays } else { 3 + $Days } }
try {
    if (-not $process.WaitForExit($TimeoutMinutes * 60000)) {
        Stop-Process -InputObject $process -Force -ErrorAction SilentlyContinue
        throw "TIMEOUT after $TimeoutMinutes minutes"
    }
} finally {
    if ($waylith) {
        $playerLog = "$waylithLogs\Player.log"
        if (!(Select-String -LiteralPath $playerLog -Pattern "^Process:\s+pid $($process.Id)$" -Quiet)) {
            throw "Waylith log does not belong to this process."
        }
        Copy-Item -LiteralPath $playerLog -Destination $log
    }
}
if (Select-String -LiteralPath $log -Pattern 'Decision log disabled until reload' -Quiet) {
    throw "RimCiv decision logging failed: $log"
}
if ($process.ExitCode -ne 0) { throw "RimWorld exit code $($process.ExitCode)" }
if (Select-String -LiteralPath $log -Pattern ' (ERROR|FATAL) |Reached max messages limit|^Exception|^Error ' -Quiet) {
    throw "Game log contains errors: $log"
}
$active = ([xml](Get-Content -LiteralPath $configPath -Raw -Encoding UTF8)).ModsConfigData.activeMods.li
$missing = $requested | Where-Object { $_ -notin $active }
if ($missing) { throw "RimWorld removed requested mods: $($missing -join ', ')" }
$lines = @(Get-Content -LiteralPath $report -Encoding UTF8 | Select-Object -Skip $previousLines)
$lines | Where-Object { $_ -match ' AUDIT |^STRATEGY |^simulated |^load ok$|^FAILED' }
if ($lines -match 'MISMATCH|^FAILED| DUPLICATE ' -or ($Load -and $lines -notcontains 'load ok')) { throw "Test failed: $report" }
if ((!$Load -or $LoadDays -gt 0) -and ($lines -notcontains 'done' -or $lines -notcontains 'saved' -or !(Test-Path -LiteralPath $save))) {
    throw "Incomplete run: $report"
}
if (!$Load -or $LoadDays -gt 0) {
    $decisions = Get-ChildItem -LiteralPath "$DataDir\RimCiv" -Filter 'decisions-*.csv' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (!$decisions -or $decisions.Length -eq 0 -or $decisions.LastWriteTimeUtc -lt $startedAt) { throw "Missing community decisions." }
    $lastDecision = Get-Content -LiteralPath $decisions.FullName -Encoding UTF8 -Tail 1
    if ($lastDecision -notmatch '^[a-f0-9]{12},[0-9]+,[0-9]+,') { throw "Invalid decision record." }
    $catalog = Get-Item -LiteralPath (Join-Path $decisions.DirectoryName ($decisions.Name -replace '^decisions-', 'economy-'))
    if ($catalog.LastWriteTimeUtc -lt $startedAt) { throw "Stale economic catalog." }
    $defs = @(Import-Csv -LiteralPath $catalog.FullName -Encoding UTF8)
    if (!$defs.Count -or !$defs[0].defName -or !$defs[0].classification) { throw "Invalid economic catalog." }
    $candidates = @($defs | Where-Object { $_.kind -eq 'recipe' -and $_.classification -eq 'candidate' })
    $unresolved = @($defs | Where-Object { $_.classification -like 'unresolved-*' })
    Write-Output "Economic catalog: $($defs.Count) rows, $($candidates.Count) candidate recipes, $($unresolved.Count) unresolved"
    $stats = Get-ChildItem -LiteralPath "$DataDir\RimCiv" -Filter 'stats-*.csv' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (!$stats) { throw "Missing daily statistics." }
    $rows = @(Import-Csv -LiteralPath $stats.FullName -Encoding UTF8)
    $current = @($rows | Where-Object { $_.session -eq $rows[-1].session })
    $daysLogged = @($current.day | Select-Object -Unique).Count
    $expectedDays = if ($Load) { $LoadDays } else { $Days }
    if ($daysLogged -ne $expectedDays) { throw "Expected $expectedDays days of statistics, found $daysLogged." }
    $summary = foreach ($key in 'births','externalImmigrants','internalArrivals','birthsBlockedByCap','deaths','battleDeaths','warsStarted','raidsOnPlayer','settlementsFounded','settlementsCollapsed') {
        "$key=$(($current | Measure-Object -Property $key -Sum).Sum)"
    }
    Write-Output "NPCs over $daysLogged days: $($summary -join ', ')"
    Write-Output "Save size: $((Get-Item -LiteralPath $save).Length) bytes"
}
Write-Output "Completed: $report"

