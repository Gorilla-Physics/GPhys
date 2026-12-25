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

namespace GPhys.Types.Maps.GoldSrc
{
    internal static class PickupVisual
    {
        internal static void Attach(GameObject pickup, GameObject reference, bool suit)
        {
            if (!reference) return;
            var root = new GameObject("Pickup model").transform;
            root.SetParent(pickup.transform, false);
            Bounds bounds = default;
            bool visible = false;
            foreach (var filter in reference.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                var visual = new GameObject("Pickup mesh");
                visual.transform.SetParent(root, false);
                visual.transform.localPosition = reference.transform.InverseTransformPoint(filter.transform.position);
                visual.transform.localRotation = Quaternion.Inverse(reference.transform.rotation) * filter.transform.rotation;
                var scale = reference.transform.lossyScale;
                visual.transform.localScale = new Vector3(filter.transform.lossyScale.x / scale.x,
                    filter.transform.lossyScale.y / scale.y, filter.transform.lossyScale.z / scale.z);
                visual.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var mesh = visual.AddComponent<MeshRenderer>();
                mesh.sharedMaterials = renderer.sharedMaterials;
                if (visible) bounds.Encapsulate(mesh.bounds);
                else bounds = mesh.bounds;
                visible = true;
            }
            if (suit && visible && bounds.size.y > .01f)
            {
                float scale = 1.15f / bounds.size.y;
                root.localScale = Vector3.one * scale;
                root.position += (pickup.transform.position - bounds.center) * scale;
            }
        }
    }
}
