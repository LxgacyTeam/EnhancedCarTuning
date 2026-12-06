param(
    [string]$GameDir='C:\Program Files (x86)\Steam\steamapps\common\MadOut2_BigCityOnline',
    [string]$Unity,
    [switch]$RebuildAssets
)
$ErrorActionPreference='Stop'
if($RebuildAssets) {
    if(!$Unity -or !(Test-Path -LiteralPath $Unity -PathType Leaf)){throw 'Pass -Unity with the Unity 2019.1.8f1 executable.'}
    $project=Join-Path $PSScriptRoot 'UnityResourcesProject'
    $log=Join-Path $PSScriptRoot 'build-logs/plate-assets-windows.log'
    New-Item (Split-Path -Parent $log) -ItemType Directory -Force | Out-Null
    $process=Start-Process -FilePath $Unity -ArgumentList @('-batchmode','-nographics','-quit','-projectPath',('"'+$project+'"'),'-executeMethod','BuildPlateAssets.BuildWindows','-logFile',('"'+$log+'"')) -WindowStyle Hidden -PassThru -Wait
    if($process.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'ECT_PLATES_OK platform=Windows')){throw "Plate asset build failed. See $log"}
}
if(!(Test-Path -LiteralPath (Join-Path $PSScriptRoot 'src/EnhancedCarTuning.Resources/assets/Windows/ect-plates.bundle'))){throw 'Build the plate assets first with -RebuildAssets -Unity ...'}
dotnet build (Join-Path $PSScriptRoot 'EnhancedCarTuning.sln') -c Release "-p:GameDir=$GameDir" -p:ResourcesPlatform=Windows -p:CopyToPlugins=false
if($LASTEXITCODE -ne 0){throw 'ECT compilation failed.'}
$destination=Join-Path $PSScriptRoot 'dist/BepInEx/plugins/EnhancedCarTuning'
New-Item $destination -ItemType Directory -Force | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'src/EnhancedCarTuning/bin/Release/Windows/EnhancedCarTuning.dll') $destination -Force
Copy-Item (Join-Path $PSScriptRoot 'src/EnhancedCarTuning.Resources/bin/Release/Windows/EnhancedCarTuning.Resources.dll') $destination -Force
Copy-Item (Join-Path $PSScriptRoot 'flags') $destination -Recurse -Force
Copy-Item (Join-Path $PSScriptRoot 'README_PLATES_RU.txt') (Join-Path $PSScriptRoot 'dist/README_PLATES_RU.txt') -Force
Write-Output $destination
