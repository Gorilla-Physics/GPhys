// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
using GPhys;
using GPhys.Types;
using GPhys.Types.Blobby;
using GPhys.Types.Objects;
using System;
using System.Collections.Generic;
using UnityEngine;
namespace GPhys.Types.Blobby
{
    /// <summary>
    /// the BLOBULATOR!!!! Manages all the blob related mechanics and stuff
    /// Inspired by (and reused tech from): 
    /// https://valvearchive.com/Publications/Natural%20Interaction%20with%20a%20Virtual%20World/p35-rosenberg.pdf
    /// </summary>
    public class Blobulator : Singleton<Blobulator>
    {
        public float Gravity = -9.81f;
        public float Damping = 0.985f;
        public float SpringStiffness = 180f;
        public float SpringDamping = 4f;
        public float DefaultParticleRadius = 0.15f;
        public float CutoffRadius = 0.45f;
        public float FieldThreshold = 0.2f;
        public float ClusterRadius = 0.35f;
        public float GridCellSize = 0.5f;
        public int Substeps = 4;
        public LayerMask CollisionMask = ~0;

        public event Action<Blob> BlobRegistered;
        public event Action<Blob> BlobUnregistered;
        public event Action<Blob, BlobColliderProxy, Collision> BlobCollisionEntered;
        public event Action<Blob, BlobColliderProxy, Collision> BlobCollisionExited;
        public event Action<Blob, BlobParticle, Collider> BlobParticleTriggered;

        readonly List<Blob> _blobs = new List<Blob>();
        BlobSpatialGrid _grid;

        public IReadOnlyList<Blob> Blobs => _blobs;
        public BlobSpatialGrid Grid => _grid;

        protected virtual void Awake()
        {
            _grid = new BlobSpatialGrid(GridCellSize);
        }

        public Blob CreateBlob(Vector3 origin, BlobDefinition definition)
        {
            var blob = new Blob(this, origin, definition);
            RegisterBlob(blob);
            return blob;
        }

        public void RegisterBlob(Blob blob)
        {
            if (blob == null || _blobs.Contains(blob)) return;
            _blobs.Add(blob);
            BlobRegistered?.Invoke(blob);
        }

        public void UnregisterBlob(Blob blob)
        {
            if (blob == null || !_blobs.Remove(blob)) return;
            blob.Dispose();
            BlobUnregistered?.Invoke(blob);
        }

        void FixedUpdate()
        {
            if (_grid == null)
                _grid = new BlobSpatialGrid(GridCellSize);

            float step = Time.fixedDeltaTime / Mathf.Max(1, Substeps);
            for (int s = 0; s < Substeps; s++)
            {
                _grid.Clear();
                for (int i = 0; i < _blobs.Count; i++)
                    _grid.Insert(_blobs[i]);

                for (int i = 0; i < _blobs.Count; i++)
                    _blobs[i].StepPhysics(step, _grid);
            }

            for (int i = 0; i < _blobs.Count; i++)
                _blobs[i].LateStep();
        }

        internal void RaiseCollisionEnter(Blob blob, BlobColliderProxy proxy, Collision collision) => BlobCollisionEntered?.Invoke(blob, proxy, collision);
        internal void RaiseCollisionExit(Blob blob, BlobColliderProxy proxy, Collision collision) => BlobCollisionExited?.Invoke(blob, proxy, collision);
        internal void RaiseParticleTrigger(Blob blob, BlobParticle particle, Collider other) => BlobParticleTriggered?.Invoke(blob, particle, other);

        protected virtual void OnDestroy()
        {
            for (int i = _blobs.Count - 1; i >= 0; i--)
                UnregisterBlob(_blobs[i]);
        }
    }
}