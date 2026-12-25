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
using System.Globalization;
using UnityEngine;

namespace GPhys.Types.Networking
{
    internal readonly struct WeaponNetworkMessage
    {
        internal const string Selection = "selectweapon";
        internal const string Action = "holdableaction";
        internal const string Shot = "shootprojectile";
        internal const string Request = "requestweaponstate";
        internal const int Holstered = -1;

        internal readonly string Command, Sender, ActionName, ActionPayload;
        internal readonly int Slot;
        internal readonly Vector3 Origin, Direction;
        internal readonly BulletType Bullet;
        internal readonly float DamageMultiplier;

        private WeaponNetworkMessage(string command, string sender, int slot = Holstered, string action = null,
            Vector3 origin = default, Vector3 direction = default,
            BulletType bullet = default, float damageMultiplier = 1f, string actionPayload = null)
        {
            (Command, Sender, Slot, ActionName, ActionPayload) = (command, sender, slot, action, actionPayload);
            (Origin, Direction, Bullet, DamageMultiplier) = (origin, direction, bullet, damageMultiplier);
        }

        internal static bool IsWeaponCommand(string command) => command is Selection or Action or Shot or Request;

        internal static bool TryRead(string[] fields, string localUser, int slots, out WeaponNetworkMessage message)
        {
            message = default;
            if (fields == null || fields.Length == 0) return false;
            switch (fields[0])
            {
                case Selection when fields.Length == 3 && IsRemote(fields[1], localUser) &&
                    int.TryParse(fields[2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int selection):
                    message = new(Selection, fields[1], selection >= 0 && selection < slots ? selection : Holstered);
                    return true;
                case Action when (fields.Length == 4 || fields.Length == 5) && IsRemote(fields[3], localUser) &&
                    TryReadSlot(fields[1], 0, slots, out int weapon):
                    if (fields[2].Length > 64 || fields.Length == 5 && fields[4].Length > 512) return false;
                    message = new(Action, fields[3], weapon, fields[2], actionPayload: fields.Length == 5 ? fields[4] : null);
                    return true;
                case Shot when fields.Length == 6 && IsRemote(fields[5], localUser) &&
                    TryReadVector(fields[1], out var origin) && TryReadVector(fields[2], out var direction) &&
                    direction.sqrMagnitude is > .98f and < 1.02f &&
                    Enum.TryParse(fields[3], out BulletType bullet) && Enum.IsDefined(typeof(BulletType), bullet) &&
                    TryReadFloat(fields[4], out float multiplier) && multiplier >= 0f:
                    message = new(Shot, fields[5], origin: origin, direction: direction.normalized,
                        bullet: bullet, damageMultiplier: multiplier);
                    return true;
                case Request when fields.Length == 2 && IsRemote(fields[1], localUser):
                    message = new(Request, fields[1]);
                    return true;
                default:
                    return false;
            }
        }

        internal static string FormatSlot(int slot) => slot.ToString(CultureInfo.InvariantCulture);
        internal static string FormatFloat(float value) => value.ToString("R", CultureInfo.InvariantCulture);
        internal static string FormatVector(Vector3 value) =>
            string.Join(";", FormatFloat(value.x), FormatFloat(value.y), FormatFloat(value.z));

        internal static bool TryReadFloat(string value, out float result) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result) && float.IsFinite(result);

        private static bool IsRemote(string sender, string localUser) =>
            !string.IsNullOrEmpty(sender) && !string.Equals(sender, localUser, StringComparison.Ordinal);

        private static bool TryReadSlot(string value, int min, int slots, out int slot) =>
            int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out slot) && slot >= min && slot < slots;

        internal static bool TryReadVector(string value, out Vector3 result)
        {
            result = default;
            var parts = value.Split(';');
            if (parts.Length != 3 || !TryReadFloat(parts[0], out float x) ||
                !TryReadFloat(parts[1], out float y) || !TryReadFloat(parts[2], out float z)) return false;
            result = new Vector3(x, y, z);
            return true;
        }
    }
}
