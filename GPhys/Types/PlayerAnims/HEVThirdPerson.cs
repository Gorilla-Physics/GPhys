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
using System.Collections.Generic;
using GorillaLocomotion;
using GPhys.Types.Monster;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace GPhys.Types.PlayerAnims
{
    // all that work on the animations and you couldn't even see them. press v.
    // the main camera is also the player's head, so it only steps outside while the frame is being drawn.
    [DefaultExecutionOrder(31000)]
    internal sealed class HEVThirdPerson : MonoBehaviour
    {
        internal static readonly GConsole.ConVar Enabled = new("gphys_thirdperson", "0", "Third person view in HEV movement. V toggles it");
        internal static readonly GConsole.ConVar Distance = new("gphys_thirdperson_distance", "1.9", "How far behind you the third person camera sits, in metres");

        private readonly ThirdPersonView view = new();
        private Func<Transform, bool> ours;
        private Camera main;
        private Vector3 headPosition;
        private Quaternion headRotation;
        private int headMask;
        private bool ready, moved;

        internal static bool Showing { get; private set; }
        // where the picture gets taken from, null while that's just your eyes.
        internal static Pose? Outside { get; private set; }

        private void Awake() => ours = Ours;

        private void OnEnable()
        {
            RenderPipelineManager.beginContextRendering += StepOut;
            RenderPipelineManager.endContextRendering += StepIn;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginContextRendering -= StepOut;
            RenderPipelineManager.endContextRendering -= StepIn;
            StepBack();
            ready = Showing = false;
            Outside = null;
        }

        private static bool Allowed
        {
            get
            {
                var suit = HEVSuit.Instance;
                return suit && suit.isPCOrConsoleMode && !XRSettings.isDeviceActive && !NpcPossession.Active && GTPlayer.Instance &&
                    GorillaTagger.Instance?.mainCamera && !ChainsawMonster.IsMonster(GorillaTagger.Instance.offlineVRRig);
            }
        }

        private void Update()
        {
            if (Allowed && !Plugin.Instance.menuEnabled && Keyboard.current?.vKey.wasPressedThisFrame == true)
                Enabled.SetInt(Enabled.GetBool() ? 0 : 1);
        }

        private void LateUpdate()
        {
            // the menu hangs in front of your face, and your own back would be in the way.
            bool wanted = Enabled.GetBool() && Allowed && !Plugin.Instance.menuEnabled;
            if (!wanted)
            {
                ready = Showing = false;
                Outside = null;
                view.Reset();
                return;
            }
            var player = GTPlayer.Instance;
            var head = GorillaTagger.Instance.mainCamera.transform;
            if (!main || main.transform != head) main = head.GetComponent<Camera>();
            if (!main) return;
            bool driving = GPhysGorTag.Vehicle;
            float distance = Mathf.Clamp(Distance.GetFloat(), 1f, 10f);
            view.Update(head.position, head.rotation, driving ? Mathf.Max(distance, 5f) : distance, driving, Mathf.Max(player.scale, .05f),
                player.locomotionEnabledLayers, LayerMask.GetMask("Gorilla Object", "Default", "NoMirror"), ours, Time.deltaTime);
            ready = Showing = view.Fits;
            Outside = ready ? view.Pose : null;
        }

        private static bool Ours(Transform hit) => hit.IsChildOf(GTPlayer.Instance.transform) || hit.IsChildOf(GorillaTagger.Instance.offlineVRRig.transform) ||
            GPhysGorTag.Vehicle && hit.IsChildOf(GPhysGorTag.Vehicle.transform);

        private void StepOut(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (moved || !ready || !main || !cameras.Contains(main)) return;
            main.transform.GetLocalPositionAndRotation(out headPosition, out headRotation);
            headMask = main.cullingMask;
            main.transform.SetPositionAndRotation(view.Pose.position, view.Pose.rotation);
            // your own face only exists in mirrors.
            main.cullingMask = headMask | 1 << LayerMask.NameToLayer("MirrorOnly");
            moved = true;
        }

        private void StepIn(ScriptableRenderContext context, List<Camera> cameras)
        {
            if (main && cameras.Contains(main)) StepBack();
        }

        private void StepBack()
        {
            if (!moved) return;
            moved = false;
            if (!main) return;
            main.transform.SetLocalPositionAndRotation(headPosition, headRotation);
            main.cullingMask = headMask;
        }
    }
}
