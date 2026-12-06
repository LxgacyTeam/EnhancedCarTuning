param([string]$GameDir='C:\Users\yapastornapas\Desktop\platform-tools\MadOut2_BigCityOnline')
$ErrorActionPreference='Stop'
$taskRoot=Split-Path -Parent $PSScriptRoot
$project=Join-Path $taskRoot 'PlateVerificationProject'
$plugins=Join-Path $project 'Assets/Plugins'
$editor=Join-Path $project 'Assets/Editor'
New-Item $plugins,$editor,(Join-Path $project 'ProjectSettings') -ItemType Directory -Force | Out-Null
New-Item (Join-Path $project 'Packages') -ItemType Directory -Force | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'plate-verification-packages.json') (Join-Path $project 'Packages/manifest.json') -Force
Copy-Item (Join-Path $taskRoot 'UnityResourcesProject/ProjectSettings/ProjectVersion.txt') (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -Force
foreach($dll in Get-ChildItem (Join-Path $GameDir 'game_Data/Managed') -Filter '*.dll') {
    if($dll.Name -match '^(System\.|Mono\.|mscorlib|netstandard|Assembly-CSharp)' -or $dll.Name -match '^UnityEngine(\.dll|\.UI\.dll|\.[^.]+Module\.dll)$') {continue}
    Copy-Item -LiteralPath $dll.FullName -Destination $plugins -Force
}
foreach($name in @('BepInEx.dll','0Harmony.dll','Mono.Cecil.dll','MonoMod.Utils.dll','MonoMod.RuntimeDetour.dll')) {Copy-Item (Join-Path $GameDir ('BepInEx/core/'+$name)) $plugins -Force}
foreach($name in @('BigCityLegacy.dll','LegacyUIFramework.dll','LegacyUIFramework.Blur.dll','Markdig.dll')) {Copy-Item (Join-Path $GameDir ('BepInEx/plugins/BigCityLegacy/'+$name)) $plugins -Force}
Copy-Item (Join-Path $GameDir 'game_Data/Managed/System.Drawing.dll') $plugins -Force
Copy-Item (Join-Path $GameDir 'game_Data/Managed/UnityStore.dll') $plugins -Force
foreach($dll in Get-ChildItem (Join-Path $GameDir 'BepInEx/plugins/BigCityLegacy/runtime') -Filter '*.dll') {Copy-Item $dll.FullName $plugins -Force}
Copy-Item (Join-Path $GameDir 'game_Data/Managed/Assembly-CSharp.dll') (Join-Path $plugins 'ECT.TestGame.dll') -Force
Copy-Item (Join-Path $GameDir 'game_Data/Managed/Assembly-CSharp-firstpass.dll') (Join-Path $plugins 'ECT.TestGameFirstpass.dll') -Force
Copy-Item (Join-Path $taskRoot 'src/EnhancedCarTuning/bin/Release/Windows/EnhancedCarTuning.dll') $plugins -Force
Copy-Item (Join-Path $taskRoot 'src/EnhancedCarTuning.Resources/bin/Release/Windows/EnhancedCarTuning.Resources.dll') $plugins -Force
Copy-Item (Join-Path $taskRoot 'flags') $plugins -Recurse -Force
Copy-Item (Join-Path $PSScriptRoot 'PlateVerification.cs') $editor -Force
$compiler=Join-Path (Split-Path -Parent $taskRoot) 'tools/Unity2019/Editor/Data/Tools/Roslyn/csc.exe'
$rebinder=Join-Path $plugins 'RebindTestAssemblies.exe'
$compileArgs=@('/nologo','/noconfig','/nostdlib+','/target:exe',('/reference:'+(Join-Path $plugins 'Mono.Cecil.dll')),('/out:'+$rebinder),(Join-Path $PSScriptRoot 'Rebind-TestAssemblies.cs'))
foreach($name in @('mscorlib.dll','System.dll','System.Core.dll')) {$compileArgs+=('/reference:'+(Join-Path $GameDir ('game_Data/Managed/'+$name)))}
& $compiler @compileArgs
if($LASTEXITCODE -ne 0){throw 'Test assembly rebinder compilation failed.'}
& $rebinder $plugins (Join-Path $GameDir 'game_Data/Managed')
if($LASTEXITCODE -ne 0){throw 'Test assembly rebinding failed.'}
@'
{
  "name": "ECT.PlateVerification",
  "includePlatforms": ["Editor"],
  "overrideReferences": true,
  "precompiledReferences": ["EnhancedCarTuning.dll", "EnhancedCarTuning.Resources.dll", "ECT.TestGame.dll", "ECT.TestGameFirstpass.dll", "BepInEx.dll", "0Harmony.dll", "BigCityLegacy.dll", "LegacyUIFramework.dll", "Newtonsoft.Json.dll"],
  "autoReferenced": false
}
'@ | Set-Content -LiteralPath (Join-Path $editor 'ECT.PlateVerification.asmdef') -Encoding UTF8
Write-Output $project
