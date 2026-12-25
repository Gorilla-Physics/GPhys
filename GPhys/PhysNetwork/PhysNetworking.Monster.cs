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

using System.Collections.Concurrent;
using GPhys.Types.Monster;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private const string MonsterCommand = "gphysmonster";
        private static readonly ConcurrentQueue<string[]> monsterPackets = new();

        internal static void SendMonsterPacket(string action, string data)
        {
            if (!server || weaponRoom == null || string.IsNullOrEmpty(LocalNetworkId)) return;
            server.SendMessage(FormatWeaponPacket(MonsterCommand, weaponRoom, LocalNetworkId, action, data ?? ""));
        }

        private static bool ReceiveMonsterPacket(string[] packet)
        {
            if (packet[0] != MonsterCommand) return false;
            if (packet.Length == 5 && packet[1].Length <= 128 && packet[2].Length is > 0 and <= 128 &&
                packet[3] is "state" or "step" or "grab" or "drop" or "hit" && packet[4].Length <= 512 && monsterPackets.Count < 256)
                monsterPackets.Enqueue(packet);
            return true;
        }

        private static void UpdateMonsterNetworking()
        {
            for (int i = 0; i < 64 && monsterPackets.TryDequeue(out var packet); i++)
            {
                if (packet[1] != weaponRoom || packet[2] == LocalNetworkId || FindRoomPlayer(packet[2]) == null) continue;
                ChainsawMonster.Receive(packet[2], packet[3], packet[4]);
            }
            ChainsawMonster.Tick();
        }
    }
}
