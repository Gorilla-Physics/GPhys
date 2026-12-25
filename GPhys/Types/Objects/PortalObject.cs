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
using UnityEngine;

namespace GPhys.Types.Objects
{
    [RequireComponent(typeof(Rigidbody))]
    public class PortalObject : MonoBehaviour
    {
        public static List<PortalObject> allPortalObjects = new List<PortalObject>();

        public Portal inPortal;
        public Portal outPortal;
        public float lastPortalSide;
        public bool insidePortal;
        public bool isWarping;

        private Rigidbody body;
        private Collider[] colliders;
        protected new Collider collider;
        private GameObject cloneObject;
        private Collider ignoredWall;
        private List<Collider> ignored;
        private float warpUntil;
        private float clearance;

        internal Rigidbody Body => body;
        internal float Clearance => clearance;

        protected virtual void Awake()
        {
            ignored = new List<Collider>();
            body = GetComponent<Rigidbody>();
            collider = GetComponent<Collider>();
            colliders = GetComponentsInChildren<Collider>(true);
            clearance = .05f;
            foreach (var shape in colliders)
                if (!shape.isTrigger && shape.attachedRigidbody == body)
                    clearance = Mathf.Max(clearance, shape.bounds.extents.magnitude);
        }

        private void OnEnable() => allPortalObjects.Add(this);

        private void OnDisable()
        {
            allPortalObjects.Remove(this);
            ExitPortal();
        }

        public virtual void OnDestroy()
        {
            if (cloneObject) Destroy(cloneObject);
        }

        private void LateUpdate()
        {
            if (isWarping && Time.time >= warpUntil) isWarping = false;
            if (insidePortal && (!inPortal || !outPortal || !inPortal.isActiveAndEnabled || !outPortal.isActiveAndEnabled))
                ExitPortal();
            if (!insidePortal || !inPortal || !outPortal || !cloneObject || isWarping) return;
            var source = inPortal.Pose;
            var destination = outPortal.Pose;
            cloneObject.transform.SetPositionAndRotation(source.PointTo(destination, transform.position),
                source.RotationTo(destination) * transform.rotation);
        }

        public void SetIsInPortal(Portal entrance, Portal exit)
        {
            if (!entrance || !exit || insidePortal || !body) return;
            inPortal = entrance;
            outPortal = exit;
            insidePortal = true;
            Portal.portalObjects.Add(this);
            lastPortalSide = entrance.Pose.Side(body.worldCenterOfMass);
            IgnoreWall(entrance.Wall);
            if (!cloneObject) CreateVisual();
            if (cloneObject) cloneObject.SetActive(!isWarping);
        }

        private void CreateVisual()
        {
            cloneObject = new GameObject(gameObject.name + " portal preview") { hideFlags = HideFlags.DontSave };
            cloneObject.SetActive(false);
            cloneObject.transform.localScale = transform.lossyScale;
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                var visual = new GameObject(renderer.name) { layer = renderer.gameObject.layer };
                visual.transform.SetParent(cloneObject.transform, false);
                visual.transform.SetLocalPositionAndRotation(transform.InverseTransformPoint(renderer.transform.position),
                    Quaternion.Inverse(transform.rotation) * renderer.transform.rotation);
                var scale = renderer.transform.lossyScale;
                var rootScale = transform.lossyScale;
                visual.transform.localScale = new Vector3(scale.x / rootScale.x, scale.y / rootScale.y, scale.z / rootScale.z);
                visual.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var copy = visual.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void IgnoreWall(Collider wall)
        {
            if (!wall) return;
            ignoredWall = wall;
            foreach (var shape in colliders)
            {
                if (!shape || shape.isTrigger || shape.attachedRigidbody != body || shape == wall ||
                    Physics.GetIgnoreCollision(shape, wall)) continue;
                Physics.IgnoreCollision(shape, wall, true);
                ignored.Add(shape);
            }
        }

        public void ExitPortal()
        {
            if (ignoredWall && ignored != null)
                foreach (var shape in ignored)
                    if (shape) Physics.IgnoreCollision(shape, ignoredWall, false);
            ignored?.Clear();
            ignoredWall = null;
            insidePortal = false;
            lastPortalSide = 0f;
            inPortal = null;
            outPortal = null;
            Portal.portalObjects.Remove(this);
            if (cloneObject) cloneObject.SetActive(false);
        }

        public void Warp()
        {
            if (!insidePortal || !inPortal || !outPortal || !body || isWarping) return;
            var entrance = inPortal;
            var exit = outPortal;
            var source = entrance.Pose;
            var destination = exit.Pose;
            Quaternion rotate = source.RotationTo(destination);
            Vector3 position = source.PointTo(destination, body.position);
            float depth = destination.Side(source.PointTo(destination, body.worldCenterOfMass));
            position += destination.Normal * Mathf.Max(0f, .045f - depth);

            Vector3 velocity = rotate * body.linearVelocity;
            Vector3 spin = rotate * body.angularVelocity;
            ExitPortal();
            isWarping = true;
            warpUntil = Time.time + .08f;
            SetIsInPortal(exit, entrance);
            body.position = position;
            body.rotation = rotate * body.rotation;
            body.linearVelocity = velocity;
            body.angularVelocity = spin;
            body.WakeUp();
        }

        public class PortalObjectWarpedFlag : MonoBehaviour { }
    }
}
