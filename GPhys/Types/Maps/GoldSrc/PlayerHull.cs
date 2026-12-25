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

using GorillaLocomotion;
using UnityEngine;

namespace GPhys.Types.Maps.GoldSrc
{
    internal static class PlayerHull
    {
        internal const float Radius = 16f * GoldSrcBsp.UnitsToMetres;
        internal const float StandingHeight = 72f * GoldSrcBsp.UnitsToMetres;
        internal static float Height(bool crouched) => crouched ? 36f * GoldSrcBsp.UnitsToMetres : StandingHeight;
        internal static float Eye(bool crouched) => (crouched ? 30f : 64f) * GoldSrcBsp.UnitsToMetres;
        internal static Vector3 Feet(Vector3 origin) => origin - Vector3.up * (StandingHeight * .5f);

        private static readonly Collider[] OverlapHits = new Collider[24];
        private static CapsuleCollider trackedHull;
        private static Transform trackedHead;
        private static Vector3 previousScale, previousCenter, previousHeadPosition;
        private static float previousRadius, previousHeight;
        internal static bool DesktopCrouched { get; private set; }

        internal static void Apply(CapsuleCollider hull, Transform head, Vector3 origin, bool crouched)
        {
            Vector3 feet = Feet(origin);
            float height = Height(crouched);
            var eye = head.position;
            eye.y = feet.y + Eye(crouched);
            head.position = eye;
            hull.transform.localScale = Vector3.one;
            var scale = hull.transform.lossyScale;
            hull.radius = Radius / Mathf.Max(.01f, Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)));
            hull.height = height / Mathf.Max(.01f, Mathf.Abs(scale.y));
            hull.center = Vector3.zero;
            hull.transform.position = new Vector3(eye.x, feet.y + height * .5f, eye.z);
        }

        internal static bool TrySetDesktop(GTPlayer player, bool requested, out bool crouched)
        {
            crouched = requested;
            if (!player || !player.transform) return false;
            if (player.bodyCollider is not CapsuleCollider hull || !player.headCollider) return false;
            if (!requested && DesktopCrouched && trackedHull == hull)
            {
                Vector3 feet = Feet(player.transform.position);
                float radius = Radius - .02f;
                int count = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (Height(true) - radius),
                    feet + Vector3.up * (StandingHeight - radius), radius, OverlapHits,
                    player.locomotionEnabledLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                    if (!IsPlayerCollider(OverlapHits[i], player)) { crouched = true; break; }
            }
            SetDesktop(player, hull, player.headCollider.transform, crouched);
            return true;
        }

        internal static void SetDesktop(GTPlayer player, CapsuleCollider hull, Transform head, bool crouched)
        {
            if (trackedHull != hull)
            {
                RestoreDesktop();
                trackedHull = hull;
                trackedHead = head;
                previousScale = hull.transform.localScale;
                previousRadius = hull.radius;
                previousHeight = hull.height;
                previousCenter = hull.center;
                previousHeadPosition = head.localPosition;
            }
            DesktopCrouched = crouched;
            Apply(hull, head, player.transform.position, crouched);
        }

        internal static void ReapplyDesktop(GTPlayer player)
        {
            if (!player || !trackedHull || !trackedHead || !player.headCollider ||
                trackedHull != player.bodyCollider as CapsuleCollider ||
                player.headCollider.transform != trackedHead) return;
            Apply(trackedHull, trackedHead, player.transform.position, DesktopCrouched);
        }

        internal static void RestoreDesktop()
        {
            if (trackedHull)
            {
                trackedHull.transform.localScale = previousScale;
                trackedHull.radius = previousRadius;
                trackedHull.height = previousHeight;
                trackedHull.center = previousCenter;
            }
            if (trackedHead) trackedHead.localPosition = previousHeadPosition;
            trackedHull = null;
            trackedHead = null;
            DesktopCrouched = false;
        }

        private static bool IsPlayerCollider(Collider collider, GTPlayer player) =>
            collider && (collider == player.bodyCollider || collider == player.headCollider ||
                collider.transform.IsChildOf(player.transform));
    }
}
