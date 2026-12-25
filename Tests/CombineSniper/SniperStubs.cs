// What CombineSniper.cs and SniperRound.cs touch that the shared GoldSrc fixture doesn't have.
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public static class HL2Props { public const float HU = .019f; }
    // the shared stub only knows the player's head. this is the real rule.
    internal static class SniperPlayer
    {
        internal static bool IsPlayer(GameObject obj)
        {
            var player = GorillaLocomotion.GTPlayer.Instance;
            return player && obj && (obj.transform.IsChildOf(player.transform) ||
                player.bodyCollider && obj == player.bodyCollider.gameObject || player.headCollider && obj == player.headCollider.gameObject);
        }
    }
    public class Crow : GNPC { }
    public class Pigeon : GNPC { }
    public class Seagull : GNPC { }
}

namespace GPhys.Types
{
    public static class GConsole
    {
        public sealed class ConVar
        {
            readonly string value;
            public ConVar(string name, string value, string help = "") => this.value = value;
            public float GetFloat() => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
