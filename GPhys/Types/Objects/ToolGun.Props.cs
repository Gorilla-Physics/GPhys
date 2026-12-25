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

using GPhys.PhysNetwork;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public partial class ToolGun
    {
        private readonly RaycastHit[] toolHits = new RaycastHit[32];
        private Rigidbody firstProp;
        private Vector3 firstAnchor;

        private bool FindToolHit(out RaycastHit hit)
        {
            if (HEVSuit.IsDesktop && Camera.main) return DesktopMouse.UnderCrosshair(Camera.main.transform, maxDistance, out hit);
            var ray = new Ray(gunPoint.position, gunPoint.forward);
            hit = default;
            float distance = maxDistance;
            int count = Physics.RaycastNonAlloc(ray, toolHits, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; ++i)
            {
                var candidate = toolHits[i];
                if (candidate.distance >= distance || candidate.collider.transform.IsChildOf(transform)) continue;
                hit = candidate;
                distance = candidate.distance;
            }
            return hit.collider;
        }

        private static bool IsOwnedProp(Rigidbody body) => body && body.GetComponent<PhysicObject>() &&
            (!body.TryGetComponent<NetworkedObject>(out var owner) || owner.isMine);

        private void HandlePropTool(ToolGunMode mode, float trigger, bool desktopAction)
        {
            if (!gunPoint || !Plugin.Instance) return;
            bool found = FindToolHit(out var hit);
            if (lineRenderer)
            {
                lineRenderer.enabled = found;
                if (found)
                {
                    lineRenderer.SetPosition(0, gunPoint.position);
                    lineRenderer.SetPosition(1, hit.point);
                }
            }

            if (!IsOwnedProp(firstProp)) firstProp = null;
            if (objectTypeText) objectTypeText.text = firstProp ? "Choose a second prop" : "Choose a physics prop";
            if (!found || spawnCooldownActive || !(desktopAction || trigger > .65f)) return;
            var body = hit.rigidbody;
            if (!IsOwnedProp(body) || !Plugin.Instance.createdObjects.Contains(body.gameObject))
            {
                if (objectTypeText) objectTypeText.text = "Aim at a physics prop you own";
                return;
            }

            if (mode == ToolGunMode.BalloonTool)
            {
                if (!Plugin.Instance.SpawnBalloon(hit.point + Vector3.up * 2f, Quaternion.identity, body.transform)) return;
            }
            else if (mode == ToolGunMode.ThrusterTool)
            {
                var prefab = Plugin.Instance.LoadAsset<GameObject>("Thruster_P");
                if (!prefab) return;
                var nozzle = Instantiate(prefab, hit.point, Quaternion.LookRotation(hit.normal), body.transform);
                if (nozzle.transform.childCount > 0) nozzle.transform.GetChild(0).localRotation = Quaternion.identity;
                var thruster = nozzle.AddComponent<Thruster>();
                thruster.rootRigidbody = body;
                thruster.thrusterAudioSource = nozzle.GetComponent<AudioSource>();
                PhysNetworking.MarkLocalOnly(nozzle);
                Plugin.Instance.createdObjects.Add(nozzle);
            }
            else if (!firstProp)
            {
                firstProp = body;
                firstAnchor = body.transform.InverseTransformPoint(hit.point);
                return;
            }
            else
            {
                if (body == firstProp) return;
                bool rope = mode == ToolGunMode.RopeTool;
                PropJoint.Connect(firstProp, body, firstAnchor, hit.point, rope,
                    rope ? Plugin.Instance.LoadAsset<Material>("RopeMat") : null);
                firstProp = null;
            }
            PlaySpawnEffects();
        }
    }
}
