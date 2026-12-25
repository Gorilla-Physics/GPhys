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

using System.Collections.Generic;
using GorillaLocomotion;
using GorillaLocomotion.Swimming;
using GT_CustomMapSupportRuntime;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceSwimming : MonoBehaviour
    {
        private readonly List<GPhysWaterVolume> registered = new();
        private static SourceSwimming current;
        private SourceWaterPhysics waterPhysics;
        internal static SourceWaterPhysics Water => current ? current.waterPhysics : null;
        private Transform view;
        private Vector2 move;
        private bool jump, down;
        private float speed, lastInput;

        internal static bool DesktopInput(Transform camera, Vector2 input, bool rise, bool sink, float maxSpeed)
        {
            var player = GTPlayer.Instance;
            if (!current || !player || !player.bodyCollider || !camera ||
                current.waterPhysics.Level(player.bodyCollider.bounds, camera.position) < 2) return false;
            current.view = camera;
            current.move = input;
            current.jump = rise;
            current.down = sink;
            current.speed = maxSpeed;
            current.lastInput = Time.time;
            return true;
        }

        private void OnEnable()
        {
            if (waterPhysics?.HasWater == true) current = this;
        }

        private void OnDisable()
        {
            if (current == this) current = null;
            view = null;
        }

        private void FixedUpdate()
        {
            var player = GTPlayer.Instance;
            if (!view || !player || !player.bodyCollider || !player.playerRigidBody || !HEVSuit.IsDesktop ||
                Time.time - lastInput > .15f || waterPhysics.Level(player.bodyCollider.bounds, view.position) < 2) return;
            var body = player.playerRigidBody;
            if (body.isKinematic) return;
            // gtplayer already floats us when it knows we're wet. doing it twice turns you into a cork.
            if (body.useGravity && !player.InWater) body.AddForce(-Physics.gravity, ForceMode.Acceleration);
            body.linearVelocity = SourceWaterPhysics.WaterMove(body.linearVelocity, view.forward, view.right,
                move, jump, down, speed, Time.fixedDeltaTime);
        }

        internal void Register(SourceGeometry geometry)
        {
            waterPhysics = geometry.WaterPhysics;
            if (waterPhysics.HasWater) current = this;
            var parameters = GTPlayer.Instance?.waterParams;
            var volumes = Plugin.Instance?.allWaterVolumes;
            if (parameters == null || volumes == null) return;
            int layer = SwimLayer(GTPlayer.Instance.waterLayer);
            foreach (var (hull, _, _) in geometry.WaterHulls)
            {
                var obj = hull.gameObject;
                obj.SetActive(false);
                obj.layer = layer;
                var bounds = hull.sharedMesh.bounds;
                var surface = new GameObject("Water surface").transform;
                surface.SetParent(obj.transform, false);
                surface.localPosition = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                var water = obj.AddComponent<WaterVolume>();
                water.isStationary = !obj.GetComponentInParent<Rigidbody>();
                water.SetPropertiesFromPlaceholder(new WaterVolumeProperties { surfacePlane = surface, surfaceColliders = new List<MeshCollider>() },
                    new List<Collider> { hull }, parameters);
                var volume = obj.AddComponent<GPhysWaterVolume>();
                volume.water = water;
                volumes.Add(volume);
                registered.Add(volume);
                obj.SetActive(true);
                water.RefreshColliders();
            }
        }

        // your hands only paddle in things on gtplayer's water layer. the trigger layer gets your head and body wet but not your hands.
        private static int SwimLayer(LayerMask mask)
        {
            int water = LayerMask.NameToLayer("Water");
            if (mask.value == 0 || (mask.value & 1 << water) != 0) return water;
            for (int i = 0; i < 32; i++) if ((mask.value & 1 << i) != 0) return i;
            return water;
        }

        private void OnDestroy()
        {
            var volumes = Plugin.Instance?.allWaterVolumes;
            if (volumes != null)
                foreach (var volume in registered) volumes.Remove(volume);
        }
    }
}
