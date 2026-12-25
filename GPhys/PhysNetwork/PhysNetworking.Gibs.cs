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
using GPhys.Types.Gore;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private const string GibCommand = "gphysgib";
        private static readonly ConcurrentQueue<string[]> gibPackets = new();

        internal static bool GibTransportReady => server && weaponRoom != null && !string.IsNullOrEmpty(LocalNetworkId);

        internal static void SendGibPacket(string target, string action, string data, bool snapshot)
        {
            if (!GibTransportReady) return;
            string packet = FormatWeaponPacket(GibCommand, weaponRoom, LocalNetworkId, target, action, data);
            if (snapshot) server.TrySendSnapshot(packet);
            else server.SendMessage(packet);
        }

        private static bool ReceiveGibPacket(string[] packet)
        {
            if (packet[0] != GibCommand) return false;
            if (packet.Length == 6 && packet[1].Length <= 128 && packet[2].Length is > 0 and <= 128 &&
                packet[3].Length is > 0 and <= 128 &&
                packet[4] is "on" or "off" or "cut" or "scatter" or "slice" or "knock" or "down" or "pose" or "up" or "die" or "state" or
                    "chop" or "pslice" or "gone" &&
                packet[5].Length <= 4000 && gibPackets.Count < 256)
                gibPackets.Enqueue(packet);
            return true;
        }

        private static void UpdateGibNetworking()
        {
            for (int i = 0; i < 48 && gibPackets.TryDequeue(out var packet); i++)
            {
                if (packet[1] != weaponRoom || packet[2] == LocalNetworkId || FindRoomPlayer(packet[2]) == null) continue;
                GorillaGibber.Receive(packet[2], packet[3], packet[4], packet[5]);
            }
        }

        internal static VRRig FindGibRig(string userId) => FindRemoteRig(FindRoomPlayer(userId));
    }
}
