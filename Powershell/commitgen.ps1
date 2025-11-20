git add -A

$changed = git diff --cached --name-only

if (-not $changed) {
    exit 0
}

$summary = ""

foreach ($file in $changed) {
    $adds    = git diff --cached -- $file | Select-String "^\+" | Measure-Object | Select-Object -ExpandProperty Count
    $removes = git diff --cached -- $file | Select-String "^-" | Measure-Object | Select-Object -ExpandProperty Count

    if ($adds -gt 0 -and $removes -gt 0) {
        $summary += "Modified $file; "
    }
    elseif ($adds -gt 0) {
        $summary += "Added lines to $file; "
    }
    elseif ($removes -gt 0) {
        $summary += "Removed lines from $file; "
    }
    else {
        $summary += "Touched $file; "
    }
}

$final = "Auto: $summary"

git commit -m "$final"
