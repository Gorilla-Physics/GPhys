# The laser draws with the turrets' sprites. CombineTurrets.cs needs half the mod to compile, so only take the two pieces it uses.
param([string]$Objects, [string]$Live)
$text = [IO.File]::ReadAllText("$Objects/CombineTurrets.cs").Replace("`r`n", "`n")
function Get-Piece([string]$from, [string]$to) {
    $a = $text.IndexOf($from)
    $b = $text.IndexOf($to, [Math]::Max($a, 0))
    if ($a -lt 0 -or $b -lt 0) { throw "CombineTurrets.cs moved around, can't find: $from" }
    $text.Substring($a, $b - $a)
}
$material = Get-Piece '        static readonly Dictionary<string, Material> spriteMats' '        public static void IgnoreOwnCollisions'
$glow = Get-Piece '    internal sealed class TurretGlow' '    internal interface ITurretAnimEvents'
$usings = "using System.Collections.Generic;`nusing UnityEngine;`nusing static GPhys.Types.Usings;`n"
[IO.File]::WriteAllText("$Live/TurretSprites.cs", "$usings`nnamespace GPhys.Types.Objects`n{`n    internal static class CombineTurrets`n    {`n$material    }`n`n$glow}`n")
Copy-Item "$Objects/RpgLaser.cs" $Live -Force
