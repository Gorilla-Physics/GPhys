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

using UnityEngine;

namespace GPhys.Types.Objects
{
    internal sealed class PropJoint : MonoBehaviour
    {
        private Joint joint;
        private GameObject visual;

        internal static void Connect(Rigidbody first, Rigidbody second, Vector3 anchor, Vector3 point, bool rope, Material material)
        {
            var start = first.transform.TransformPoint(anchor);
            var end = rope ? point : start;
            if (second.isKinematic && !first.isKinematic)
            {
                (first, second) = (second, first);
                (start, end) = (end, start);
            }
            Joint joint;
            float length = Vector3.Distance(start, end);
            if (rope)
            {
                var spring = second.gameObject.AddComponent<SpringJoint>();
                spring.spring = 180f;
                spring.damper = 18f;
                spring.maxDistance = Mathf.Max(.15f, length) * 1.08f;
                joint = spring;
            }
            else joint = second.gameObject.AddComponent<FixedJoint>();
            joint.connectedBody = first;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = second.transform.InverseTransformPoint(end);
            joint.connectedAnchor = first.transform.InverseTransformPoint(start);
            var link = second.gameObject.AddComponent<PropJoint>();
            link.joint = joint;
            if (!rope) return;
            var visual = new GameObject("Rope");
            visual.SetActive(false);
            visual.transform.SetParent(second.transform, false);
            var cable = visual.AddComponent<Rope>();
            cable.StartPoint = first.transform;
            cable.EndPoint = second.transform;
            cable.StartLocalOffset = joint.connectedAnchor;
            cable.EndLocalOffset = joint.anchor;
            cable.Slack = ((SpringJoint)joint).maxDistance - length;
            cable.RopeMaterial = material;
            link.visual = visual;
            visual.SetActive(true);
        }

        private void FixedUpdate()
        {
            if (joint && joint.connectedBody) return;
            if (joint) Destroy(joint);
            if (visual) Destroy(visual);
            Destroy(this);
        }
    }
}
