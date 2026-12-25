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

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private static void ApplyPropertyState(GameObject obj, string sender, string scene, string data)
        {
            if (!obj || !obj.TryGetComponent<NetworkedObject>(out var owner) || owner.isMine || owner.SceneKey != scene ||
                CurrentObjectOwner(obj, owner) != sender || FindRoomPlayer(sender) == null) return;
            try { GPhys.Types.PropertyState.Receive(obj, DecodeObservables(data)); }
            catch (Exception ex) { Log.Warn($"[NETW] Property state from {sender} failed: {ex.Message}"); }
        }

        internal static string OwnerName(GameObject obj) => obj && obj.GetComponentInParent<NetworkedObject>() is { } net ?
            FindRoomPlayer(CurrentObjectOwner(net.gameObject, net))?.NickName : null;
    }
}
