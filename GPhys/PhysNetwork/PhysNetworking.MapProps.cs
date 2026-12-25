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
using GPhys.Types.GameModes;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private const string MapPropCommand = "mapprops";
        private static readonly ConcurrentQueue<string[]> mapPropPackets = new();

        internal static string LocalNetworkId => NetworkSystem.Instance?.LocalPlayer?.UserId;
        internal static bool MapPropTransportReady => server && weaponRoom != null && !string.IsNullOrEmpty(LocalNetworkId);

        internal static void SendMapProps(string map, string payload, bool snapshot)
        {
            if (!MapPropTransportReady || string.IsNullOrEmpty(payload)) return;
            string packet = FormatWeaponPacket(MapPropCommand, weaponRoom, LocalNetworkId, map, payload);
            if (snapshot) server.TrySendSnapshot(packet);
            else server.SendMessage(packet);
        }

        private static bool ReceiveMapPropPacket(string[] packet)
        {
            if (packet[0] != MapPropCommand) return false;
            if (packet.Length == 5 && packet[1].Length <= 128 && packet[2].Length is > 0 and <= 128 &&
                packet[3].Length is > 0 and <= 64 && packet[4].Length <= 16000 && mapPropPackets.Count < 128)
                mapPropPackets.Enqueue(packet);
            return true;
        }

        private static void UpdateMapPropNetworking()
        {
            for (int i = 0; i < 32 && mapPropPackets.TryDequeue(out var packet); i++)
            {
                if (packet[1] != weaponRoom || packet[2] == LocalNetworkId || FindRoomPlayer(packet[2]) == null) continue;
                MonsterMapPropSync.Receive(packet[2], packet[3], packet[4]);
            }
        }
    }
}
