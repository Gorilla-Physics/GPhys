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
using GPhys.Types.Blobby;
using System;
using System.Collections.Generic;
using UnityEngine;
namespace GPhys.Types.Blobby
{
    /// <summary>
    /// A single gooey blob entity made of springy particles, low quality sphere collider clusters for physics, and an optional soft-skinned visual mesh
    /// </summary>
    public class Blob
    {
        public readonly Blobulator Manager;
        public readonly Transform Root;
        public readonly List<BlobParticle> Particles = new List<BlobParticle>();
        public readonly List<BlobSpring> Springs = new List<BlobSpring>();
        public readonly List<BlobColliderProxy> ColliderProxies = new List<BlobColliderProxy>();
        public MeshFilter VisualMeshFilter { get; private set; }
        public Vector3 ExternalForce;
        public float MaxSpeed = float.PositiveInfinity;

        public event Action<BlobColliderProxy, Collision> CollisionEntered;
        public event Action<BlobColliderProxy, Collision> CollisionExited;
        public event Action<BlobParticle, Collider> ParticleTriggered;
        public event Action<Blob> Disposed;

        readonly BlobDefinition _definition;
        readonly List<BlobParticle> _neighborBuffer = new List<BlobParticle>(32);
        readonly List<int>[] _skinIndices;
        readonly float[][] _skinWeights;
        readonly Vector3[] _skinOffsets;
        readonly Mesh _workingMesh;
        readonly Vector3[] _baseVertices;

        public Blob(Blobulator manager, Vector3 origin, BlobDefinition definition)
        {
            Manager = manager;
            _definition = definition;

            var rootObject = new GameObject("Blob");
            rootObject.transform.position = origin;
            Root = rootObject.transform;

            for (int i = 0; i < definition.ParticleLayout.Count; i++)
            {
                var worldPosition = origin + definition.ParticleLayout[i];
                Particles.Add(new BlobParticle(worldPosition, definition.ParticleRadius, definition.ParticleMass, i));
            }

            BuildStructuralSprings();

            if (definition.GenerateColliderClusters)
                BuildColliderClusters();

            if (definition.SkinMesh != null)
            {
                _baseVertices = definition.SkinMesh.vertices;
                _skinIndices = new List<int>[_baseVertices.Length];
                _skinWeights = new float[_baseVertices.Length][];
                _skinOffsets = new Vector3[_baseVertices.Length];
                BuildSkinBinding();

                _workingMesh = UnityEngine.Object.Instantiate(definition.SkinMesh);

                var visualObject = new GameObject("BlobVisual");
                visualObject.transform.SetParent(Root, false);
                VisualMeshFilter = visualObject.AddComponent<MeshFilter>();
                VisualMeshFilter.mesh = _workingMesh;
                visualObject.AddComponent<MeshRenderer>();
                visualObject.GetComponent<Renderer>().material = new Material(Shader.Find("GUI/Text Shader"));
            }
        }

        void BuildStructuralSprings()
        {
            for (int i = 0; i < Particles.Count; i++)
            {
                for (int j = i + 1; j < Particles.Count; j++)
                {
                    float distance = Vector3.Distance(Particles[i].Position, Particles[j].Position);
                    if (distance <= _definition.MaxStructuralLinkDistance)
                        Springs.Add(new BlobSpring(i, j, distance, _definition.StructuralStiffness, _definition.StructuralDamping));
                }
            }
        }

        void BuildColliderClusters()
        {
            var used = new bool[Particles.Count];
            for (int i = 0; i < Particles.Count; i++)
            {
                if (used[i]) continue;
                var members = new List<int> { i };
                used[i] = true;
                for (int j = i + 1; j < Particles.Count; j++)
                {
                    if (used[j]) continue;
                    if (Vector3.Distance(Particles[i].Position, Particles[j].Position) <= _definition.ColliderClusterRadius)
                    {
                        members.Add(j);
                        used[j] = true;
                    }
                }
                CreateProxy(members);
            }
        }

