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

namespace GPhys.Types
{
    internal sealed class NpcPossessionRig
    {
        internal readonly Transform View, Head;
        internal readonly Arm Left, Right;
        internal readonly Vector3? BodyView;
        internal readonly Vector3? PrefabEye;

        internal NpcPossessionRig(Transform root, Animator animator)
        {
            var bones = root.GetComponentsInChildren<Transform>(true);
            PrefabEye = NpcPossessionViews.Find(root.name);
            View = Find("possessionview") ??
                (root.name.IndexOf("gunship", StringComparison.OrdinalIgnoreCase) >= 0 ? Find("cam") : null);
            Head = Bone(HumanBodyBones.Head, "head", "head1", "bip01head", "valvebipedbip01head1", "mixamorighead");
            if (!Head && root.name.IndexOf("strider", StringComparison.OrdinalIgnoreCase) >= 0)
                Head = Find("headcannonparent", "headcannon");
            if (!View && !Head && !PrefabEye.HasValue)
            {
                var eye = Find("eye", "eyes", "eyepoint", "mouth", "headbone", "bip01headbone", "lookatnose");
                if (eye) BodyView = root.InverseTransformPoint(eye.position + root.forward * .04f);
                else if (TryGetBodyView(root, out var position)) BodyView = position;
            }
            if (!Bone(HumanBodyBones.LeftUpperLeg, "bip01lthigh", "bip01lleg", "valvebipedbip01lthigh", "leftupleg", "mixamorigleftupleg") ||
                !Bone(HumanBodyBones.RightUpperLeg, "bip01rthigh", "bip01rleg", "valvebipedbip01rthigh", "rightupleg", "mixamorigrightupleg")) return;

            Left = BindArm(true);
            Right = BindArm(false);

            Transform Find(params string[] names) => Array.Find(bones, bone =>
                Array.IndexOf(names, bone.name.ToLowerInvariant().Replace(" ", "").Replace("_", "")
                    .Replace(".", "").Replace(":", "").Replace("bip02", "bip01")) >= 0);

            Transform Bone(HumanBodyBones human, params string[] names) =>
                (animator && animator.isHuman ? animator.GetBoneTransform(human) : null) ?? Find(names);

            Arm BindArm(bool left)
            {
                string side = left ? "l" : "r";
                string full = left ? "left" : "right";
                var upper = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm,
                    "bip01" + side + "upperarm", "bip01" + side + "arm1", "valvebipedbip01" + side + "upperarm", full + "arm", "mixamorig" + full + "arm");
                var lower = Bone(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm,
                    "bip01" + side + "forearm", "bip01" + side + "arm2", "valvebipedbip01" + side + "forearm", full + "forearm", "mixamorig" + full + "forearm");
                var hand = Bone(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand,
                    "bip01" + side + "hand", "valvebipedbip01" + side + "hand", full + "hand", "mixamorig" + full + "hand");
                if (!upper || !lower || !lower.IsChildOf(upper) || (hand && !hand.IsChildOf(lower))) return null;
                if ((upper.position - lower.position).sqrMagnitude < .0001f) return null;
                if (hand && (lower.position - hand.position).sqrMagnitude < .0001f) return null;
                return new Arm(upper, lower, hand, root.rotation, left);
            }
        }

        private static bool TryGetBodyView(Transform root, out Vector3 position)
        {
            Renderer mainBody = null;
            int mostVertices = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled) continue;
                Mesh mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh :
                    renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                if (!mesh || mesh.vertexCount <= mostVertices) continue;
                mostVertices = mesh.vertexCount;
                mainBody = renderer;
            }
            position = default;
            if (!mainBody) return false;

            Bounds local = default;
            Bounds bounds = mainBody.localBounds;
            for (int corner = 0; corner < 8; corner++)
            {
                var point = new Vector3((corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                    (corner & 2) == 0 ? bounds.min.y : bounds.max.y, (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                var localPoint = root.InverseTransformPoint(mainBody.transform.TransformPoint(point));
                if (corner == 0) local = new Bounds(localPoint, Vector3.zero);
                else local.Encapsulate(localPoint);
            }
            position = new Vector3(local.center.x, local.center.y, local.max.z + .07f / Mathf.Max(.01f, Mathf.Abs(root.lossyScale.z)));
            return true;
        }

        internal sealed class Arm
        {
            private readonly Transform upper, lower, hand;
            private readonly Transform[] bones;
            private readonly Quaternion[] rest;
            private readonly Quaternion wristInShoulder;
            private readonly float side;
            private readonly Vector3 wristOffset;
            internal Vector3 Position => hand ? hand.position : lower.TransformPoint(wristOffset);
            internal float Reach => Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, Position);

            internal Arm(Transform upper, Transform lower, Transform hand, Quaternion rootRotation, bool left)
            {
                this.upper = upper;
                this.lower = lower;
                this.hand = hand;
                side = left ? -1f : 1f;
                bones = upper.GetComponentsInChildren<Transform>(true);
                rest = Array.ConvertAll(bones, bone => bone.localRotation);
                wristInShoulder = Quaternion.Inverse(rootRotation) * (hand ? hand.rotation : lower.rotation);
                if (!hand) wristOffset = lower.InverseTransformVector((lower.position - upper.position) * .95f);
            }

            internal Quaternion[] CapturePose() => new[] { upper.localRotation, lower.localRotation,
                hand ? hand.localRotation : Quaternion.identity };

            internal void ApplyPose(Quaternion[] pose)
            {
                if (pose == null || pose.Length != 3) return;
                upper.localRotation = pose[0];
                lower.localRotation = pose[1];
                if (hand) hand.localRotation = pose[2];
            }

            internal void Drive(Vector3 offset, Quaternion wrist, Vector3 eye, Quaternion facing)
            {
                // guns get swapped mid possession and take their bones with them.
                for (int i = 0; i < bones.Length; i++)
                    if (bones[i]) bones[i].localRotation = rest[i];
                var shoulder = upper.position;
                float first = Vector3.Distance(shoulder, lower.position);
                float second = Vector3.Distance(lower.position, Position);
                var delta = eye + facing * offset * ((first + second) / .65f) - shoulder;
                var direction = delta.sqrMagnitude > .000001f ? delta.normalized : facing * Vector3.forward;
                float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(first - second) + .001f, first + second - .001f);

                var bend = Vector3.ProjectOnPlane(facing * new Vector3(side * .65f, -1f, 0f), direction).normalized;
                if (bend == Vector3.zero) bend = Vector3.Cross(direction, facing * Vector3.forward).normalized;
                float along = (first * first - second * second + distance * distance) / (2f * distance);
                var elbow = shoulder + direction * along + bend * Mathf.Sqrt(Mathf.Max(0f, first * first - along * along));
                upper.rotation = Quaternion.FromToRotation(lower.position - shoulder, elbow - shoulder) * upper.rotation;
                lower.rotation = Quaternion.FromToRotation(Position - lower.position, shoulder + direction * distance - lower.position) * lower.rotation;
                if (hand) hand.rotation = facing * wrist * wristInShoulder;
            }
        }
    }
}

