param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$ProjectPath = (Join-Path $env:TEMP "GPhysSettingsTest-$([Guid]::NewGuid().ToString('N'))"),
    [string]$Captures = (Join-Path $ProjectPath 'Captures')
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }
if (Test-Path -LiteralPath $ProjectPath) { throw 'Choose a fresh directory for the isolated test project.' }
$project = (New-Item -ItemType Directory -Path $ProjectPath).FullName
New-Item -ItemType Directory -Path "$project/Assets/Editor", "$project/Packages", "$project/ProjectSettings" | Out-Null

$ugui = Get-ChildItem "$UnityProject/Library/PackageCache" -Directory -Filter 'com.unity.ugui@*' | Select-Object -First 1
if (-not $ugui) { throw 'The Unity project has no cached uGUI package.' }
@{ dependencies = @{
    'com.unity.ugui' = 'file:' + $ugui.FullName.Replace('\', '/')
    'com.unity.modules.ui' = '1.0.0'
    'com.unity.modules.imgui' = '1.0.0'
    'com.unity.modules.imageconversion' = '1.0.0'
    'com.unity.modules.physics' = '1.0.0'
} } | ConvertTo-Json | Set-Content -LiteralPath "$project/Packages/manifest.json"
Copy-Item -LiteralPath "$UnityProject/ProjectSettings/ProjectVersion.txt" -Destination "$project/ProjectSettings"
Copy-Item -LiteralPath "$UnityProject/Assets/TextMesh Pro" -Destination "$project/Assets" -Recurse

$gphys = 'BundledAssets/GPhys'
$assets = @(
    "$gphys/Prefabs/SpawnMenu_P.prefab", "$gphys/Icons/4000_1269.jpg", "$gphys/Icons/gorillatexture.png",
    "$gphys/Icons/spawn/square.png"
)
foreach ($icon in 'money_pound', 'page_gear', 'music', 'monkey', 'application_view_tile', 'world_add', 'map') {
    $assets += "$gphys/Icons/spawn/materials/icon16/$icon.png"
}
foreach ($asset in $assets) {
    $parent = Split-Path -Parent "$project/Assets/$asset"
    New-Item -ItemType Directory -Path $parent -Force | Out-Null
    Copy-Item -LiteralPath "$UnityProject/Assets/$asset", "$UnityProject/Assets/$asset.meta" -Destination $parent
}
New-Item -ItemType Directory -Path "$project/Assets/$gphys/Fonts", $Captures -Force | Out-Null
Get-ChildItem -LiteralPath "$UnityProject/Assets/$gphys/Fonts" -File | Copy-Item -Destination "$project/Assets/$gphys/Fonts"

Copy-Item -LiteralPath "$repo/GPhys/Types/SpawnMenuSettingsPage.cs", "$repo/GPhys/Types/CFGParser.cs",
    "$PSScriptRoot/SettingsPageRegression.cs" -Destination "$project/Assets/Editor"
$log = "$project/settings-page.log"
$result = "$project/settings-test-result.txt"
$editor = Start-Process -FilePath $Unity -ArgumentList @(
    '-batchmode', '-force-d3d11', '-projectPath', ('"{0}"' -f $project),
    '-executeMethod', 'SettingsPageRegression.Run', '-logFile', ('"{0}"' -f $log),
    '-settingsCaptures', ('"{0}"' -f $Captures), '-job-worker-count', '2'
) -WindowStyle Hidden -PassThru
Write-Output "Settings page test project $project"
Wait-Process -InputObject $editor -Timeout 300
if (-not (Test-Path -LiteralPath $result)) { throw "The fixture did not report a result. See $log." }
$message = Get-Content -Raw -LiteralPath $result
if ($editor.ExitCode -ne 0 -or $message -ne 'PASS') { throw "$message See $log." }
Select-String -LiteralPath $log -Pattern '^SETTINGS_PAGE_PASS' | ForEach-Object Line
Write-Output "Captures in $Captures"
