param(
    [Parameter(Mandatory=$true)][string]$RimWorldDir,
    [ValidateSet("1.6","1.7")][string]$Version="1.7",
    [Parameter(Mandatory=$true)][string]$HarmonyDll
)
$ErrorActionPreference="Stop"
$root=Split-Path $PSScriptRoot -Parent
$game=(Resolve-Path $RimWorldDir).Path
$harmony=(Resolve-Path $HarmonyDll).Path
$managed=if ($Version -eq "1.7") {$game} else {Join-Path $game "RimWorldWin64_Data\Managed"}
$required=@("Assembly-CSharp.dll")
if ($Version -eq "1.7") {$required+=@("UnityStubs.dll","Waylith.dll")}
else {$required+=@("UnityEngine.CoreModule.dll","UnityEngine.IMGUIModule.dll","UnityEngine.TextRenderingModule.dll")}
foreach ($name in $required) {if (!(Test-Path (Join-Path $managed $name))) {throw "Missing $name in $managed"}}
$stage=Join-Path $root ("test-build-"+[guid]::NewGuid().ToString("N"))
$mod=Join-Path $stage "RimCiv"
New-Item -ItemType Directory -Path $mod | Out-Null
foreach ($folder in @("About","Languages")) {Copy-Item (Join-Path $root $folder) $mod -Recurse}
$versionFolder=Join-Path $mod $Version
New-Item -ItemType Directory -Path $versionFolder | Out-Null
foreach ($folder in @("Defs","Patches","Textures")) {Copy-Item (Join-Path $root "1.6\$folder") $versionFolder -Recurse}
$assemblies=Join-Path $versionFolder "Assemblies"
New-Item -ItemType Directory -Path $assemblies | Out-Null
dotnet build (Join-Path $root "Source\RimCiv\RimCiv.csproj") -c Release --nologo "-p:RimWorldVersion=$Version" "-p:RimWorldDir=$game" "-p:HarmonyDll=$harmony" "-p:OutputPath=$assemblies"
if ($LASTEXITCODE -ne 0 -or !(Test-Path (Join-Path $assemblies "RimCiv.dll"))) {throw "Build failed; no test ZIP produced. Stage: $stage"}
# Mark only the local test package; the public metadata remains at 1.6 until validation.
$about=Join-Path $mod "About\About.xml"
[xml]$xml=Get-Content $about -Raw
$xml.ModMetaData.name="RimCiv (experimental AI test)"
$xml.ModMetaData.description="EXPERIMENTAL build; not yet validated. "+$xml.ModMetaData.description
$versions=$xml.ModMetaData.supportedVersions
$versions.RemoveAll()
$li=$xml.CreateElement("li")
$li.InnerText=$Version
[void]$versions.AppendChild($li)
$xml.Save($about)
$zip=Join-Path $stage "RimCiv-$Version-ai-test.zip"
Compress-Archive -Path $mod -DestinationPath $zip
Get-FileHash (Join-Path $assemblies "RimCiv.dll") -Algorithm SHA256
Write-Output "Test ZIP: $zip"
Write-Output "Close RimWorld, back up your saves and old mod, then manually replace it. Never activate both copies."
