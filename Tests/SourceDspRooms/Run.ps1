param(
    [string]$Unity = 'C:\Program Files\Unity\Hub\Editor\6000.0.57f1\Editor\Unity.exe',
    [string]$ProjectPath = (Join-Path $env:TEMP "GPhysDspRoomTest-$([Guid]::NewGuid().ToString('N'))"),
    [string]$Out,
    [switch]$KeepProject,
    [string]$FFmpeg = 'ffmpeg'
)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path

if (-not (Test-Path -LiteralPath $Unity -PathType Leaf)) { throw "Unity editor not found at $Unity." }
if (Test-Path -LiteralPath $ProjectPath) { throw 'Choose a fresh directory for the isolated test project.' }

$project = New-Item -ItemType Directory -Path $ProjectPath
foreach ($folder in @('Assets', 'Assets/Editor', 'Packages', 'ProjectSettings')) {
    New-Item -ItemType Directory -Path (Join-Path $project.FullName $folder) | Out-Null
}
$assets = Join-Path $project.FullName 'Assets'

$dsp = Join-Path $repo 'GPhys/Types/SourceDsp'
Copy-Item -LiteralPath (Join-Path $dsp 'DspMath.cs'),
    (Join-Path $dsp 'DspTypes.cs'),
    (Join-Path $dsp 'DspPrimitives.cs'),
    (Join-Path $dsp 'DspPresetFile.cs'),
    (Join-Path $dsp 'DspEngine.cs'),
    (Join-Path $dsp 'DspEngine.Filter.cs'),
    (Join-Path $dsp 'DspEngine.Delay.cs'),
    (Join-Path $dsp 'DspEngine.ModDelay.cs'),
    (Join-Path $dsp 'DspEngine.Reverb.cs'),
    (Join-Path $dsp 'DspEngine.Diffusor.cs'),
    (Join-Path $dsp 'DspEngine.Lfo.cs'),
    (Join-Path $dsp 'DspEngine.Pitch.cs'),
    (Join-Path $dsp 'DspEngine.Envelope.cs'),
    (Join-Path $dsp 'DspEngine.Prc.cs'),
    (Join-Path $dsp 'DspEngine.Pset.cs'),
    (Join-Path $dsp 'DspAutoRoom.cs'),
    (Join-Path $dsp 'SourceDspProbes.cs'),
    (Join-Path $repo 'GPhys/Abstracts/Singleton.cs'),
    (Join-Path $PSScriptRoot 'LogShim.cs'),
    (Join-Path $PSScriptRoot 'DspRoomFixture.cs'),
    (Join-Path $PSScriptRoot 'DspRoomRegression.cs') -Destination $assets

Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'DspRoomTestPlayer.cs') -Destination (Join-Path $assets 'Editor')

New-Item -ItemType Directory -Path (Join-Path $assets 'Resources') | Out-Null
Copy-Item -LiteralPath (Join-Path $repo 'GPhys/ThirdParty/SourceDsp/dsp_presets.txt') `
    -Destination (Join-Path $assets 'Resources/dsp_presets.txt')

$version = (Get-Item -LiteralPath $Unity).VersionInfo.ProductVersion -split '[_ ]', 2
"m_EditorVersion: $($version[0])" | Set-Content -LiteralPath (Join-Path $project.FullName 'ProjectSettings/ProjectVersion.txt')
@{
    dependencies = @{
        'com.unity.modules.physics' = '1.0.0'
        'com.unity.modules.audio' = '1.0.0'
        'com.unity.modules.imageconversion' = '1.0.0'
    }
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $project.FullName 'Packages/manifest.json')

if (-not $Out) { $Out = Join-Path $project.FullName 'out' }
New-Item -ItemType Directory -Path $Out -Force | Out-Null
$shots = Join-Path $Out 'shots'
$frames = Join-Path $Out 'frames'
$wavs = Join-Path $Out 'wavs'

$buildLog = Join-Path $project.FullName 'build.log'
$playerLog = Join-Path $project.FullName 'player.log'
$result = Join-Path $Out 'result.txt'

Write-Output "DSP room test project $($project.FullName)"
Write-Output "Output $Out"

$editor = Start-Process -FilePath $Unity -ArgumentList @(
    '-batchmode', '-projectPath', ('"{0}"' -f $project.FullName),
    '-executeMethod', 'DspRoomTestPlayer.Build', '-logFile', ('"{0}"' -f $buildLog)
) -WindowStyle Hidden -PassThru
Wait-Process -InputObject $editor -Timeout 600
if ($editor.ExitCode -ne 0) { throw "DSP room test player build failed. See $buildLog." }

$player = Start-Process -FilePath (Join-Path $project.FullName 'Player/DspRoomRegression.exe') -ArgumentList @(
    '-force-d3d11', '-screen-width', '1280', '-screen-height', '720', '-screen-fullscreen', '0',
    '-dspRoomResult', ('"{0}"' -f $result),
    '-dspRoomShots', ('"{0}"' -f $shots),
    '-dspRoomFrames', ('"{0}"' -f $frames),
    '-dspRoomWavs', ('"{0}"' -f $wavs),
    '-logFile', ('"{0}"' -f $playerLog)
) -WindowStyle Minimized -PassThru
Wait-Process -InputObject $player -Timeout 300

if (-not (Test-Path -LiteralPath $result)) { throw "The DSP room player did not report a result. See $playerLog." }

$message = Get-Content -Raw -LiteralPath $result

$video = Join-Path $Out 'rooms.mp4'
if (Test-Path -LiteralPath $frames) {
    $ff = Get-Command $FFmpeg -ErrorAction SilentlyContinue
    if ($ff) {
        & $ff.Source -y -loglevel error -framerate 12 -i (Join-Path $frames '%05d.png') `
            -c:v libx264 -pix_fmt yuv420p $video
        if ($LASTEXITCODE -eq 0) { Write-Output "Video $video" }
    } else {
        Write-Output "ffmpeg not found; the frames are in $frames"
    }
}

Write-Output $message

if (-not $KeepProject -and -not $PSBoundParameters.ContainsKey('Out')) {
    Write-Output "Leaving $($project.FullName) in place so the captures survive."
}

if ($player.ExitCode -ne 0 -or $message -notlike 'PASS *') { throw "The DSP room test failed. See $playerLog." }
