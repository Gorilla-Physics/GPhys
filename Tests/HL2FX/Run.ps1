param(
    [string]$UnityProject = 'C:\Users\Admin\GPhysUnity',
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Textures = '',
    [string]$Fixture = (Join-Path $env:TEMP ('GPhysHL2FX-' + (Get-Date -Format yyyyMMdd-HHmmss-fff))),
    [switch]$NoCopyBack
)

$ErrorActionPreference = 'Stop'
$effects = 'Assets/BundledAssets/GPhys/Models/gunship/Effects'
$gunship = 'Assets/BundledAssets/GPhys/Prefabs/Gunship_P.prefab'
$library = 'Assets/BundledAssets/GPhys/Prefabs/HL2FX.prefab'

foreach ($folder in 'Assets/Editor','Assets/Fixture','Assets/Settings','Assets/BundledAssets/GPhys/Renderer','Packages','ProjectSettings','Capture') {
    New-Item -ItemType Directory -Path (Join-Path $Fixture $folder) -Force | Out-Null
}

$modules = @{}
foreach ($name in 'ai','animation','assetbundle','audio','imageconversion','imgui','particlesystem','physics','ui','uielements','xr','jsonserialize','umbra','terrain') {
    $modules["com.unity.modules.$name"] = '1.0.0'
}
foreach ($name in 'inputsystem','render-pipelines.universal','render-pipelines.universal-config','render-pipelines.core','shadergraph','searcher','burst','collections','mathematics','ugui','rendering.light-transport','test-framework.performance','animation.rigging') {
    $package = Get-ChildItem (Join-Path $UnityProject 'Library/PackageCache') -Directory -Filter "com.unity.$name@*" | Select-Object -First 1
    if (!$package) { throw "Missing cached package $name" }
    $modules["com.unity.$name"] = 'file:' + $package.FullName.Replace('\','/')
}
@{ dependencies = $modules } | ConvertTo-Json | Set-Content (Join-Path $Fixture 'Packages/manifest.json')
foreach ($name in 'ProjectVersion.txt','ProjectSettings.asset','GraphicsSettings.asset','TagManager.asset') {
    Copy-Item (Join-Path $UnityProject "ProjectSettings/$name") (Join-Path $Fixture 'ProjectSettings')
}
Copy-Item (Join-Path $UnityProject 'Assets/Settings/*') (Join-Path $Fixture 'Assets/Settings') -Recurse
Copy-Item (Join-Path $UnityProject 'Assets/BundledAssets/GPhys/Renderer/URP-HighFidelity*') (Join-Path $Fixture 'Assets/BundledAssets/GPhys/Renderer')

$guidToPath = @{}
foreach ($meta in Get-ChildItem (Join-Path $UnityProject 'Assets') -Recurse -Filter '*.meta' -File) {
    foreach ($line in [IO.File]::ReadLines($meta.FullName)) {
        if ($line.StartsWith('guid: ')) { $guidToPath[$line.Substring(6).Trim()] = $meta.FullName.Substring(0, $meta.FullName.Length - 5); break }
    }
}
$textual = '.prefab','.mat','.controller','.anim','.asset','.shadergraph','.shadersubgraph','.overrideController','.mask','.mixer','.physicMaterial'
$seen = @{}
$todo = New-Object System.Collections.Stack
$todo.Push((Join-Path $UnityProject $gunship))
$todo.Push((Join-Path $UnityProject "$effects/HL2 Particle.shadergraph"))
$todo.Push((Join-Path $UnityProject "$effects/HL2 Particle NoZ.shadergraph"))
while ($todo.Count -gt 0) {
    $path = [IO.Path]::GetFullPath($todo.Pop())
    if ($seen.ContainsKey($path) -or !(Test-Path $path)) { continue }
    $seen[$path] = $true
    $sources = @("$path.meta")
    if ($textual -contains [IO.Path]::GetExtension($path)) { $sources += $path }
    foreach ($source in $sources) {
        if (!(Test-Path $source)) { continue }
        foreach ($m in [regex]::Matches([IO.File]::ReadAllText($source), '(?:guid: |"guid": "|"m_FunctionSource": ")([0-9a-f]{32})')) {
            $target = $guidToPath[$m.Groups[1].Value]
            if ($target -and !$seen.ContainsKey([IO.Path]::GetFullPath($target))) { $todo.Push($target) }
        }
    }
}
$root = [IO.Path]::GetFullPath($UnityProject).TrimEnd('\') + '\'
foreach ($path in $seen.Keys) {
    if (Test-Path $path -PathType Container) { continue }
    $relative = $path.Substring($root.Length)
    $destination = Join-Path $Fixture $relative
    New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
    Copy-Item -LiteralPath $path $destination
    Copy-Item -LiteralPath "$path.meta" "$destination.meta"
}
Write-Output "Copied $($seen.Count) assets for Gunship_P"

$textureTarget = Join-Path $Fixture "$effects/Textures"
New-Item -ItemType Directory -Path $textureTarget -Force | Out-Null
$projectTextures = Join-Path $UnityProject "$effects/Textures"
if (Test-Path $projectTextures) {
    Copy-Item (Join-Path $projectTextures '*') $textureTarget
    Copy-Item "$projectTextures.meta" (Split-Path $textureTarget)
} elseif (!$Textures -or !(Test-Path $Textures)) {
    throw 'No Effects/Textures in the project; pass -Textures with the PNGs extracted from the HL2 VPKs.'
}
if ($Textures -and (Test-Path $Textures)) {
    Get-ChildItem $Textures -Recurse -Filter '*.png' -File | Where-Object { $_.Name -notlike '*_360.png' -and !(Test-Path (Join-Path $textureTarget $_.Name)) } | Copy-Item -Destination $textureTarget
}
if (!(Test-Path (Join-Path $textureTarget 'strider_muzzle.png'))) {
    Copy-Item (Join-Path $UnityProject 'Assets/BundledAssets/GPhys/Icons/effects/strider_muzzle.png') $textureTarget
}
$projectMaterials = Join-Path $UnityProject "$effects/Materials"
if (Test-Path $projectMaterials) {
    New-Item -ItemType Directory -Path (Join-Path $Fixture "$effects/Materials") -Force | Out-Null
    Copy-Item (Join-Path $projectMaterials '*') (Join-Path $Fixture "$effects/Materials")
    Copy-Item "$projectMaterials.meta" (Join-Path $Fixture $effects)
}
foreach ($asset in $library, "$effects.meta") {
    $source = Join-Path $UnityProject $asset
    if (Test-Path $source) {
        Copy-Item $source (Join-Path $Fixture $asset)
        if (Test-Path "$source.meta") { Copy-Item "$source.meta" (Join-Path $Fixture "$asset.meta") }
    }
}

Copy-Item (Join-Path $PSScriptRoot 'HL2FXAssets.cs') (Join-Path $Fixture 'Assets/Editor')
Copy-Item (Join-Path $PSScriptRoot 'HL2FXShowcase.cs') (Join-Path $Fixture 'Assets/Fixture')
Copy-Item (Join-Path $PSScriptRoot '..\..\GPhys\Types\HL2FXLibrary.cs') (Join-Path $Fixture 'Assets/Fixture')

function Invoke-Unity([string]$method, [string]$log) {
    $process = Start-Process -FilePath $Unity -ArgumentList @('-batchmode','-force-d3d11','-projectPath',('"{0}"' -f $Fixture),'-executeMethod',$method,'-logFile',('"{0}"' -f (Join-Path $Fixture $log))) -WindowStyle Hidden -PassThru
    Wait-Process -InputObject $process -Timeout 1500
    return $process.ExitCode
}

Write-Output "Fixture $Fixture"
$code = Invoke-Unity 'HL2FXAssets.Apply' 'assets.log'
$report = Join-Path $Fixture 'hl2fx-assets.txt'
if (!(Test-Path $report)) { throw "Asset authoring did not run. See $(Join-Path $Fixture 'assets.log')" }
Get-Content $report
if ($code -ne 0) { throw "Asset authoring failed (exit $code)." }

$code = Invoke-Unity 'HL2FXShowcase.Begin' 'showcase.log'
$result = Join-Path $Fixture 'Capture/result.txt'
if (!(Test-Path $result)) { throw "Showcase did not finish. See $(Join-Path $Fixture 'showcase.log')" }
Get-Content $result

$video = Join-Path $PSScriptRoot 'hl2fx-showcase.mp4'
Push-Location (Join-Path $Fixture 'Capture')
try {
    & ffmpeg -hide_banner -loglevel error -y -framerate 30 -i '%05d.jpg' -vf 'subtitles=captions.srt:force_style=FontSize=13' -c:v libx264 -crf 18 -pix_fmt yuv420p -movflags +faststart $video
    if ($LASTEXITCODE -ne 0) { throw 'Video export failed.' }
} finally { Pop-Location }
Write-Output $video
if ($code -ne 0) { throw "Showcase reported failures (exit $code)." }

if (!$NoCopyBack) {
    foreach ($asset in $gunship, $library, "$library.meta", "$effects.meta") {
        Copy-Item (Join-Path $Fixture $asset) (Join-Path $UnityProject $asset) -Force
    }
    foreach ($folder in 'Textures','Materials') {
        $target = Join-Path $UnityProject "$effects/$folder"
        New-Item -ItemType Directory -Path $target -Force | Out-Null
        Copy-Item (Join-Path $Fixture "$effects/$folder/*") $target -Force
        Copy-Item (Join-Path $Fixture "$effects/$folder.meta") (Join-Path $UnityProject $effects) -Force
    }
    Write-Output "Copied the HL2FX assets and Gunship_P into $UnityProject"
}
