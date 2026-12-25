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

namespace GPhys.Types.PlayerAnims
{
    // where the over the shoulder camera goes. no game code in here, so the fixture looks through the same one.
    internal sealed class ThirdPersonView
    {
        private const float Side = .75f, Up = .38f, Radius = .14f, TooClose = .55f;
        private const float NearAim = 3f, FarAim = 80f;

        private static readonly RaycastHit[] hits = new RaycastHit[32];
        private float room = -1f, aim = 1f / FarAim;

        internal Pose Pose { get; private set; }
        // backed into a wall the camera would sit inside your skull, so you get your own eyes back.
        internal bool Fits { get; private set; }

        internal void Reset()
        {
            room = -1f;
            aim = 1f / FarAim;
        }

        internal void Update(Vector3 eye, Quaternion look, float distance, bool centred, float scale, LayerMask walls, LayerMask targets, Func<Transform, bool> ours, float dt)
        {
            Vector3 boom = look * new Vector3(centred ? 0f : Side, centred ? .5f : Up, -distance) * scale;
            float full = boom.magnitude;
            Vector3 way = boom / full;
            float free = Nearest(Physics.SphereCastNonAlloc(eye, Radius * scale, way, hits, full, walls, QueryTriggerInteraction.Ignore), ours, full);
            // walls shove it in right now, open air lets it drift back out.
            room = room < 0f || free < room ? free : Mathf.Lerp(room, free, 1f - Mathf.Exp(-6f * dt));
            Fits = room > TooClose * scale;

            // look at whatever the player is looking at, or everything lands left of the middle.
            Vector3 forward = look * Vector3.forward;
            float reach = Nearest(Physics.RaycastNonAlloc(eye, forward, hits, FarAim, targets, QueryTriggerInteraction.Ignore), ours, FarAim);
            aim = Mathf.Lerp(aim, 1f / Mathf.Clamp(reach, NearAim * scale, FarAim), 1f - Mathf.Exp(-12f * dt));
            Vector3 at = eye + way * room;
            Pose = new Pose(at, Quaternion.LookRotation(eye + forward / aim - at, look * Vector3.up));
        }

        private static float Nearest(int count, Func<Transform, bool> ours, float nearest)
        {
            for (int i = 0; i < count; i++)
                if (hits[i].distance < nearest && !ours(hits[i].transform)) nearest = hits[i].distance;
            return nearest;
        }
    }
}
