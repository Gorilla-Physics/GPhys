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

namespace GPhys.Types.Blobulator
{
    public class GelEraser : MonoBehaviour
    {
        public float EraseRadius = 1.5f;
        public float EraseInterval = 0.1f;
        public Vector3 EraseOffset = new Vector3(0f, 0.3f, 0f);
        public bool RemotePlayback { get; set; }

        static readonly Collider[] s_Overlaps = new Collider[64];
        float m_NextErase;

        void Awake() => BlobulatorSystem.Erasers.Add(this);
        void OnDestroy() => BlobulatorSystem.Erasers.Remove(this);

        void Update()
        {
            if (RemotePlayback) return;
            if (Time.time < m_NextErase) return;
            m_NextErase = Time.time + EraseInterval;

            Vector3 origin = transform.TransformPoint(EraseOffset);
            int hits = Physics.OverlapSphereNonAlloc(origin, EraseRadius, s_Overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                Collider collider = s_Overlaps[i];
                if (collider == null || collider.transform.IsChildOf(transform)) continue;

                MeshFilter filter = PaintMapReceiver.FindMeshFilter(collider, false);
                if (filter == null || filter.GetComponent<PaintMapReceiver>() == null) continue;

                PaintMapSystem.Paint(collider, origin, EraseRadius, default, true);
            }
        }
    }
}
