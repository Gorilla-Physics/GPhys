// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

using System.Globalization;
using GPhys.Types;
using GPhys.Types.GameModes;
using GPhys.Types.Networking;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private const string PoisonCommand = "poisonplayer";

        // goes out right behind the hit that did it. only the victim knows their own health, so they get the floor and do the sums.
        // its own command so older builds still take the hit and just ignore this.
        // bite is for hits that mustn't kill either (the black headcrab), it travels in here so the victim can cap it.
        internal static bool PoisonPlayer(VRRig target, float floor, string attacker, float bite = 0f)
        {
            if (BeTheMonster.Active || !target || target.isLocal || target.Creator == null) return false;
            string victim = target.Creator.UserId;
            if (GhostPlayers.TryPoisonLocal(victim, floor, attacker)) return true;
            if (string.IsNullOrEmpty(LocalNetworkId)) return false;
            SendNetwEvent(PoisonCommand, victim, floor.ToString(CultureInfo.InvariantCulture), SafeDamageSource(attacker), LocalNetworkId,
                bite.ToString(CultureInfo.InvariantCulture));
            return true;
        }

        private static void ApplyPoison(string[] args)
        {
            if (args.Length != 6 || args[1] != LocalNetworkId || !GTHealth.Instance || BeTheMonster.Active ||
                !TryParseNetworkFloat(args[2], out float floor) || floor < 1f ||
                !TryParseNetworkFloat(args[5], out float bite) || bite < 0f) return;
            string sender = args[4];
            if (sender.Length is < 1 or > 128 || sender == LocalNetworkId || FindRoomPlayer(sender) == null ||
                !SpendCommandBudget(sender, PoisonCommand, 6f, 3f)) return;
            string attacker = SafeDamageSource(args[3]);
            float spare = GTHealth.Instance.currentHealth - floor;
            if (bite > 0f && spare > 0f)
                GTHealth.Instance.Damage(bite < spare ? bite : spare, GTHealth.DamageType.Slash, attacker);
            GTHealth.Instance.PoisonDown(floor, attacker);
        }
    }
}
