$rootFolder = "C:\Users\harlo\source\repos\GPhys\GPhys" 

$licenseText = @"
// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to `"Rhosyn Celyn`" and the `"Lambda Reclamation / GPhys Team`"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED `"AS IS`", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.
"@

# Split license into array of lines
$licenseLines = $licenseText -split "`r?`n"

Get-ChildItem -Path $rootFolder -Filter *.cs -Recurse | ForEach-Object {
    $filePath = $_.FullName
    $content = Get-Content -Path $filePath

    # skip if already has the header string
    if ($content -match "GPhys - Gorilla Physics") {
        Write-Host "Skipped (already has header): $filePath"
        return
    }

    # find first index of a using statement
    $usingIndex = -1
    for ($i = 0; $i -lt $content.Count; $i++) {
        if ($content[$i] -match '^\s*using\s') {
            $usingIndex = $i
            break
        }
    }

if ($usingIndex -ge 0) {
    if ($usingIndex -eq 0) {
        $newContent = $licenseLines + "" + $content
    } else {
        $beforeUsing = $content[0..($usingIndex - 1)]
        $afterUsing  = $content[$usingIndex..($content.Count - 1)]
        $newContent = $licenseLines + "" + $beforeUsing + $afterUsing
    }
} else {
    $newContent = $licenseLines + "" + $content
}

    # write back to file as lines
    Set-Content -Path $filePath -Value $newContent -Encoding UTF8
    Write-Host "Updated: $filePath"
}