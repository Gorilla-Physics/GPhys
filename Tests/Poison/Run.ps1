# cuts the damage methods out of the real GTHealth.cs so this can't drift from what ships.
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot)
$work = Join-Path ([IO.Path]::GetTempPath()) "GPhysPoison-$([Guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $work | Out-Null
$source = [IO.File]::ReadAllText("$repo/GPhys/Types/GTHealth.cs") -replace "`r`n", "`n"
function Get-Between([string]$from, [string]$to) {
    $a = $source.IndexOf($from); $b = $source.IndexOf($to, $a + 1)
    if ($a -lt 0 -or $b -lt 0) { throw "GTHealth.cs changed shape near '$from'" }
    $source.Substring($a, $b - $a)
}
$poison = Get-Between "        private bool lastHitKilled;" "        private void LateUpdate()"
$cooldown = Get-Between "        private float lastDamageTime" "        private float damageCooldown"
$window = [regex]::Match($source, 'private float damageCooldown = [^;]+;').Value
$damage = Get-Between "        internal void Damage(float amount, DamageType type, string damager, Action<bool> afterDamage)" "            if (HEVSuit.Instance.hevEquiped)"
# the bits that only make noise or need the game
foreach ($line in 'if \(NpcPossession\.Active[^\n]*\n\s*return;', 'Log\.Info[^\n]*', 'amount = Lua[^\n]*', 'VibrationManager[^\n]*',
    'EZBHaptic[^\n]*', 'AudioClip clip[^\n]*', 'if \(clip != null\)\s*soundPlayer[^\n]*', 'catch \(Exception ex\)[^\n]*', 'Lua\.GLua\.RunHook[^\n]*',
    'if \(type == DamageType\.Slash\)\s*\{[^}]*\}') {
    $with = if ($line -like 'if*NpcPoss*') { 'if (God) return;' } elseif ($line -like 'catch*') { 'catch { throw; }' } else { '' }
    $damage = [regex]::Replace($damage, $line, $with)
}
$damage = $damage.Replace('DeathMGR.KillPlayer();', 'if (ResetOnDeath) currentHealth = maxHealth;')
$damage = $damage -replace 'lastAttacker = damager;', ''
$body = @"
using System;
namespace GPhys.Types {
public class GTHealth : Unit {
public enum DamageType { Normal, Slash, Poison }
public static GTHealth Instance; public bool God, ResetOnDeath; public float currentHealth, currentShield, maxHealth = 100;
$cooldown $window
$poison
public void Tick() => CheckTimeBasedDamage();
$damage }
public void Damage(float amount, DamageType type, string damager) => Damage(amount, type, damager, null);
} }
"@
Set-Content "$work/GTHealthCut.cs" $body -Encoding utf8
Copy-Item "$PSScriptRoot/PoisonRegression.cs", "$repo/GPhys/PhysNetwork/PhysNetworking.Poison.cs" $work
Set-Content "$work/Poison.csproj" '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><RollForward>Major</RollForward><LangVersion>latest</LangVersion><NoWarn>CS0649;CS0414</NoWarn></PropertyGroup></Project>'
dotnet run --project "$work/Poison.csproj"
if ($LASTEXITCODE -ne 0) { throw "poison test failed, see $work" }
Remove-Item -LiteralPath $work -Recurse -Force
