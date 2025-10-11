param (
    $pluginPath
)

$content = Get-Content $pluginPath

# Match the BuildNumber line
$match = $content | Select-String 'BuildNumber\s*=\s*"\d+"'

if ($match) {
    $lineIndex = $match.LineNumber - 1
    $line = $content[$lineIndex]

    if ($line -match 'BuildNumber\s*=\s*"(\d+)"') {
        $build = [int]$matches[1] + 1

        # Replace the old number with the new incremented number
        $newLine = $line -replace '("\d+")', "`"$build`""
        $content[$lineIndex] = $newLine

        Set-Content $pluginPath $content
        Write-Host "BuildNumber updated to $build"
    }
    else {
        Write-Host "No valid BuildNumber pattern found in line."
    }
}
else {
    Write-Host "No BuildNumber line found in Plugin.cs"
}
