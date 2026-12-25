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
    internal static class StarvedHoundeyeRagdoll
    {
        private struct Part
        {
            public string Bone, To, Parent;
            public float Radius, Mass, Twist, Swing;
            public bool Sphere;
            public Part(string bone, string to, string parent, float radius, float mass, float twist, float swing, bool sphere = false)
            {
                Bone = bone; To = to; Parent = parent; Radius = radius; Mass = mass; Twist = twist; Swing = swing; Sphere = sphere;
            }
        }

        private static readonly Part[] Parts =
        {
            new Part("HoundEye.Body",      "HoundEye.Spine1",   null,                 .15f, 3f,   0f,  0f),
            new Part("HoundEye.Spine1",    "HoundEye.Neck",     "HoundEye.Body",      .19f, 3f,  15f, 25f),
            new Part("HoundEye.Head",      "HoundEye.Eyelid",   "HoundEye.Spine1",    .19f, 2f,  20f, 30f, sphere: true),
            new Part("HoundEye.UpperArmL", "HoundEye.ForeArmL", "HoundEye.Spine1",    .05f, .5f, 25f, 55f),
            new Part("HoundEye.ForeArmL",  "HoundEye.PawL",     "HoundEye.UpperArmL", .04f, .4f, 10f, 60f),
            new Part("HoundEye.UpperArmR", "HoundEye.ForeArmR", "HoundEye.Spine1",    .05f, .5f, 25f, 55f),
            new Part("HoundEye.ForeArmR",  "HoundEye.PawR",     "HoundEye.UpperArmR", .04f, .4f, 10f, 60f),
            new Part("HoundEye.Thigh",     "HoundEye.Calf",     "HoundEye.Body",      .06f, .6f, 25f, 55f),
            new Part("HoundEye.Calf",      "HoundEye.Toe",      "HoundEye.Thigh",     .045f, .4f, 10f, 60f),
        };
        internal static bool HasSkeleton(Transform root) => Find(root, "HoundEye.Body") != null;

        internal static void Build(GameObject corpse, Transform live, Vector3 velocity)
        {
            if (!corpse) return;
            if (live) CopyPose(live, corpse.transform);

            foreach (var c in corpse.GetComponents<Collider>()) Object.DestroyImmediate(c);
            foreach (var r in corpse.GetComponents<Rigidbody>()) Object.DestroyImmediate(r);
            foreach (var a in corpse.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            foreach (var p in corpse.GetComponentsInChildren<ParticleSystem>(true)) p.gameObject.SetActive(false);
            foreach (var s in corpse.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.updateWhenOffscreen = true;

            var bodies = new Dictionary<string, Rigidbody>();
            var colliders = new List<Collider>();
            foreach (var part in Parts)
            {
                Transform bone = Find(corpse.transform, part.Bone), to = Find(corpse.transform, part.To);
                if (!bone || !to) continue;

                var rb = bone.gameObject.AddComponent<Rigidbody>();
                rb.mass = part.Mass;
                rb.linearDamping = .05f;
                rb.angularDamping = .3f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                rb.linearVelocity = velocity;
                bodies[part.Bone] = rb;

                Vector3 a = bone.position, b = to.position, seg = b - a;
                float len = Mathf.Max(seg.magnitude, .001f);
                var holder = new GameObject("RagdollCollider").transform;
                holder.SetParent(bone, false);
                holder.SetPositionAndRotation(part.Sphere ? b : (a + b) * .5f, Quaternion.LookRotation(seg / len, bone.up));
                holder.localScale = Vector3.one;
                float unit = Mathf.Max(holder.lossyScale.x, 1e-5f);
                Collider col;
                if (part.Sphere)
                {
                    var sphere = holder.gameObject.AddComponent<SphereCollider>();
                    sphere.radius = part.Radius / unit;
                    col = sphere;
                }
                else
                {
                    var cap = holder.gameObject.AddComponent<CapsuleCollider>();
                    cap.direction = 2;
                    cap.radius = part.Radius / unit;
                    cap.height = (len + part.Radius * 2f) / unit;
                    col = cap;
                }
                col.includeLayers = ~0;
                colliders.Add(col);

                if (part.Parent == null || !bodies.TryGetValue(part.Parent, out var parent)) continue;
                var joint = bone.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = parent;
                joint.axis = bone.InverseTransformDirection(seg / len);
                joint.swingAxis = bone.InverseTransformDirection(Vector3.Cross(seg / len, bone.up).normalized);
                joint.lowTwistLimit = new SoftJointLimit { limit = -part.Twist };
                joint.highTwistLimit = new SoftJointLimit { limit = part.Twist };
                joint.swing1Limit = new SoftJointLimit { limit = part.Swing };
                joint.swing2Limit = new SoftJointLimit { limit = part.Swing };
                joint.enableProjection = true;
                joint.projectionDistance = .02f;
                joint.enablePreprocessing = false;
            }

            for (int i = 0; i < colliders.Count; i++)
                for (int j = i + 1; j < colliders.Count; j++)
                    Physics.IgnoreCollision(colliders[i], colliders[j]);
        }

        private static void CopyPose(Transform from, Transform to)
        {
            var map = new Dictionary<string, Transform>();
            foreach (var t in from.GetComponentsInChildren<Transform>(true))
                if (!map.ContainsKey(t.name)) map[t.name] = t;
            foreach (var t in to.GetComponentsInChildren<Transform>(true))
            {
                if (t == to || !map.TryGetValue(t.name, out var src)) continue;
                t.localPosition = src.localPosition;
                t.localRotation = src.localRotation;
            }
        }

        private static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var hit = Find(root.GetChild(i), name);
                if (hit) return hit;
            }
            return null;
        }
    }
}
