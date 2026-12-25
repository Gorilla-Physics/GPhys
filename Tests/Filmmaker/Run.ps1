param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$Harmony,
    [string]$Newtonsoft,
    [string]$Ffmpeg = 'C:\OctoPrint\ffmpeg.exe',
    [string]$Only,
    [string]$ProjectPath = (Join-Path $env:TEMP "GPhysFilmTest-$([Guid]::NewGuid().ToString('N'))")
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
if (-not $Harmony) {
    $core = & dotnet msbuild (Join-Path $repo 'GPhys/GPhys.csproj') -getProperty:BepInExAssemblyPath
    if ($LASTEXITCODE -ne 0) { throw 'Could not resolve the GPhys Harmony assembly.' }
    $Harmony = Join-Path $core '0Harmony.dll'
}
if (-not $Newtonsoft) {
    $managed = & dotnet msbuild (Join-Path $repo 'GPhys/GPhys.csproj') -getProperty:GameAssemblyPath
    if ($LASTEXITCODE -ne 0) { throw 'Could not resolve the game assembly folder.' }
    $Newtonsoft = Join-Path $managed 'Newtonsoft.Json.dll'
}
if (-not (Test-Path -LiteralPath $Newtonsoft -PathType Leaf)) { throw "Newtonsoft.Json not found at $Newtonsoft." }
if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }
if (-not (Test-Path -LiteralPath $Harmony -PathType Leaf)) { throw "Harmony not found at $Harmony." }
if (Test-Path -LiteralPath $ProjectPath) { throw 'Choose a fresh directory for the isolated test project.' }

$project = New-Item -ItemType Directory -Path $ProjectPath
foreach ($folder in @('Assets', 'Assets/Editor', 'Assets/Plugins', 'Assets/Filmmaker', 'Packages', 'ProjectSettings')) {
    New-Item -ItemType Directory -Path (Join-Path $project.FullName $folder) | Out-Null
}
$assets = Join-Path $project.FullName 'Assets'
Get-ChildItem -LiteralPath (Join-Path $repo 'GPhys/Types/Filmmaker') -Filter '*.cs' |
    Where-Object Name -ne 'FilmGPhysHost.cs' |
    Copy-Item -Destination (Join-Path $assets 'Filmmaker')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'FilmmakerRegression.cs') -Destination $assets
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'FilmTestPlayer.cs') -Destination (Join-Path $assets 'Editor')
$plugins = Join-Path $assets 'Plugins'
Copy-Item -LiteralPath $Harmony -Destination (Join-Path $plugins '0Harmony.dll')
Copy-Item -LiteralPath $Newtonsoft -Destination (Join-Path $plugins 'Newtonsoft.Json.dll')
Get-ChildItem -LiteralPath (Split-Path -Parent $Harmony) -Filter '*.dll' |
    Where-Object Name -match '^(MonoMod\..*|Mono\.Cecil.*)\.dll$' |
    Copy-Item -Destination $plugins
$version = (Get-Item -LiteralPath $Unity).VersionInfo.ProductVersion -split '[_ ]', 2
"m_EditorVersion: $($version[0])" | Set-Content -LiteralPath (Join-Path $project.FullName 'ProjectSettings/ProjectVersion.txt')
@{
    dependencies = @{
        'com.unity.modules.animation' = '1.0.0'
        'com.unity.modules.assetbundle' = '1.0.0'
        'com.unity.modules.audio' = '1.0.0'
        'com.unity.modules.imageconversion' = '1.0.0'
        'com.unity.modules.imgui' = '1.0.0'
        'com.unity.modules.jsonserialize' = '1.0.0'
        'com.unity.modules.particlesystem' = '1.0.0'
        'com.unity.modules.physics' = '1.0.0'
        'com.unity.modules.screencapture' = '1.0.0'
        'com.unity.modules.ui' = '1.0.0'
        'com.unity.modules.video' = '1.0.0'
    }
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $project.FullName 'Packages/manifest.json')

$buildLog = Join-Path $project.FullName 'build.log'
$playerLog = Join-Path $project.FullName 'player.log'
$result = Join-Path $project.FullName 'result.txt'
Write-Output "Filmmaker test project $($project.FullName)"
$editor = Start-Process -FilePath $Unity -ArgumentList @(
    '-batchmode', '-projectPath', ('"{0}"' -f $project.FullName), '-executeMethod', 'FilmTestPlayer.Build', '-logFile', ('"{0}"' -f $buildLog)
) -WindowStyle Hidden -PassThru
Wait-Process -InputObject $editor -Timeout 600
if ($editor.ExitCode -ne 0) {
    Select-String -LiteralPath $buildLog -Pattern 'error CS' | Select-Object -First 30 | ForEach-Object { Write-Output $_.Line }
    throw "Filmmaker test player build failed. See $buildLog."
}

$arguments = @('-screen-width', '1280', '-screen-height', '720', '-screen-fullscreen', '0', '-force-d3d11',
    '-filmTestResult', ('"{0}"' -f $result), '-logFile', ('"{0}"' -f $playerLog))
if ($Ffmpeg) { $arguments += @('-ffmpeg', ('"{0}"' -f $Ffmpeg)) }
if ($Only) { $arguments += @('-filmTestOnly', $Only) }
$player = Start-Process -FilePath (Join-Path $project.FullName 'Player/FilmmakerRegression.exe') -ArgumentList $arguments -PassThru
Wait-Process -InputObject $player -Timeout 300
if (-not (Test-Path -LiteralPath $result)) { throw "The Filmmaker player did not report a result. See $playerLog." }
$message = Get-Content -Raw -LiteralPath $result -ErrorAction Stop
if ($player.ExitCode -ne 0 -or $message -notlike 'PASS *') { throw "$message See $playerLog." }
Write-Output $message
