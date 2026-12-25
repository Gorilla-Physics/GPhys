# GPhys test mode client.
#
# Launch the game in test mode (and optionally run a script):
#   .\gphys-test.ps1 -Launch
#   .\gphys-test.ps1 -Launch -Script .\smoke.txt -Exit -Wait
# Talk to a running game:
#   .\gphys-test.ps1 status
#   .\gphys-test.ps1 "spawn npc_combinegunship"
#   .\gphys-test.ps1 -Interactive
#
# The game only listens on 127.0.0.1, and only when started with -gphys-test or -gphys-test-script.
# See GPhys/Types/TestMode.cs for the command list (or send "help").
[CmdletBinding()]
param(
    [Parameter(Position = 0, ValueFromRemainingArguments = $true)] [string[]] $Command,
    [switch] $Launch,
    [string] $Script,
    [string] $Out,
    [switch] $Exit,
    [switch] $Wait,
    [switch] $ViaSteam,
    [string[]] $Enable,
    [switch] $Show,
    [switch] $Interactive,
    [int] $Port = 27850,
    [int] $TimeoutSeconds = 300,
    [string] $GameDir = "C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag"
)

$ErrorActionPreference = 'Stop'

function Send-Lines([string[]] $Lines) {
    $client = [System.Net.Sockets.TcpClient]::new()
    try {
        $client.Connect('127.0.0.1', $Port)
        $client.ReceiveTimeout = $TimeoutSeconds * 1000
        $stream = $client.GetStream()
        $utf8 = [System.Text.UTF8Encoding]::new($false)
        $writer = [System.IO.StreamWriter]::new($stream, $utf8); $writer.NewLine = "`n"; $writer.AutoFlush = $true
        $reader = [System.IO.StreamReader]::new($stream, $utf8)
        foreach ($line in $Lines) {
            $writer.WriteLine($line)
            $reader.ReadLine()
        }
    }
    finally { $client.Dispose() }
}

if ($Launch) {
    $gameArgs = @('-gphys-test', '-gphys-test-port', "$Port", '-gphys-test-dir', "`"$((Get-Location).Path)`"")
    if ($Script) {
        $scriptPath = (Resolve-Path $Script).Path
        if (-not $Out) { $Out = "$scriptPath.results.jsonl" }
        $gameArgs += @('-gphys-test-script', "`"$scriptPath`"", '-gphys-test-out', "`"$Out`"")
        if (Test-Path $Out) { Remove-Item $Out }
    }
    if ($Exit) { $gameArgs += '-gphys-test-exit' }
    $features = @($Enable | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
    if ($Show) { $features += 'window' }
    if ($features.Count -gt 0) { $gameArgs += @('-gphys-test-enable', ($features -join ',')) }
    $windowStyle = if ($features -contains 'window') { 'Normal' } else { 'Minimized' }

    if ($ViaSteam) {
        Start-Process "steam://run/1533390//$($gameArgs -join ' ')/"
        $proc = $null
    }
    else {
        $proc = Start-Process -FilePath (Join-Path $GameDir 'Gorilla Tag.exe') -WorkingDirectory $GameDir -ArgumentList $gameArgs -WindowStyle $windowStyle -PassThru
    }
    Write-Host "Started Gorilla Tag in test mode on port $Port."

    if ($Wait) {
        if ($Script -and $Exit -and $proc) {
            $proc.WaitForExit()
            if (-not (Test-Path $Out)) { Write-Host "No results were written (exit code $($proc.ExitCode))."; exit 2 }
            $results = Get-Content $Out
            $results
            $summary = $results | Select-Object -Last 1 | ConvertFrom-Json
            if ($summary.summary -ne $true) { Write-Host "The script didn't finish (exit code $($proc.ExitCode))."; exit 2 }
            $failed = $results | ForEach-Object { $_ | ConvertFrom-Json } | Where-Object { $_.ok -eq $false }
            foreach ($f in $failed) { Write-Host ("FAIL line {0}: {1} -> {2}" -f $f.line, $f.command, $f.error) -ForegroundColor Red }
            if ($summary.passed) { Write-Host 'PASSED' -ForegroundColor Green; exit 0 }
            Write-Host "FAILED ($($summary.failures) line(s))" -ForegroundColor Red
            exit 1
        }
        $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
        while ((Get-Date) -lt $deadline) {
            try { Send-Lines @('wait_ready 600'); break } catch { Start-Sleep -Seconds 2 }
        }
    }
    if (-not $Command -and -not $Interactive) { return }
}

if ($Interactive) {
    Write-Host "Connected to 127.0.0.1:$Port. Type commands (help, status, ...); empty line quits."
    while ($true) {
        $line = Read-Host 'gphys'
        if ([string]::IsNullOrWhiteSpace($line)) { break }
        $reply = Send-Lines @($line)
        try { $reply | ConvertFrom-Json | ConvertTo-Json -Depth 8 } catch { $reply }
    }
    return
}

if ($Command) {
    if ($Command.Count -gt 1 -and ($Command | Where-Object { $_ -match '\s' })) { Send-Lines $Command }
    else { Send-Lines @(($Command -join ' ')) }
}