        void CreateProxy(List<int> members)
        {
            var centroid = Vector3.zero;
            for (int i = 0; i < members.Count; i++)
                centroid += Particles[members[i]].Position;
            centroid /= members.Count;

            var proxyObject = new GameObject("BlobColliderProxy");
            proxyObject.transform.SetParent(Root, false);
            proxyObject.transform.position = centroid;
            proxyObject.layer = Root.gameObject.layer;

            var body = proxyObject.AddComponent<Rigidbody>();
            body.mass = Mathf.Max(0.01f, members.Count * _definition.ParticleMass);
            body.drag = 1.5f;
            body.angularDrag = 3f;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.constraints = RigidbodyConstraints.FreezeRotation;

            var collider = proxyObject.AddComponent<SphereCollider>();
            collider.radius = _definition.ParticleRadius + _definition.ColliderClusterRadius * 0.5f;

            var proxy = proxyObject.AddComponent<BlobColliderProxy>();
            proxy.Owner = this;
            proxy.Body = body;
            proxy.Collider = collider;
            proxy.MemberParticleIndices = members;

            ColliderProxies.Add(proxy);
        }

        void BuildSkinBinding()
        {
            var withinCutoff = new List<int>(8);
            for (int v = 0; v < _baseVertices.Length; v++)
            {
                var worldVertex = Root.position + _baseVertices[v];
                withinCutoff.Clear();
                for (int p = 0; p < Particles.Count; p++)
                {
                    if (Vector3.Distance(worldVertex, Particles[p].Position) <= _definition.SkinCutoffRadius)
                        withinCutoff.Add(p);
                }

                if (withinCutoff.Count == 0)
                {
                    int nearest = 0;
                    float nearestDistance = float.MaxValue;
                    for (int p = 0; p < Particles.Count; p++)
                    {
                        float distance = Vector3.Distance(worldVertex, Particles[p].Position);
                        if (distance < nearestDistance)
                        {
                            nearestDistance = distance;
                            nearest = p;
                        }
                    }
                    withinCutoff.Add(nearest);
                }

                var weights = new float[withinCutoff.Count];
                float total = 0f;
                for (int i = 0; i < withinCutoff.Count; i++)
                {
                    float weight = BlobField.Sample(worldVertex, Particles[withinCutoff[i]].Position, _definition.SkinCutoffRadius) + 0.001f;
                    weights[i] = weight;
                    total += weight;
                }
                for (int i = 0; i < weights.Length; i++)
                    weights[i] /= total;

                var blendedParticlePosition = Vector3.zero;
                for (int i = 0; i < withinCutoff.Count; i++)
                    blendedParticlePosition += Particles[withinCutoff[i]].Position * weights[i];

                _skinIndices[v] = new List<int>(withinCutoff);
                _skinWeights[v] = weights;
                _skinOffsets[v] = worldVertex - blendedParticlePosition;
            }
        }

