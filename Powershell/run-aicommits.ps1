$diff = git diff --cached --numstat

$total = 0
$diff -split "`n" | ForEach-Object {
    if ($_ -match "^\s*(\d+)\s+(\d+)")
    {
        $added = $matches1
        $removed = $matches2
        $total += ($added + $removed)
    }
}

if ($total -ge 50) {
    node "C:\Users\harlo\AppData\Roaming\npm\node_modules\aicommits\dist\cli.mjs"
}
