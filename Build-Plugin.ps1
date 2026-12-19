param(
    [string]$GameDir = 'R:\BigCityLegacy\prod_game',
    [ValidateSet('Windows','Linux','Both')][string]$Platform = 'Both'
)

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'src/EnhancedCarTuning/EnhancedCarTuning.csproj'
$dist = Join-Path $PSScriptRoot 'dist'
$game = (Resolve-Path -LiteralPath $GameDir).Path
$targets = if ($Platform -eq 'Both') { @('Windows','Linux') } else { @($Platform) }
foreach ($target in $targets) {
    $package = Join-Path $dist $target
    $stage = Join-Path $dist ("stage-$target-" + [guid]::NewGuid().ToString('N'))
    $zip = Join-Path $dist ('EnhancedCarTuning-' + $target.ToLowerInvariant() + '.zip')
    try {
        & dotnet build $project -c Release "-p:GameDir=$game" "-p:ResourcesPlatform=$target" -p:CopyToPlugins=true "-p:PluginInstallRoot=$stage"
        if ($LASTEXITCODE -ne 0) { throw "ECT build failed: $target" }
        Compress-Archive -LiteralPath (Join-Path $stage 'BepInEx') -DestinationPath $zip -Force
        $location = [IO.Path]::GetFullPath($package)
        if ((Split-Path -Parent $location) -ne [IO.Path]::GetFullPath($dist) -or
            (Split-Path -Leaf $location) -notin @('Windows','Linux')) { throw "Unsafe output path: $location" }
        if (Test-Path -LiteralPath $location) {
            if ((Get-Item -LiteralPath $location).Attributes -band [IO.FileAttributes]::ReparsePoint) {
                throw "Output path is a link: $location"
            }
            Remove-Item -LiteralPath $location -Recurse -Force
        }
        Move-Item -LiteralPath $stage -Destination $location
        Write-Output "Built: $package"
    }
    finally {
        $location = [IO.Path]::GetFullPath($stage)
        if ((Split-Path -Parent $location) -ne [IO.Path]::GetFullPath($dist) -or
            (Split-Path -Leaf $location) -notmatch '^stage-(Windows|Linux)-[0-9a-f]{32}$') { throw "Unsafe staging path: $location" }
        if (Test-Path -LiteralPath $location) { Remove-Item -LiteralPath $location -Recurse -Force }
    }
}
