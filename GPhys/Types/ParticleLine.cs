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

using System;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    [RequireComponent(typeof(ParticleSystem))]
    public class ParticleLine : MonoBehaviour
    {
        public List<Vector3> points = new List<Vector3>();
        public bool isShapeBased = false;
        public float spawnRate = 10f;
        public float particleLifetime = 1f;
        public bool forceUpdate = false;

        public ParticleSystem particleSystemRef;
        public ParticleSystem.ShapeModule shapeModule;
        public ParticleSystem.EmissionModule emissionModule;

        private Vector3[] lastPoints;
        private bool lastIsShape;
        private float lastSpawnRate;
        private float lastParticleLifetime;

        public void Reset()
        {
            particleSystemRef = GetComponent<ParticleSystem>();
            if (particleSystemRef == null) particleSystemRef = gameObject.AddComponent<ParticleSystem>();
            particleSystemRef.playOnAwake = false;
        }

        public void OnValidate()
        {
            if (particleSystemRef == null) particleSystemRef = GetComponent<ParticleSystem>();
        }

        public void Awake()
        {
            if (particleSystemRef == null) particleSystemRef = GetComponent<ParticleSystem>();
            shapeModule = particleSystemRef.shape;
            emissionModule = particleSystemRef.emission;
        }

        public void Start()
        {
            ApplySettings();
        }

        public void LateUpdate()
        {
            if (Changed() || forceUpdate)
            {
                ApplySettings();
                forceUpdate = false;
            }

            if (!isShapeBased)
            {
                EmitAtPoints();
            }
        }

        private bool Changed()
        {
            if (lastPoints == null || points.Count != lastPoints.Length || isShapeBased != lastIsShape
                || spawnRate != lastSpawnRate || particleLifetime != lastParticleLifetime)
            {
                return true;
            }
            for (int i = 0; i < points.Count; i++)
            {
                if (!points[i].Equals(lastPoints[i]))
                    return true;
            }
            return false;
        }

        private void ApplySettings()
        {
            if (particleSystemRef == null) particleSystemRef = GetComponent<ParticleSystem>();
            shapeModule = particleSystemRef.shape;
            emissionModule = particleSystemRef.emission;

            if (points.Count > 2 && points.Count <= 10)
                isShapeBased = true;    
            else if (points.Count <= 2)
                isShapeBased = false;

            if (isShapeBased)
            {
                ConfigureShapeModule();
                emissionModule.rateOverTime = spawnRate;
                emissionModule.enabled = true;
            }
            else
            {
                shapeModule.enabled = false;
                emissionModule.rateOverTime = 0f;      
                emissionModule.enabled = false;
            }

            lastPoints = points.ToArray();
            lastIsShape = isShapeBased;
            lastSpawnRate = spawnRate;
            lastParticleLifetime = particleLifetime;
        }

        private void ConfigureShapeModule()
        {
            shapeModule.enabled = true;
            shapeModule.shapeType = ParticleSystemShapeType.SingleSidedEdge;
            if (points.Count <= 1)
            {
                shapeModule.shapeType = ParticleSystemShapeType.Sphere;
                shapeModule.radius = 0.01f;
                return;
            }
            shapeModule.shapeType = ParticleSystemShapeType.SingleSidedEdge;
            shapeModule.position = points[0];
            shapeModule.rotation = Vector3.zero;
            shapeModule.scale = Vector3.one;
            shapeModule.radius = 0f;
        }

        private float emissionCounter = 0f;
        private void EmitAtPoints()
        {
            if (particleSystemRef == null) particleSystemRef = GetComponent<ParticleSystem>();
            emissionCounter += Time.deltaTime * spawnRate;
            int emitCount = Mathf.FloorToInt(emissionCounter);
            if (emitCount > 0)
            {
                emissionCounter -= emitCount;
                for (int i = 0; i < points.Count; i++)
                {
                    ParticleSystem.EmitParams emitParams = new ParticleSystem.EmitParams();
                    emitParams.position = points[i];
                    emitParams.startLifetime = particleLifetime;
                    emitParams.applyShapeToPosition = false;
                    for (int j = 0; j < emitCount; j++)
                        particleSystemRef.Emit(emitParams, 1);
                }
            }
        }

        public void SetEndpoints(Vector3 a, Vector3 b)
        {
            points.Clear();
            points.Add(a);
            points.Add(b);
            isShapeBased = false;
            ApplySettings();
        }

        public void SetPoints(params Vector3[] pts)
        {
            points.Clear();
            points.AddRange(pts);
            isShapeBased = points.Count > 2;
            ApplySettings();
        }
    }
}
