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

using System.Collections;
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private const int CameraPlayerPosition = 1, CameraPlayerTarget = 2, CameraInfiniteWait = 8, CameraSnapTo = 16, CameraInterrupt = 64;

        private readonly SourceCameraRig cameraRider = new();
        private Actor viewControl;
        private Coroutine viewRoutine;
        internal bool ViewControlActive => viewControl != null;
        internal Pose ViewControlPose => viewControl != null && viewControl.Object ? new Pose(viewControl.Object.transform.position, viewControl.Object.transform.rotation) : default;

        private bool ViewControlInput(Actor actor, string input, string parameter, GameObject activator)
        {
            if (actor.Entity.Kind is not ("point_viewcontrol" or "point_viewcontrol_multiplayer" or "point_viewcontrol_survivor")) return false;
            switch (input)
            {
                case "enable": EnableViewControl(actor, activator); return true;
                case "disable": DisableViewControl(actor); return true;
                case "startmovement": case "teleporttoview": return true;
            }
            return false;
        }

        private void EnableViewControl(Actor camera, GameObject activator)
        {
            if (viewControl == camera) return;
            if (viewControl != null) DisableViewControl(viewControl);
            var keys = camera.Entity.Keys;
            var eye = Camera.main;
            if (camera.Entity.HasFlag(CameraPlayerPosition) && eye)
                camera.Object.transform.SetPositionAndRotation(eye.transform.position, eye.transform.rotation);
            viewControl = camera;
            if (eye) SourcePlayerView.Parked = eye.transform.position;
            SourcePlayerView.Camera = camera.Object.transform;
            camera.Enabled = true;
            if (!cameraRider.Mount(CameraSeat(camera)))
                Log.Chatty($"[Source] point_viewcontrol '{keys.Get("targetname")}' couldn't grab the player.");
            viewRoutine = StartCoroutine(RunViewControl(camera));
        }

        private static Pose CameraSeat(Actor camera)
        {
            var t = camera.Object.transform;
            return new Pose(t.position, Quaternion.Euler(0f, t.eulerAngles.y, 0f));
        }

        private IEnumerator RunViewControl(Actor camera)
        {
            var keys = camera.Entity.Keys;
            var t = camera.Object.transform;
            float wait = keys.Number("wait", 10f);
            float returnTime = Time.time + wait;
            float acceleration = keys.Number("acceleration", 500f) * SourceBsp.Units;
            float deceleration = keys.Number("deceleration", 500f) * SourceBsp.Units;
            float speed = keys.Number("speed") * SourceBsp.Units, targetSpeed = speed;
            Vector3 velocity = Vector3.zero;
            var path = Find(keys.Get("moveto"));
            Vector3 moveDir = Vector3.zero;
            float moveDistance = 0f, stopTime = Time.time;
            if (path != null)
            {
                float pathSpeed = path.Entity.Keys.Number("speed") * SourceBsp.Units;
                if (pathSpeed != 0) targetSpeed = pathSpeed;
                moveDir = path.Object.transform.position - t.position;
                moveDistance = moveDir.magnitude;
                moveDir = moveDistance > 0 ? moveDir / moveDistance : Vector3.zero;
            }
            bool anyInput = InterruptPressed(), snap = camera.Entity.HasFlag(CameraSnapTo);
            while (viewControl == camera && !camera.Removed)
            {
                float dt = Time.deltaTime;
                if (wait != -1 && Time.time > returnTime && !camera.Entity.HasFlag(CameraInfiniteWait))
                {
                    DisableViewControl(camera);
                    yield break;
                }
                Transform look = camera.Entity.HasFlag(CameraPlayerTarget) ? GNPC.GlobalGorillaTransform :
                    Find(keys.Get("target")) is { } target ? target.Npc ? target.Npc.transform : target.Object.transform : null;
                if (look)
                {
                    Vector3 lookAt = look.position;
                    string attachment = keys.Get("targetattachment");
                    if (!camera.Entity.HasFlag(CameraPlayerTarget) && AttachmentPoint(Find(keys.Get("target")), attachment, out var point)) lookAt = point;
                    else if (look.GetComponentInParent<GNPC>() is { } npc) lookAt = npc.EyePosition();
                    var goal = Quaternion.LookRotation(lookAt - t.position, Vector3.up);
                    // it only snaps on the first look, then it drifts after them.
                    t.rotation = snap ? goal : Quaternion.Slerp(t.rotation, goal, 1f - Mathf.Exp(-.6f * dt));
                    snap = false;
                }
                if (camera.Entity.HasFlag(CameraInterrupt))
                {
                    bool pressed = InterruptPressed();
                    if (pressed && !anyInput) { DisableViewControl(camera); yield break; }
                    anyInput = pressed;
                }
                if (path != null)
                {
                    moveDistance -= speed * dt;
                    if (moveDistance <= 0)
                    {
                        Input(path, "InPass", "", camera.Object);
                        var next = Find(path.Entity.Keys.Get("target"));
                        path = next;
                        if (path == null) velocity = Vector3.zero;
                        else
                        {
                            float pathSpeed = path.Entity.Keys.Number("speed") * SourceBsp.Units;
                            if (pathSpeed != 0) targetSpeed = pathSpeed;
                            moveDir = path.Object.transform.position - t.position;
                            moveDistance = moveDir.magnitude;
                            moveDir = moveDistance > 0 ? moveDir / moveDistance : Vector3.zero;
                            stopTime = Time.time + path.Entity.Keys.Number("wait");
                        }
                    }
                    if (path != null)
                    {
                        speed = stopTime > Time.time ? Mathf.MoveTowards(speed, 0f, deceleration * dt) : Mathf.MoveTowards(speed, targetSpeed, acceleration * dt);
                        float fraction = Mathf.Clamp01(2f * dt);
                        velocity = moveDir * speed * fraction + velocity * (1f - fraction);
                    }
                }
                t.position += velocity * dt;
                if (cameraRider.Active) cameraRider.Follow(CameraSeat(camera));
                yield return null;
            }
        }

        private static bool InterruptPressed() => SourceGameHooks.InterruptPressed();

        private static Transform FindChildRecursive(Transform root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child.name.Equals(name, System.StringComparison.OrdinalIgnoreCase)) return child;
            return null;
        }

        private void DisableViewControl(Actor camera)
        {
            if (viewControl != camera) return;
            viewControl = null;
            SourcePlayerView.Camera = null;
            camera.Enabled = false;
            if (viewRoutine != null) { StopCoroutine(viewRoutine); viewRoutine = null; }
            cameraRider.Dismount();
            Fire(camera, "OnEndFollow", camera.Object);
        }
    }
}
