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

using System;
using System.Collections.Concurrent;
using GPhys.Types.GameModes;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private const string ModeCommand = "gphysmode";
        private static readonly ConcurrentQueue<string[]> modePackets = new();

        internal static bool GameModeTransportReady => server && weaponRoom != null;

        internal static void SendGameModePacket(string room, string sender, string mode, string session,
            string action, string data)
        {
            if (weaponRoom == room && server)
                SendWeaponPacket(ModeCommand, room, sender, mode, session, action, data);
        }

        private static bool ReceiveGameModePacket(string[] packet)
        {
            if (packet[0] != ModeCommand) return false;
            if (packet.Length == 7 && packet[1].Length <= 128 && packet[2].Length is > 0 and <= 128 &&
                packet[3].Length is > 0 and <= 48 && Guid.TryParseExact(packet[4], "N", out _) &&
                packet[5] is "state" or "end" or "ready" or "leave" or "event" &&
                packet[6].Length <= 18000 && modePackets.Count < 128)
                modePackets.Enqueue(packet);
            return true;
        }

        private static void UpdateGameModeNetworking()
        {
            for (int i = 0; i < 24 && modePackets.TryDequeue(out var packet); i++)
            {
                if (packet[1] != weaponRoom || FindRoomPlayer(packet[2]) == null) continue;
                GameModeManager.Instance?.Receive(packet);
            }
        }
    }
}