        public void StepPhysics(float dt, BlobSpatialGrid grid)
        {
            var gravity = new Vector3(0f, Manager.Gravity, 0f);

            for (int i = 0; i < Springs.Count; i++)
            {
                var spring = Springs[i];
                var a = Particles[spring.ParticleA];
                var b = Particles[spring.ParticleB];
                var delta = b.Position - a.Position;
                float distance = delta.magnitude;
                if (distance <= Mathf.Epsilon) continue;

                var direction = delta / distance;
                float stretch = distance - spring.RestLength;
                var relativeVelocity = b.Velocity - a.Velocity;
                float dampingForce = Vector3.Dot(relativeVelocity, direction) * spring.Damping;
                var force = direction * (stretch * spring.Stiffness + dampingForce);

                if (!a.Pinned) a.Velocity += force * a.InverseMass * dt;
                if (!b.Pinned) b.Velocity -= force * b.InverseMass * dt;
            }

            for (int i = 0; i < Particles.Count; i++)
            {
                var particle = Particles[i];
                if (particle.Pinned) continue;

                particle.Velocity += gravity * dt;
                particle.Velocity += ExternalForce * particle.InverseMass * dt;
                particle.Velocity *= Manager.Damping;
                if (particle.Velocity.sqrMagnitude > MaxSpeed * MaxSpeed)
                    particle.Velocity = particle.Velocity.normalized * MaxSpeed;

                _neighborBuffer.Clear();
                grid.QueryRadius(particle.Position, particle.Radius * 2f, _neighborBuffer);
                for (int n = 0; n < _neighborBuffer.Count; n++)
                {
                    var other = _neighborBuffer[n];
                    if (other == particle) continue;

                    var offset = particle.Position - other.Position;
                    float distance = offset.magnitude;
                    float minDistance = particle.Radius + other.Radius;
                    if (distance > 0f && distance < minDistance)
                    {
                        var push = offset.normalized * ((minDistance - distance) * 0.5f);
                        particle.Velocity += push / dt * particle.InverseMass * 0.1f;
                    }
                }

                particle.Position += particle.Velocity * dt;
            }

            for (int i = 0; i < ColliderProxies.Count; i++)
            {
                var proxy = ColliderProxies[i];
                var centroid = CentroidOf(proxy.MemberParticleIndices);
                var toTarget = centroid - proxy.Body.position;
                proxy.Body.velocity = toTarget / dt;
            }
        }

        public void LateStep()
        {
            for (int i = 0; i < ColliderProxies.Count; i++)
            {
                var proxy = ColliderProxies[i];
                var correction = proxy.Body.position - CentroidOf(proxy.MemberParticleIndices);
                for (int m = 0; m < proxy.MemberParticleIndices.Count; m++)
                {
                    var particle = Particles[proxy.MemberParticleIndices[m]];
                    if (particle.Pinned) continue;
                    particle.Position += correction * 0.5f;
                }
            }

            if (VisualMeshFilter != null)
                UpdateSkin();
        }

        Vector3 CentroidOf(List<int> members)
        {
            var sum = Vector3.zero;
            for (int i = 0; i < members.Count; i++)
                sum += Particles[members[i]].Position;
            return sum / members.Count;
        }

        void UpdateSkin()
        {
            var vertices = new Vector3[_baseVertices.Length];
            for (int v = 0; v < vertices.Length; v++)
            {
                var indices = _skinIndices[v];
                var weights = _skinWeights[v];
                var blendedParticlePosition = Vector3.zero;
                for (int i = 0; i < indices.Count; i++)
                    blendedParticlePosition += Particles[indices[i]].Position * weights[i];

                var worldVertex = blendedParticlePosition + _skinOffsets[v];
                vertices[v] = Root.InverseTransformPoint(worldVertex);
            }

            _workingMesh.vertices = vertices;
            _workingMesh.RecalculateNormals();
            _workingMesh.RecalculateBounds();
        }

        internal void NotifyCollisionEnter(BlobColliderProxy proxy, Collision collision)
        {
            CollisionEntered?.Invoke(proxy, collision);
            Manager.RaiseCollisionEnter(this, proxy, collision);
        }

        internal void NotifyCollisionExit(BlobColliderProxy proxy, Collision collision)
        {
            CollisionExited?.Invoke(proxy, collision);
            Manager.RaiseCollisionExit(this, proxy, collision);
        }

        internal void NotifyTrigger(BlobColliderProxy proxy, Collider other)
        {
            for (int i = 0; i < proxy.MemberParticleIndices.Count; i++)
            {
                var particle = Particles[proxy.MemberParticleIndices[i]];
                ParticleTriggered?.Invoke(particle, other);
                Manager.RaiseParticleTrigger(this, particle, other);
            }
        }

        public void Dispose()
        {
            Disposed?.Invoke(this);
            if (Root != null)
                UnityEngine.Object.Destroy(Root.gameObject);
        }
    }
}