# CombineTurrets.cs needs half the mod to compile, so the sniper's test only gets the pieces he uses.
param([string]$Repo, [string]$UnityProject, [string]$Fixture, [string]$Runtime, [string]$Editor)
$objects = "$Repo/GPhys/Types/Objects"
$text = [IO.File]::ReadAllText("$objects/CombineTurrets.cs").Replace("`r`n", "`n")
function Get-Piece([string]$from, [string]$to) {
    $a = $text.IndexOf($from)
    $b = $text.IndexOf($to, [Math]::Max($a, 0))
    if ($a -lt 0 -or $b -lt 0) { throw "CombineTurrets.cs moved around, can't find: $from" }
    $text.Substring($a, $b - $a)
}
$targets = Get-Piece '        public static bool IsAlive(Transform t)' '        static readonly RaycastHit[] sightHits'
# the effects library isn't here, so its sprites are plain ones.
$material = '        public static Material SpriteMaterial(string texture, string bucket = null) => new Material(Shader.Find("Sprites/Default")) { mainTexture = PrecacheAsset<Texture2D>("Assets/BundledAssets/GPhys/" + texture + ".png") };' + "`n"
$glow = Get-Piece '    internal sealed class TurretGlow' '    internal interface ITurretAnimEvents'
$usings = "using GPhys.Abstracts;`nusing System.Collections.Generic;`nusing UnityEngine;`nusing static GPhys.Abstracts.GNPC;`nusing static GPhys.Types.FixtureUsings;`n"
[IO.File]::WriteAllText("$Runtime/SniperTurrets.cs", "$usings`nnamespace GPhys.Types.Objects`n{`n    internal static class CombineTurrets`n    {`n$targets$material    }`n`n$glow}`n")
foreach ($name in 'CombineSniper', 'SniperRound') {
    $code = [IO.File]::ReadAllText("$objects/$name.cs").Replace('GPhys.Types.GTHealth.DamageType', 'GTHealth.DamageType').Replace('GameBindings.IsPlayer(', 'SniperPlayer.IsPlayer(')
    [IO.File]::WriteAllText("$Runtime/$name.cs", $code)
}
Copy-Item "$Repo/Tests/CombineSniper/SniperStubs.cs" $Runtime -Force
Copy-Item "$Repo/Tests/CombineSniper/SniperClips.cs" $Editor -Force
