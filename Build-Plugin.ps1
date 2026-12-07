param(
    [string]$GameDir='R:\BigCityLegacy\prod_game',
    [ValidateSet('Windows','Linux','Both')][string]$Platform='Both'
)
$ErrorActionPreference='Stop'
foreach($target in $(if($Platform -eq 'Both'){@('Windows','Linux')}else{@($Platform)})) {
    dotnet build (Join-Path $PSScriptRoot 'src/EnhancedCarTuning/EnhancedCarTuning.csproj') -c Release "-p:GameDir=$GameDir" "-p:ResourcesPlatform=$target" -p:CopyToPlugins=false
    if($LASTEXITCODE -ne 0){throw "ECT build failed: $target"}
    $package=Join-Path $PSScriptRoot "dist/$target"
    $destination=Join-Path $package 'BepInEx/plugins/EnhancedCarTuning'
    New-Item -ItemType Directory -Force -Path $destination | Out-Null
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "src/EnhancedCarTuning/bin/Release/$target/EnhancedCarTuning.dll") -Destination $destination -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "src/EnhancedCarTuning.Resources/bin/Release/$target/EnhancedCarTuning.Resources.dll") -Destination $destination -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README_PLATES_RU.txt') -Destination $package -Force
    Compress-Archive -Path (Join-Path $package '*') -DestinationPath (Join-Path $PSScriptRoot ("dist/EnhancedCarTuning-"+$target.ToLowerInvariant()+'.zip')) -Force
    Write-Output "Built: $package"
}
