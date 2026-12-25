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
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types.Blobulator
{
    [DisallowMultipleComponent]
    public class PaintBlobRenderer : MonoBehaviour
    {
        public struct Particle
        {
            public Vector3 Position;
            public float RadiusScale;

            public Particle(Vector3 position, float radiusScale)
            {
                Position = position;
                RadiusScale = radiusScale;
            }
        }

        public PaintPowerType PaintType = PaintPowerType.Bounce;
        
        public Material MaterialOverride;
        
        public bool UseBlobulator = true;
        
        public bool CullOutOfViewParticles = true;
        
        public float DrawDistanceFromEye = BlobRender.paintblob_draw_distance_from_eye;
        
        public float IsosurfaceBoxWidth = BlobRender.paintblob_isosurface_box_width;
        
        public bool AllowTwoPasses = true;
        
        public Camera ViewCamera;
        
        public bool UseScreenCapture = true;
        
        [Range(0.25f, 1.0f)]
        public float ScreenCaptureResolutionScale = 1.0f;
        [Tooltip("Layer of the generated surface. 4 keeps it out of the refraction captures; inner surfaces that should " +
                 "show through a blob (the Ep3 blob brain) go on a captured layer instead.")]
        public int SurfaceLayer = 4;

        readonly List<Particle> m_Particles = new List<Particle>();
        readonly List<BlobPortalMatrix> m_Portals = new List<BlobPortalMatrix>();

        BlobRenderContext m_Context;
        ImpParticle[] m_ImpParticles = new ImpParticle[64];
        BlobPortalMatrix[] m_PortalArray = new BlobPortalMatrix[BlobulatorDefines.MAX_NUMBER_OF_EXCLUSION_MATRICES];
        readonly Plane[] m_Planes = new Plane[6];
        readonly Plane[] m_PlanesRight = new Plane[6];

        GameObject m_Surface;
        Mesh m_Mesh;
        MeshRenderer m_MeshRenderer;
        VisualDisplacement m_Displacement;
        Material m_OwnedMaterial;
        PaintPowerType m_MaterialType;

        Task m_Job;
        int m_nLastBuildParticleCount;

        public int ParticleCount => m_Particles.Count;
        public int LastBuildParticleCount => m_nLastBuildParticleCount;
        public Mesh SurfaceMesh => m_Mesh;
        public GameObject SurfaceObject => m_Surface;
        public Material SurfaceMaterial => m_MeshRenderer != null ? m_MeshRenderer.sharedMaterial : null;
        public BlobRenderContext Context => m_Context;
        public bool IsBuilding => m_Job != null && !m_Job.IsCompleted;

        public void ClearParticles() => m_Particles.Clear();

        public bool SplatAt(Collider surface, Vector3 point, Vector3 normal, float radiusMeters)
        {
            if (!PaintDecals || surface == null || PaintType == PaintPowerType.Erase) return false;
            Color32 tint = PaintBlobMaterial.GetPaintColor(PaintType);
            float diameter = Mathf.Max(radiusMeters, PaintSplatRadius) * 2.0f;
            if (DecalSystem.ProjectPaint(surface, point, normal, diameter, tint, PaintDecalLifetime))
            {
                m_PaintedCells[PaintCell(surface, point)] = Time.time;
                return true;
            }
            Log.Warn($"gel landed on {surface.name} but no decal was projected.");
            return false;
        }

        public void AddParticle(Vector3 positionMeters, float radiusScale) => m_Particles.Add(new Particle(positionMeters, radiusScale));

        public void SetParticles(IReadOnlyList<Particle> particles)
        {
            m_Particles.Clear();
            for (int i = 0; i < particles.Count; ++i) m_Particles.Add(particles[i]);
        }

        public void CopyParticles(List<Particle> destination)
        {
            destination.Clear();
            destination.AddRange(m_Particles);
        }

        public void ClearPortals() => m_Portals.Clear();

        public void CopyPortals(List<BlobPortalMatrix> destination)
        {
            destination.Clear();
            destination.AddRange(m_Portals);
        }

        public void SetPortals(IReadOnlyList<BlobPortalMatrix> portals)
        {
            if (portals == null) throw new ArgumentNullException(nameof(portals));
            if (portals.Count > BlobulatorDefines.MAX_NUMBER_OF_EXCLUSION_MATRICES)
                throw new ArgumentOutOfRangeException(nameof(portals));
            m_Portals.Clear();
            for (int i = 0; i < portals.Count; i++) m_Portals.Add(portals[i]);
        }

        public void AddPortal(Vector3 positionMeters, Quaternion rotation)
        {
            if (m_Portals.Count < BlobulatorDefines.MAX_NUMBER_OF_EXCLUSION_MATRICES)
            {
                m_Portals.Add(BlobPortalMatrix.FromPortalTransform(positionMeters, rotation));
            }
        }

        public void AddPortal(Transform portal) => AddPortal(portal.position, portal.rotation);

        void Awake()
        {
            EnsureInitialized();
        }

        void EnsureInitialized()
        {
            if (m_Context != null)
            {
                return;
            }
            m_Context = new BlobRenderContext();
            m_Context.Output.OutputScale = SourceUnits.MetersPerUnit;

            m_Mesh = new Mesh { name = "PaintBlobSurface", indexFormat = IndexFormat.UInt32 };
            m_Mesh.MarkDynamic();

            m_Surface = new GameObject(name + " (Paint Blob Surface)");
            m_Surface.hideFlags = HideFlags.DontSave;
            m_Surface.layer = SurfaceLayer;
            m_Surface.AddComponent<MeshFilter>().sharedMesh = m_Mesh;
            m_MeshRenderer = m_Surface.AddComponent<MeshRenderer>();
            m_MeshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            m_MeshRenderer.receiveShadows = true;
            m_MeshRenderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            m_MeshRenderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            m_Surface.SetActive(isActiveAndEnabled);
            ApplyMaterial();
            BlobulatorSystem.Register(this);
        }

        void OnEnable()
        {
            if (m_Surface != null) m_Surface.SetActive(true);
        }

        void OnDisable()
        {
            if (m_Surface != null) m_Surface.SetActive(false);
        }

        void OnDestroy()
        {
            BlobulatorSystem.Unregister(this);
            WaitForJob();
            if (m_Surface != null) Destroy(m_Surface);
            if (m_Mesh != null) Destroy(m_Mesh);
            if (m_OwnedMaterial != null) Destroy(m_OwnedMaterial);
        }

        void ApplyMaterial()
        {
            if (m_Surface.layer != SurfaceLayer) m_Surface.layer = SurfaceLayer;
            Material material = MaterialOverride;
            if (material == null)
            {
                if (m_OwnedMaterial == null || m_MaterialType != PaintType)
                {
                    if (m_OwnedMaterial != null) Destroy(m_OwnedMaterial);
                    m_OwnedMaterial = PaintBlobMaterial.Create(PaintType);
                    m_MaterialType = PaintType;
                }
                material = m_OwnedMaterial;
            }
            if (m_MeshRenderer.sharedMaterial != material)
            {
                m_MeshRenderer.sharedMaterial = material;
            }
        }

        void UpdateDisplacement(bool hasSurface)
        {
            bool wanted = UseScreenCapture && hasSurface && PaintBlobMaterial.IsPaintBlobShader(m_MeshRenderer.sharedMaterial.shader) &&
                          m_MeshRenderer.sharedMaterial.IsKeywordEnabled("_INTERIOR_LAYER");
            if (wanted && m_Displacement == null)
            {
                m_Displacement = m_Surface.AddComponent<VisualDisplacement>();
            }
            if (m_Displacement != null)
            {
                m_Displacement.m_MatchCameraResolution = true;
                m_Displacement.m_ResolutionScale = ScreenCaptureResolutionScale;
                if (m_Displacement.enabled != wanted)
                {
                    m_Displacement.enabled = wanted;
                }
            }
        }

        public void WaitForJob()
        {
            if (m_Job != null)
            {
                try { m_Job.Wait(); }
                catch (Exception e) { Log.Exception(e); }
            }
        }

        void LateUpdate()
        {
            ApplyMaterial();
            if (PaintDecals) SplatDecals();
            if (SinkIntoSurfaces) SinkParticles();

            if (m_Job != null)
            {
                if (!m_Job.IsCompleted)
                {
                    return;
                }
                if (m_Job.IsFaulted) Log.Exception(m_Job.Exception);
                else UploadMesh();
                m_Job = null;
            }

            Camera camera = ViewCamera != null ? ViewCamera : Camera.main;
            int count = GatherParticles(camera);
            m_nLastBuildParticleCount = count;
            int portalCount = m_Portals.Count;
            for (int i = 0; i < portalCount; ++i) m_PortalArray[i] = m_Portals[i];

            BlobRenderInfo info = BlobRenderInfo.Default;
            info.CubeWidth = IsosurfaceBoxWidth;
            Vector3 eye = camera != null ? SourceUnits.ToSource(camera.transform.position) : Vector3.zero;

            if (count == 0)
            {
                m_Context.Output.Clear();
                UploadMesh();
                return;
            }

            if (AllowTwoPasses && BlobRender.UseTwoPassesToDraw(count))
            {
                BlobRenderContext context = m_Context;
                ImpParticle[] particles = m_ImpParticles;
                BlobPortalMatrix[] portals = m_PortalArray;
                bool useBlobulator = UseBlobulator;
                m_Job = Task.Run(() => BlobRender.RenderBlob(context, useBlobulator, info, eye, portals, portalCount, particles, count));
            }
            else
            {
                BlobRender.RenderBlob(m_Context, UseBlobulator, info, eye, m_PortalArray, portalCount, m_ImpParticles, count);
                UploadMesh();
            }
        }

        public void BuildImmediate(Camera camera = null)
        {
            EnsureInitialized();
            WaitForJob();
            m_Job = null;
            ApplyMaterial();
            int count = GatherParticles(camera);
            m_nLastBuildParticleCount = count;
            int portalCount = m_Portals.Count;
            for (int i = 0; i < portalCount; ++i) m_PortalArray[i] = m_Portals[i];
            BlobRenderInfo info = BlobRenderInfo.Default;
            info.CubeWidth = IsosurfaceBoxWidth;
            Vector3 eye = camera != null ? SourceUnits.ToSource(camera.transform.position) : Vector3.zero;
            BlobRender.RenderBlob(m_Context, UseBlobulator, info, eye, m_PortalArray, portalCount, m_ImpParticles, count);
            UploadMesh();
        }

        int GatherParticles(Camera camera)
        {
            int total = m_Particles.Count;
            if (m_ImpParticles.Length < total)
            {
                m_ImpParticles = new ImpParticle[Mathf.NextPowerOfTwo(total)];
            }

            bool cull = CullOutOfViewParticles && camera != null;
            bool stereo = false;
            if (cull)
            {
                stereo = camera.stereoEnabled;
                if (stereo)
                {
                    GeometryUtility.CalculateFrustumPlanes(camera.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left) * camera.GetStereoViewMatrix(Camera.StereoscopicEye.Left), m_Planes);
                    GeometryUtility.CalculateFrustumPlanes(camera.GetStereoProjectionMatrix(Camera.StereoscopicEye.Right) * camera.GetStereoViewMatrix(Camera.StereoscopicEye.Right), m_PlanesRight);
                }
                else
                {
                    GeometryUtility.CalculateFrustumPlanes(camera, m_Planes);
                }
            }

            bool filterEye = camera != null && DrawDistanceFromEye > 0.0f;
            Vector3 eyeMeters = camera != null ? camera.transform.position : Vector3.zero;
            float distThresholdSq = SourceUnits.ToMeters(DrawDistanceFromEye);
            distThresholdSq *= distThresholdSq;

            int count = 0;
            for (int i = 0; i < total; ++i)
            {
                Particle p = m_Particles[i];
                if (filterEye && (p.Position - eyeMeters).sqrMagnitude < distThresholdSq)
                {
                    continue;
                }
                if (cull)
                {
                    float radius = SourceUnits.ToMeters(p.RadiusScale * 24.0f);
                    bool culled = BlobRender.CullSphere(m_Planes, 5, p.Position, radius);
                    if (culled && stereo)
                    {
                        culled = BlobRender.CullSphere(m_PlanesRight, 5, p.Position, radius);
                    }
                    if (culled)
                    {
                        continue;
                    }
                }
                m_ImpParticles[count++] = new ImpParticle(SourceUnits.ToSource(p.Position), p.RadiusScale);
            }
            return count;
        }

        void UploadMesh()
        {
            BlobMeshBuffer output = m_Context.Output;
            m_Mesh.Clear(true);
            if (output.VertexCount > 0 && output.IndexCount > 0)
            {
                m_Mesh.SetVertices(output.Positions, 0, output.VertexCount, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                m_Mesh.SetNormals(output.Normals, 0, output.VertexCount, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                m_Mesh.SetIndices(output.Indices, 0, output.IndexCount, MeshTopology.Triangles, 0, false);
                m_Mesh.bounds = output.GetBounds();
            }
            UpdateDisplacement(output.IndexCount > 0);
        }

        public bool PaintDecals = true;
        public bool SinkIntoSurfaces = true;
        public float SunkRadiusScale = 0.12f;
        public float PaintDecalLifetime = 120.0f;
        public int MaxPaintDecalsPerFrame = 5;
        public float PaintSplatRadius = SourceUnits.ToMeters(60.0f);
        public float PaintParticleRadius = 0.19f;

        readonly Dictionary<(int, Vector3Int, PaintPowerType), float> m_PaintedCells = new Dictionary<(int, Vector3Int, PaintPowerType), float>();
        readonly Collider[] m_PaintOverlaps = new Collider[32];
        static readonly Vector3[] SurfaceProbeDirections =
        {
            Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back,
            new Vector3(1, 1, 1).normalized, new Vector3(-1, 1, 1).normalized,
            new Vector3(1, -1, 1).normalized, new Vector3(1, 1, -1).normalized,
            new Vector3(-1, -1, 1).normalized, new Vector3(-1, 1, -1).normalized,
            new Vector3(1, -1, -1).normalized, new Vector3(-1, -1, -1).normalized,
        };
        int m_PaintCursor;
        float m_NextPaintPrune;

        void SinkParticles()
        {
            for (int n = 0; n < m_Particles.Count; ++n)
            {
                Particle particle = m_Particles[n];
                float radius = PaintParticleRadius * Mathf.Max(particle.RadiusScale, 0.5f);
                int hits = Physics.OverlapSphereNonAlloc(particle.Position, radius * 1.3f, m_PaintOverlaps, ~(1 << SurfaceLayer), QueryTriggerInteraction.Ignore);
                float best = 0.0f;
                Vector3 bestNormal = Vector3.up;
                for (int h = 0; h < hits; ++h)
                {
                    Collider collider = m_PaintOverlaps[h];
                    if (collider == null || collider.attachedRigidbody != null && !collider.attachedRigidbody.isKinematic) continue;
                    if (!TrySurfaceContact(collider, particle.Position, radius * 1.3f, out Vector3 point, out Vector3 normal)) continue;
                    if (BlobPortalTransit.IsOpening(collider, point, radius * .5f)) continue;
                    float depth = Mathf.Clamp01((radius * 1.3f - Vector3.Dot(particle.Position - point, normal)) / (radius * 1.3f));
                    if (depth > best) { best = depth; bestNormal = normal; }
                }
                if (best <= 0.0f) continue;
                float t = Mathf.SmoothStep(0.0f, 1.0f, best);
                particle.RadiusScale *= Mathf.Lerp(1.0f, SunkRadiusScale, t);
                particle.Position -= bestNormal * (t * radius * 0.5f);
                m_Particles[n] = particle;
            }
        }

        void SplatDecals()
        {
            float now = Time.time;
            if (now >= m_NextPaintPrune)
            {
                m_NextPaintPrune = now + 5.0f;
                var stale = new List<(int, Vector3Int, PaintPowerType)>();
                foreach (var pair in m_PaintedCells) if (now - pair.Value > PaintDecalLifetime * 0.5f) stale.Add(pair.Key);
                foreach (var key in stale) m_PaintedCells.Remove(key);
            }
            if (PaintType == PaintPowerType.Erase || m_Particles.Count == 0) return;
            Color32 tint = PaintBlobMaterial.GetPaintColor(PaintType);
            int budget = Mathf.Max(1, MaxPaintDecalsPerFrame);
            int count = m_Particles.Count;
            int visits = Mathf.Min(count, 48);
            for (int n = 0; n < visits && budget > 0; ++n)
            {
                m_PaintCursor = (m_PaintCursor + 1) % count;
                Particle particle = m_Particles[m_PaintCursor];
                float radius = PaintParticleRadius * Mathf.Max(particle.RadiusScale, 0.5f);
                int hits = Physics.OverlapSphereNonAlloc(particle.Position, radius * 1.3f, m_PaintOverlaps, ~(1 << SurfaceLayer),
                    QueryTriggerInteraction.Ignore);
                for (int h = 0; h < hits; ++h)
                {
                    Collider collider = m_PaintOverlaps[h];
                    if (collider == null || collider.attachedRigidbody != null && !collider.attachedRigidbody.isKinematic) continue;
                    if (!TrySurfaceContact(collider, particle.Position, radius * 1.3f, out Vector3 closest, out Vector3 normal)) continue;
                    if (BlobPortalTransit.IsOpening(collider, closest, radius * .5f)) continue;
                    float diameter = Mathf.Max(radius, PaintSplatRadius) * 2.0f * UnityEngine.Random.Range(0.85f, 1.18f);
                    var key = PaintCell(collider, closest);
                    if (m_PaintedCells.ContainsKey(key)) continue;
                    if (!DecalSystem.ProjectPaint(collider, closest, normal, diameter, tint, PaintDecalLifetime)) continue;
                    m_PaintedCells[key] = now;
                    budget--;
                    break;
                }
            }
        }

        (int, Vector3Int, PaintPowerType) PaintCell(Collider collider, Vector3 point)
        {
            float cell = Mathf.Max(PaintSplatRadius * 0.8f, 0.05f);
            return (collider.GetInstanceID(), new Vector3Int(Mathf.FloorToInt(point.x / cell),
                Mathf.FloorToInt(point.y / cell), Mathf.FloorToInt(point.z / cell)), PaintType);
        }

        internal static bool TrySurfaceContact(Collider collider, Vector3 position, float radius, out Vector3 point, out Vector3 normal)
        {
            point = default;
            normal = default;
            if (collider is BoxCollider || collider is SphereCollider || collider is CapsuleCollider ||
                collider is MeshCollider convex && convex.convex)
            {
                Vector3 closest = collider.ClosestPoint(position);
                Vector3 away = position - closest;
                if (away.sqrMagnitude > radius * radius) return false;
                if (away.sqrMagnitude > 1e-8f)
                {
                    normal = away.normalized;
                    point = closest;
                    if (collider.Raycast(new Ray(closest + normal * .05f, -normal), out var hit, .1f))
                    { point = hit.point; normal = hit.normal; }
                    return true;
                }
            }
            float bestDistance = radius * radius + 1e-6f;
            bool found = false;
            float reach = radius * 2f;
            foreach (var direction in SurfaceProbeDirections)
            {
                if (!collider.Raycast(new Ray(position + direction * reach, -direction), out var hit, reach * 2f)) continue;
                float distance = (hit.point - position).sqrMagnitude;
                if (distance > bestDistance) continue;
                bestDistance = distance;
                point = hit.point;
                normal = hit.normal;
                found = true;
            }
            return found;
        }

        internal void FrameUpdate(int frame)
        {
            if (!IsBuilding)
            {
                m_Context.FrameUpdate(frame);
            }
        }
    }
}
