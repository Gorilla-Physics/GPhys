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
using UnityEngine;

namespace GPhys.Types.Networking
{
    internal readonly struct PlayerGrabMessage
    {
        internal const string Capability = "playergrabcap";
        internal const string Command = "playergrab";
        internal readonly string Sender, Target, Token, Action;
        internal readonly Vector3 Vector;

        private PlayerGrabMessage(string sender, string target, string token, string action, Vector3 vector)
        {
            (Sender, Target, Token, Action, Vector) = (sender, target, token, action, vector);
        }

        internal static bool TryRead(string[] fields, string room, string localUser, out PlayerGrabMessage message)
        {
            message = default;
            if (fields.Length < 3 || string.IsNullOrEmpty(room) || string.IsNullOrEmpty(localUser) ||
                fields[1] != room || fields[2].Length is 0 or > 128 || fields[2] == localUser) return false;
            if (fields.Length == 3 && fields[0] == Capability)
            {
                message = new(fields[2], null, null, Capability, default);
                return true;
            }
            if (fields.Length != 7 || fields[0] != Command || fields[3] != localUser ||
                fields[4].Length != 32 || !Guid.TryParseExact(fields[4], "N", out _) ||
                fields[5] is not ("grab" or "hold" or "ack" or "release" or "throw") ||
                !WeaponNetworkMessage.TryReadVector(fields[6], out var vector) ||
                Mathf.Abs(vector.x) > 100000f || Mathf.Abs(vector.y) > 100000f || Mathf.Abs(vector.z) > 100000f) return false;
            if (fields[5] == "throw" && vector.sqrMagnitude is not (> .98f and < 1.02f)) return false;
            message = new(fields[2], fields[3], fields[4], fields[5], vector);
            return true;
        }
    }
}
