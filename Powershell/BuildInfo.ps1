$projectPath = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Definition)
$lineCount = (Get-ChildItem -Path $projectPath -Recurse -Filter *.cs | Get-Content | Measure-Object -Line).Lines
$fileCount = (Get-ChildItem -Path $projectPath -Recurse -Filter *.cs).Count
$folderCount = (Get-ChildItem -Path $projectPath -Recurse -Directory).Count
$lastBuildTime = Get-Date
$projectSize = (Get-ChildItem -Path $projectPath -Recurse | Measure-Object -Property Length -Sum).Sum / 1KB
$avgFileSize = if ($fileCount -gt 0) { $projectSize / $fileCount } else { 0 }
$largestFile = Get-ChildItem -Path $projectPath -Recurse -Filter *.cs | Sort-Object Length -Descending | Select-Object -First 1
$largestFileName = if ($largestFile) { $largestFile.Name } else { "N/A" }
$largestFileSize = if ($largestFile) { [math]::Round($largestFile.Length / 1KB, 2) } else { 0 }

$log = @"
Build Information:
------------------
Total C# Files: $fileCount
Total Folders: $folderCount
Total Lines of Code: $lineCount
Project Size (KB): {0:N2} KB
Average File Size (KB): {1:N2} KB
Largest File: $largestFileName ({2:N2} KB)
Build Timestamp: $lastBuildTime
"@ -f $projectSize, $avgFileSize, $largestFileSize

Write-Host $log
$log | Out-File -FilePath "$projectPath\Logs\BuildInfo.log" -Encoding UTF8

git add -A
