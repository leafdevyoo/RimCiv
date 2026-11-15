
param(
    [Parameter(Mandatory = $true)]
    [string]$RimWorldDir,

    [string]$HarmonyDll = (Join-Path $RimWorldDir "Mods\2009463077\Current\Assemblies\0Harmony.dll")
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent

dotnet build "$root\Source\RimCiv\RimCiv.csproj" -c Release --nologo -v q "-p:RimWorldDir=$RimWorldDir" "-p:HarmonyDll=$HarmonyDll"
if ($LASTEXITCODE -ne 0) { throw "Build failed" }

$target = Join-Path $RimWorldDir "Mods\RimCiv"
if (Test-Path $target) { Remove-Item $target -Recurse -Force }
New-Item -ItemType Directory -Force $target | Out-Null
foreach ($folder in "About", "1.6", "Languages") {
    Copy-Item (Join-Path $root $folder) $target -Recurse
}
Write-Output "Deployed to $target"

