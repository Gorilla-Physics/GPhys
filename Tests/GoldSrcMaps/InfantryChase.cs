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
using System.Threading.Tasks;
using GPhys.Types;
using GPhys.Types.Objects;
using GorillaLocomotion;
using UnityEngine;

internal static class InfantryChase
{
    public static async Task<string> Record(GActor npc, Transform player, string label,
        Func<GameObject, GameObject> track, Func<Vector3, Vector3, string, Action, string, Task> shot, Action<string> setText)
    {
        GameObject Marker(PrimitiveType shape, Vector3 scale, Color color)
        {
            var obj = track(GameObject.CreatePrimitive(shape));
            obj.GetComponent<Collider>().enabled = false;
            obj.transform.localScale = scale;
            obj.GetComponent<Renderer>().material.color = color;
            return obj;
        }

        var target = Marker(PrimitiveType.Capsule, new Vector3(.85f, 1f, .85f), new Color(1,.18f,.04f));
        target.transform.SetParent(player, false);
        target.transform.localPosition = Vector3.up;
        for (int z = -4; z <= 38; z++)
        {
            var stripe = Marker(PrimitiveType.Cube, new Vector3(20, .003f, .034f),
                z % 5 == 0 ? new Color(1,.68f,.12f) : Color.white);
            stripe.transform.position = Vector3.forward * z;
        }
        var trace = Marker(PrimitiveType.Cube, Vector3.one, Color.yellow);
        var bullets = ShootLibrary.Instance.Shots;
        var anim = npc.Body.Animator;
        Vector3 previous = npc.transform.position;
        float distance = 0, lastCycle = anim.Cycle, speed = 0;
        int moving = 0, frozen = 0, streak = 0, longest = 0, fired = 0, flash = -1;
        for (int frame = 0; frame < 240; frame++)
        {
            float t = frame / 20f;
            Vector3 goal = new Vector3(4 * Mathf.Sin(t * .94f), 0, 35 + Mathf.Min(t, 4) - 3 * Mathf.Max(0, t - 4));
            GTPlayer.Instance.RigidbodyVelocity = (goal - player.position) * 20;
            player.position = goal;
            Vector3 pos = npc.transform.position;
            Vector3 forward = Vector3.ProjectOnPlane(goal - pos, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 camera = pos - forward * 1.85f + right * 1.65f + Vector3.up * 1.22f;
            Vector3 look = pos + forward * 1.55f + Vector3.up * .91f;
            await shot(camera, look, null, () =>
            {
                Vector3 current = npc.transform.position;
                float step = Vector3.ProjectOnPlane(current - previous, Vector3.up).magnitude;
                previous = current;
                distance += step;
                speed = step * 20;
                bool running = speed > .5f;
                if (running) moving++;
                if (running && (anim.GroundSpeed() <= .05f || Mathf.Abs(anim.Cycle - lastCycle) < .0001f))
                {
                    Debug.Log($"STRIDE {label} {frame} {t:F2}s {step:F3}m {npc.Activity} {anim.Sequence} cycle={anim.Cycle:F3} ground={anim.GroundSpeed():F2}");
                    frozen++;
                    longest = Mathf.Max(longest, ++streak);
                }
                else streak = 0;
                lastCycle = anim.Cycle;
                if (bullets.Count > fired)
                {
                    fired = bullets.Count;
                    var bullet = bullets[fired - 1];
                    Vector3 dir = (bullet.end - bullet.start).normalized;
                    float length = Vector3.Distance(bullet.start, goal);
                    trace.transform.SetPositionAndRotation(bullet.start + dir * length * .5f, Quaternion.LookRotation(dir));
                    trace.transform.localScale = new Vector3(.018f, .018f, length);
                    flash = frame + 1;
                }
                trace.SetActive(frame <= flash);
                string flag = streak > 0 ? "   |   NO STRIDE" : "";
                setText($"{label}   |   {t:F2}s   |   {speed:F2} m/s   |   {fired} shots\n{npc.Activity}   |   cycle {anim.Cycle:F2}{flag}");
            }, frame == 55 || frame == 205 ? "chase-" + frame : null);
        }
        string report = $"chase: {distance:F2} m, {fired} shots, {frozen}/{moving} moving frames without stride, longest {longest}";
        if (distance < 2 || fired == 0 || longest > 1) throw new InvalidOperationException(report);
        return report;
    }
}
