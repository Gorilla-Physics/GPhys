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

using GPhys.Types.Studio;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types.Maps.Source
{
    internal static class SourceGroundRoute
    {
        internal static System.Func<GPhys.Abstracts.GNPC, Vector3, Vector3, bool> SegmentAllowed;

        internal static bool Allows(GPhys.Abstracts.GNPC npc, Vector3 from, NavMeshPath path)
        {
            if (SegmentAllowed == null) return true;
            foreach (var corner in path.corners)
            {
                if (!Allows(npc, from, corner)) return false;
                from = corner;
            }
            return true;
        }

        internal static bool Allows(GPhys.Abstracts.GNPC npc, Vector3 from, Vector3 to) =>
            SegmentAllowed?.Invoke(npc, from, to) != false;
    }

    // what the current source map wants npcs to know before they open their mouths.
    internal static class SourceMapSpeech
    {
        internal static string Map;
        internal static System.Collections.Generic.IReadOnlyDictionary<string, int> Globals;
    }

    internal static class SourcePlayerView
    {
        internal static Transform Camera;

        internal static Vector3 Parked;

        // npcs don't know about cutscene cameras. they stare at wherever gordon was standing when it stole his eyes.
        internal static Vector3 Eye(Transform player) => Camera ? Parked : player.position;

        // what you can actually see from though, that's the camera.
        internal static Vector3 Lens(Transform player) =>
            Camera && (Camera.position - player.position).sqrMagnitude > .6f * .6f ? Camera.position : player.position;
    }

    internal static class SourceDarknessSight
    {
        internal static System.Func<GPhys.Abstracts.GNPC, Transform, bool> Visible;
    }

    internal interface ISourceScriptBody
    {
        StudioAnimator ScriptAnimator { get; }
        NavMeshAgent ScriptAgent { get; }
        bool ScriptEnRoute { get; }
        bool ScriptMoveTo(Vector3 target, bool run, float tolerance = .3f);
        void ScriptStopMoving();
        void ScriptFace(Vector3 point);
        void ScriptSetYaw(float yaw);
        void ScriptRelease();
        int ScriptState { get; }
        Transform ScriptEnemy { get; }
        StudioActor ScriptActor => null;
        bool ScriptMoving => ScriptEnRoute;
        void ScriptAim(Vector3 direction) { }
        void ScriptIdealYaw(float yaw) => ScriptSetYaw(yaw);
        void ScriptPlaying(bool clip) { }
        bool ScriptHeld => false;
        bool ScriptHold(Vector3? mark) => false;
        bool ScriptWatch(Transform target, float seconds) => false;
    }
}
