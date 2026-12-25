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
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types.Blobulator
{
    public enum Ep3BlobParticleType
    {
        Root,
        Core,
        Sticky,
        Skin,
        Tentacle,
    }

    public enum Ep3BlobStalkState
    {
        None,
        Far,
        Near,
        Lunging,
    }

    [DefaultExecutionOrder(-100)]
    public partial class Ep3BlobSimulation : MonoBehaviour
    {
        public const int BLOB_SIZE_TINY = 5;
        public const int BLOB_SIZE_SMALL = 35;
        public const int BLOB_SIZE_MEDIUM = 245;
        public const int BLOB_SIZE_LARGE = 555;
        const float BLOB_CONTACT_RETAIN_TIME = 0.1f;
        const float STRAGGLER_SPEED = 100.0f;
        const float BIRTH_DURATION = 2.0f;
        const float BIRTH_START_RADIUS = 2.0f;
        const float DEATH_PAUSE = 1.5f;
        const float DEATH_MELT = 1.5f;
        const float DYING_PARTICLE_TIME = 1.5f;

        public int ParticleCount = 100;
        
        public float ParticleRadius = 6.5f;
        
        public int BrainParticleCount = 6;
        
        public LayerMask CollisionMask = ~((1 << 2) | (1 << 4));
        
        public Camera ViewCamera;
        
        public int NavMeshAgentTypeId = 0;

        public Transform Target;
        
        public float StalkDistance = 8.0f;
        
        public float StalkNearDistance = 140.0f;
        
        public float StalkGoalUpdateFrequency = 0.2f;
        
        public float StalkPredictTime = 0.8f;
        
        public float StalkPredictMaxDist = 60.0f;
        
        public float LungeTriggerVelocity = 35.0f;
        
        public float LungeDuration = 0.5f;
        
        public float LungeTimeout = 1.5f;
        
        public bool LungeAtStillTargets = true;
        
        public float TargetRadius = 0.18f;
        
        public float TargetHeight = 0.55f;
        
        public float TouchDamageFrequency = 0.25f;

        public float MaxSpeed = 80.0f;
        public float LungeSpeed = 190.0f;
        public float TimeToMaxSpeed = 0.3f;
        public float BrakeDistance = 24.0f;
        public float MaxGoalAcceleration = 900.0f;
        public float WaypointSpacing = 1.5f;

        public float SubstepRate = 120.0f;
        
        public float NeighborRestDistance = 1.83f;
        
        public float NeighborMaxDistance = 1.9f;
        
        public float BondStrain = 1.8f;
        
        public float NeighborSpring = 0.071f;
        
        public float TreeUpdateInterval = 0.1f;
        
        public float BondSurfaceTension = 0.045f;
        public float BondLJAttraction = 75.0f;
        public float BondLJRepulsion = 18.7f;
        public float BondLinearAttraction = 469.0f;
        public float BondLinearRepulsion = 0.0f;
        public float BondMaxRepulsion = 11940.0f;
        public float BondMaxAttraction = 25543.0f;
        
        public float BondBrakeTime = 0.1f;
        public float NeighborViscosity = 0.5f;
        public float GlobalViscosity = 2.9f;
        
        public float ViscosityLimit = 3.0f;
        
        public float UnsupportedGravityScale = 1.6f;
        public float StickyRoot = 300.0f;
        public float StickyCore = 300.0f;
        public float StickySticky = 400.0f;
        public float StickySkin = 200.0f;
        public float StickyTentacle = 100.0f;
        public float RandomForce = 40.0f;
        
        public float BrainViscosity = 0.11f;
        public float BrainLJAttraction = 500.0f;
        public float BrainLJRepulsion = 500.0f;
        public float BrainLinearAttraction = 60.0f;
        public float BrainLinearRepulsion = 0.0f;
        public float BrainMaxRepulsion = 4000.0f;
        public float BrainMaxAttraction = 1500.0f;
        public float MaxParticleSpeed = 700.0f;

        public Action<Transform> TouchedTarget;
        public Action Melted;

        Vector3[] m_Pos = new Vector3[0];
        Vector3[] m_Vel = new Vector3[0];
        Vector3[] m_Acc = new Vector3[0];
        Vector3[] m_Surface = new Vector3[0];
        Vector3[] m_ContactNormal = new Vector3[0];
        Vector3[] m_AvgSurface = new Vector3[0];
        Ep3BlobParticleType[] m_Type = new Ep3BlobParticleType[0];
        bool[] m_Brain = new bool[0];
        float[] m_Support = new float[0];
        float[] m_BlurSupport = new float[0];
        float[] m_BlurWeight = new float[0];
        float[] m_Contact = new float[0];
        float[] m_LastContact = new float[0];
        float[] m_StrayTime = new float[0];
        float[] m_BirthTime = new float[0];
        float[] m_DeathTime = new float[0];
        int[] m_Parent = new int[0];
        float[] m_TreeDistance = new float[0];
        float[] m_CoreField = new float[0];
        int[] m_Neighbors = new int[0];
        int[] m_NeighborIndex = new int[0];
        float[] m_NeighborDistance = new float[0];
        Vector3[] m_NeighborDir = new Vector3[0];
        int[] m_Next = new int[0];
        int[] m_BrainList = new int[0];
        readonly List<int> m_Sorted = new List<int>();
        int m_Count;
        int m_Root;
        float m_InteractionScale = 1.0f;
        float m_AverageNeighbors;
        float m_NextTreeUpdate;
        const float BRAIN_RADIUS_SCALE = 0.8f;

        List<ArmSegment>[] m_ArmSegments = new List<ArmSegment>[0];
        int[] m_ConnectedBy = new int[0];
        Vector4[] m_Pulse = new Vector4[0];
        float[] m_MeleeTime = new float[0];
        float[] m_ContactStart = new float[0];
        ArmNode[] m_ArmNodes = new ArmNode[0];
        readonly System.Random m_PulseRandom = new System.Random(4321);

        readonly Dictionary<long, int> m_Grid = new Dictionary<long, int>();

        readonly Collider[] m_Overlaps = new Collider[16];
        readonly HashSet<Collider> m_Ignored = new HashSet<Collider>();
        SphereCollider m_Probe;
        NavMeshPath m_Path;
        readonly List<Vector3> m_Corners = new List<Vector3>();
        System.Random m_Random = new System.Random(1234);

        PaintBlobRenderer m_SkinRenderer;
        PaintBlobRenderer m_BrainRenderer;
        Material m_SkinMaterial;
        Material m_BrainMaterial;
        Material m_ArmMaterial;
        MeshRenderer m_ArmRenderer;
        Mesh m_ArmMesh;
        readonly List<Vector3> m_ArmVertices = new List<Vector3>();
        readonly List<Vector3> m_ArmNormals = new List<Vector3>();
        readonly List<Vector4> m_ArmUVs = new List<Vector4>();
        readonly List<Color> m_ArmColors = new List<Color>();
        readonly List<int> m_ArmIndices = new List<int>();

        float m_Time;
        float m_Accumulator;
        bool m_Initialized;
        bool m_Dead;
        bool m_MeltedFired;
        float m_DeathStart;

        Ep3BlobStalkState m_StalkState = Ep3BlobStalkState.None;
        Vector3 m_StalkGoal;
        Vector3 m_MoveTarget;
        float m_GoalPathDistance;
        float m_LastStalkGoalUpdate = float.NegativeInfinity;
        float m_LastStalkLungeTime;
        float m_DistanceToTarget = float.MaxValue;
        Vector3 m_TargetGround;
        Vector3 m_LastTargetGround;
        Vector3 m_TargetVelocity;
        bool m_HasTargetSample;
        float m_NextTouchTime;

        public int TotalParticleCount => m_Count;
        public int LiveParticleCount { get; private set; }
        public int LiveBrainCount { get; private set; }
        public int LiveSkinCount => LiveParticleCount - LiveBrainCount;
        public float BrainExposure => LiveParticleCount > 0 ? (float)LiveBrainCount / LiveParticleCount : 1.0f;
        public bool IsDead => m_Dead;
        public Ep3BlobStalkState StalkState => m_StalkState;
        public float DistanceToTarget => m_DistanceToTarget;
        public Vector3 StalkGoalMeters => SourceUnits.ToMeters(m_StalkGoal);
        public Vector3 CenterMeters { get; private set; }
        public Bounds BoundsMeters { get; private set; }
        public int TouchCount { get; private set; }
        public int LungeCount { get; private set; }
        public int ContactingParticles { get; private set; }
        public int CornerCount => m_Corners.Count;
        public double LastUpdateMilliseconds { get; private set; }
        public PaintBlobRenderer SkinRenderer => m_SkinRenderer;
        public PaintBlobRenderer BrainRenderer => m_BrainRenderer;
        public MeshRenderer ArmRenderer => m_ArmRenderer;
        public int ArmSegmentCount { get; private set; }
        public int PulseCount { get; private set; }
        public float BrainGlow { get; private set; }
        public float MaxBrainGlow { get; private set; }
        float RadiusMeters => SourceUnits.ToMeters(ParticleRadius);
        float RestDistance => NeighborRestDistance * ParticleRadius;
        float InteractionDistance => NeighborMaxDistance * ParticleRadius * m_InteractionScale;

        public Vector3 GetParticlePositionMeters(int index) => SourceUnits.ToMeters(m_Pos[index]);
        public bool IsParticleAlive(int index) => m_DeathTime[index] < 0;
        public bool IsBrainParticle(int index) => m_Brain[index];

        public void IgnoreCollider(Collider collider)
        {
            if (collider != null) m_Ignored.Add(collider);
        }

        void Awake() => BlobulatorSystem.Simulations.Add(this);

        void Start()
        {
            if (!m_Initialized) Spawn(transform.position, ParticleCount);
        }

        public void Spawn(Vector3 groundMeters, int count)
        {
            EnsureRenderers();
            count = Mathf.Clamp(count, 2, 2000);
            ParticleCount = count;
            Reserve(count);
            m_Count = count;
            m_InteractionScale = 1.0f;
            m_AverageNeighbors = 0.0f;

            float R = ParticleRadius;
            float rest = RestDistance;
            float dome = Mathf.Max(2.0f, Mathf.Pow(count / 100.0f, 1.0f / 3.0f) * 3.6f) * R;
            Vector3 ground = SourceUnits.ToSource(groundMeters);
            var points = new List<Vector3>(count);
            float minSqr = 0.75f * rest * 0.75f * rest;
            int tries = 0;
            while (points.Count < count)
            {
                tries++;
                Vector3 q = new Vector3(Range(-1, 1), Range(-1, 1), Range(-1, 1));
                if (q.sqrMagnitude > 1.0f) continue;
                q *= dome;
                q.y = Mathf.Abs(q.y) * 0.8f + R;
                bool crowded = false;
                if (tries < 20000)
                {
                    for (int k = 0; k < points.Count && !crowded; ++k)
                        crowded = (points[k] - (ground + q)).sqrMagnitude < minSqr;
                }
                if (!crowded) points.Add(ground + q);
            }

            Vector3 rootTarget = ground + Vector3.up * R;
            int rootIndex = 0;
            for (int k = 1; k < count; ++k)
                if ((points[k] - rootTarget).sqrMagnitude < (points[rootIndex] - rootTarget).sqrMagnitude) rootIndex = k;
            (points[0], points[rootIndex]) = (points[rootIndex], points[0]);

            for (int i = 0; i < count; ++i)
            {
                InitParticle(i, points[i], Ep3BlobParticleType.Skin, false, m_Time - BIRTH_DURATION);
                m_Vel[i] = Jitter(10.0f);
                int nearest = -1;
                float nearestDistance = float.MaxValue;
                for (int k = 0; k < i; ++k)
                {
                    float d = (points[k] - points[i]).sqrMagnitude;
                    if (d < nearestDistance) { nearestDistance = d; nearest = k; }
                }
                m_Parent[i] = nearest;
            }
            m_Root = 0;
            m_Type[0] = Ep3BlobParticleType.Root;

            int brainCount = Mathf.Min(BrainParticleCount > 0 ? BrainParticleCount : 6, count);
            var order = new List<int>(count);
            for (int i = 0; i < count; ++i) order.Add(i);
            order.Sort((a, b) => (m_Pos[a] - m_Pos[0]).sqrMagnitude.CompareTo((m_Pos[b] - m_Pos[0]).sqrMagnitude));
            for (int k = 0; k < brainCount; ++k) m_Brain[order[k]] = true;

            m_Initialized = true;
            m_Dead = false;
            m_MeltedFired = false;
            m_StalkGoal = m_MoveTarget = SourceUnits.ToSource(groundMeters);
            m_NextTreeUpdate = 0.0f;
            UpdateStats();
            FindNeighbors();
            OrganizeParticleStructure();
            ImproveGroupTrees();
            OrganizeParticleStructure();
            for (int i = 0; i < count; ++i)
            {
                bool core = m_Brain[i] || m_Type[i] == Ep3BlobParticleType.Root || m_Type[i] == Ep3BlobParticleType.Core;
                m_CoreField[i] = core ? 1.0f : 0.0f;
            }
            UpdateRenderers();
        }

        void InitParticle(int i, Vector3 position, Ep3BlobParticleType type, bool brain, float birthTime)
        {
            m_Pos[i] = position;
            m_Vel[i] = Vector3.zero;
            m_Acc[i] = Vector3.zero;
            m_Type[i] = type;
            m_Brain[i] = brain;
            m_Support[i] = 0;
            m_Contact[i] = 0;
            m_LastContact[i] = float.NegativeInfinity;
            m_Surface[i] = Vector3.up;
            m_ContactNormal[i] = Vector3.up;
            m_StrayTime[i] = 0;
            m_BirthTime[i] = birthTime;
            m_DeathTime[i] = -1;
            m_Parent[i] = -1;
            m_Neighbors[i] = 0;
            m_CoreField[i] = 0.0f;
            m_ConnectedBy[i] = -1;
            m_Pulse[i] = new Vector4(0, 0, 0, -1);
            m_MeleeTime[i] = float.NegativeInfinity;
            m_ContactStart[i] = float.NegativeInfinity;
            if (m_ArmSegments[i] == null) m_ArmSegments[i] = new List<ArmSegment>(2);
            m_ArmSegments[i].Clear();
        }

        Vector3 Jitter(float amount) =>
            new Vector3((float)m_Random.NextDouble() * 2 - 1, (float)m_Random.NextDouble() * 2 - 1, (float)m_Random.NextDouble() * 2 - 1) * amount;

        void Reserve(int count)
        {
            if (m_Pos.Length >= count) return;
            int size = Mathf.NextPowerOfTwo(count);
            Array.Resize(ref m_Pos, size);
            Array.Resize(ref m_Vel, size);
            Array.Resize(ref m_Acc, size);
            Array.Resize(ref m_Surface, size);
            Array.Resize(ref m_ContactNormal, size);
            Array.Resize(ref m_AvgSurface, size);
            Array.Resize(ref m_Type, size);
            Array.Resize(ref m_Brain, size);
            Array.Resize(ref m_Support, size);
            Array.Resize(ref m_BlurSupport, size);
            Array.Resize(ref m_BlurWeight, size);
            Array.Resize(ref m_Contact, size);
            Array.Resize(ref m_LastContact, size);
            Array.Resize(ref m_StrayTime, size);
            Array.Resize(ref m_BirthTime, size);
            Array.Resize(ref m_DeathTime, size);
            Array.Resize(ref m_Parent, size);
            Array.Resize(ref m_TreeDistance, size);
            Array.Resize(ref m_CoreField, size);
            Array.Resize(ref m_Neighbors, size);
            Array.Resize(ref m_Next, size);
            Array.Resize(ref m_NeighborIndex, size * MAX_NEIGHBORS);
            Array.Resize(ref m_NeighborDistance, size * MAX_NEIGHBORS);
            Array.Resize(ref m_NeighborDir, size * MAX_NEIGHBORS);
            Array.Resize(ref m_BrainList, size);
            Array.Resize(ref m_ArmSegments, size);
            Array.Resize(ref m_ConnectedBy, size);
            Array.Resize(ref m_Pulse, size);
            Array.Resize(ref m_MeleeTime, size);
            Array.Resize(ref m_ContactStart, size);
            Array.Resize(ref m_ArmNodes, size);
        }

        void EnsureRenderers()
        {
            if (m_SkinRenderer != null) return;
            if (m_Probe == null)
            {
                var probe = new GameObject("Ep3Blob collision probe") { hideFlags = HideFlags.HideAndDontSave };
                probe.layer = 2;
                probe.transform.position = new Vector3(0, -100000, 0);
                m_Probe = probe.AddComponent<SphereCollider>();
                m_Probe.isTrigger = true;
            }
            m_SkinMaterial = Ep3BlobMaterial.CreateSkin();
            m_BrainMaterial = Ep3BlobMaterial.CreateBrain();
            m_BrainRenderer = CreateRenderer("Ep3 blob brain", m_BrainMaterial, 0, false);
            m_SkinRenderer = CreateRenderer("Ep3 blob skin", m_SkinMaterial, 4, true);

            m_ArmMaterial = Ep3BlobMaterial.CreateArms();
            if (m_ArmMaterial != null)
            {
                var arms = new GameObject("Ep3 blob arms");
                arms.transform.SetParent(transform, false);
                arms.layer = 0;
                m_ArmMesh = new Mesh { name = "ep3blob_arms" };
                m_ArmMesh.MarkDynamic();
                arms.AddComponent<MeshFilter>().sharedMesh = m_ArmMesh;
                m_ArmRenderer = arms.AddComponent<MeshRenderer>();
                m_ArmRenderer.sharedMaterial = m_ArmMaterial;
                m_ArmRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                m_ArmRenderer.receiveShadows = false;
                m_ArmRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                m_ArmRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
        }

        PaintBlobRenderer CreateRenderer(string name, Material material, int layer, bool capture)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<PaintBlobRenderer>();
            renderer.MaterialOverride = material;
            renderer.SurfaceLayer = layer;
            renderer.UseScreenCapture = capture;
            renderer.PaintDecals = false;
            renderer.SinkIntoSurfaces = false;
            renderer.IsosurfaceBoxWidth = BlobRender.paintblob_isosurface_box_width * ParticleRadius / 6.5f;
            renderer.DrawDistanceFromEye = 0;
            return renderer;
        }

        void OnDestroy()
        {
            BlobulatorSystem.Simulations.Remove(this);
            if (m_Probe != null) Destroy(m_Probe.gameObject);
            if (m_SkinMaterial != null) Destroy(m_SkinMaterial);
            if (m_BrainMaterial != null) Destroy(m_BrainMaterial);
            if (m_ArmMaterial != null) Destroy(m_ArmMaterial);
            if (m_ArmMesh != null) Destroy(m_ArmMesh);
        }

        public int Shed(int count, Vector3 hitPointMeters, Vector3 directionMeters)
        {
            if (count <= 0 || !m_Initialized) return 0;
            Vector3 hit = SourceUnits.ToSource(hitPointMeters);
            Vector3 dir = directionMeters.sqrMagnitude > 1e-6f ? directionMeters.normalized : Vector3.up;
            int shed = 0;
            while (shed < count)
            {
                int best = -1;
                float bestDist = float.MaxValue;
                for (int i = 0; i < m_Count; ++i)
                {
                    if (m_DeathTime[i] >= 0 || m_Brain[i]) continue;
                    float d = (m_Pos[i] - hit).sqrMagnitude;
                    if (d < bestDist) { bestDist = d; best = i; }
                }
                if (best < 0) break;
                m_DeathTime[best] = m_Time;
                m_Vel[best] += dir * 150.0f + Vector3.up * 90.0f + Jitter(60.0f);
                shed++;
            }
            UpdateStats();
            return shed;
        }

        public int Regenerate(int count)
        {
            if (count <= 0 || m_Dead || !m_Initialized) return 0;
            Vector3 brain = BrainCenter();
            Reserve(m_Count + count);
            float startRadius = ParticleRadius * (BIRTH_START_RADIUS + Mathf.Pow(LiveParticleCount, 0.33f));
            for (int k = 0; k < count; ++k)
            {
                Vector3 offset = Vector3.zero;
                for (int tries = 0; tries < 64; ++tries)
                {
                    Vector3 test = new Vector3(Range(-1, 1), Range(0.2f, 1), Range(-1, 1)).normalized * startRadius;
                    if (Physics.CheckSphere(SourceUnits.ToMeters(brain + test), RadiusMeters, CollisionMask, QueryTriggerInteraction.Ignore)) continue;
                    offset = test;
                    break;
                }
                int i = m_Count++;
                var type = (k & 1) == 0 ? Ep3BlobParticleType.Sticky : Ep3BlobParticleType.Skin;
                InitParticle(i, brain + offset, type, false, m_Time + Range(0, BIRTH_DURATION * 0.5f));
            }
            UpdateStats();
            return count;
        }

        public void Die()
        {
            if (m_Dead) return;
            m_Dead = true;
            m_DeathStart = m_Time;
            m_StalkState = Ep3BlobStalkState.None;
        }

        float Range(float a, float b) => a + (float)m_Random.NextDouble() * (b - a);

        void Update()
        {
            if (!m_Initialized) return;
            if (RemotePlayback)
            {
                UpdateRenderers();
                return;
            }
            var watch = System.Diagnostics.Stopwatch.StartNew();
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            float step = 1.0f / Mathf.Max(SubstepRate, 15.0f);
            m_Accumulator += dt;
            UpdateTarget(dt);
            int steps = 0;
            while (m_Accumulator >= step && steps < 12)
            {
                m_Accumulator -= step;
                m_Time += step;
                DoPhysics(step);
                steps++;
            }
            if (steps == 12) m_Accumulator = 0;
            RemoveExpiredParticles();
            UpdateStats();
            UpdateTouch();
            UpdateArmature(dt);
            UpdateRenderers();
            LastUpdateMilliseconds = watch.Elapsed.TotalMilliseconds;

            if (m_Dead && !m_MeltedFired && m_Time - m_DeathStart > DEATH_PAUSE + DEATH_MELT)
            {
                m_MeltedFired = true;
                m_SkinRenderer.gameObject.SetActive(false);
                m_BrainRenderer.gameObject.SetActive(false);
                if (m_ArmRenderer != null) m_ArmRenderer.gameObject.SetActive(false);
                Melted?.Invoke();
            }
        }

        void UpdateTarget(float dt)
        {
            if (Target == null || m_Dead)
            {
                m_StalkState = Ep3BlobStalkState.None;
                m_DistanceToTarget = float.MaxValue;
                m_HasTargetSample = false;
                return;
            }
            Vector3 top = Target.position;
            Vector3 ground = Physics.Raycast(top, Vector3.down, out RaycastHit hit, 4.0f, CollisionMask, QueryTriggerInteraction.Ignore) &&
                             !m_Ignored.Contains(hit.collider) ? hit.point : top + Vector3.down * TargetHeight;
            m_TargetGround = SourceUnits.ToSource(ground);
            if (m_HasTargetSample && dt > 0)
            {
                Vector3 velocity = (m_TargetGround - m_LastTargetGround) / dt;
                velocity.y = 0;
                m_TargetVelocity = Vector3.Lerp(m_TargetVelocity, velocity, 1.0f - Mathf.Exp(-dt * 8.0f));
            }
            m_LastTargetGround = m_TargetGround;
            m_HasTargetSample = true;
            if (m_StalkState == Ep3BlobStalkState.None) m_StalkState = Ep3BlobStalkState.Far;
            StalkUpdateState();
        }

        void StalkUpdateState()
        {
            if (m_StalkState == Ep3BlobStalkState.Far && m_DistanceToTarget < StalkNearDistance)
            {
                m_StalkState = Ep3BlobStalkState.Near;
                m_LastStalkLungeTime = m_Time;
            }
            if (m_StalkState == Ep3BlobStalkState.Near)
            {
                if (m_DistanceToTarget > StalkNearDistance)
                {
                    m_StalkState = Ep3BlobStalkState.Far;
                }
                else if (m_Time > m_LastStalkLungeTime + LungeTimeout)
                {
                    StalkInitiateLunge();
                }
            }
            if (m_StalkState == Ep3BlobStalkState.Lunging && m_Time > m_LastStalkLungeTime + LungeDuration)
            {
                m_StalkState = Ep3BlobStalkState.Near;
            }
            StalkGoalUpdate();
        }

        void StalkInitiateLunge()
        {
            bool fleeing = m_TargetVelocity.magnitude > LungeTriggerVelocity;
            bool still = LungeAtStillTargets && m_DistanceToTarget < StalkDistance + 6.0f * ParticleRadius;
            if (fleeing || still)
            {
                m_StalkState = Ep3BlobStalkState.Lunging;
                m_LastStalkLungeTime = m_Time;
                LungeCount++;
                m_LastStalkGoalUpdate = float.NegativeInfinity;
            }
        }

        // go now, don't wait for the stalking to work itself up to it.
        public void Lunge()
        {
            if (Target == null || m_Dead) return;
            m_StalkState = Ep3BlobStalkState.Lunging;
            m_LastStalkLungeTime = m_Time;
            LungeCount++;
            m_LastStalkGoalUpdate = float.NegativeInfinity;
        }

        void StalkGoalUpdate()
        {
            if (m_Time < m_LastStalkGoalUpdate + StalkGoalUpdateFrequency) return;
            m_LastStalkGoalUpdate = m_Time;

            Vector3 from = SourceUnits.ToSource(CenterMeters);
            BuildPath(from, m_TargetGround);
            float pathLength = 0;
            for (int i = 1; i < m_Corners.Count; ++i) pathLength += Vector3.Distance(m_Corners[i - 1], m_Corners[i]);
            m_DistanceToTarget = pathLength;

            bool lunging = m_StalkState == Ep3BlobStalkState.Lunging;
            float keep = lunging ? 0.0f : StalkDistance;
            float distToMove = Mathf.Max(0.0f, pathLength - keep);
            Vector3 goal = m_Corners[0];
            Vector3 lastDir = Vector3.forward;
            float walked = 0;
            int goalSegment = 1;
            for (int i = 1; i < m_Corners.Count; ++i)
            {
                Vector3 a = m_Corners[i - 1], b = m_Corners[i];
                float len = Vector3.Distance(a, b);
                if (len > 1e-3f) lastDir = (b - a) / len;
                goalSegment = i;
                if (walked + len >= distToMove)
                {
                    goal = a + lastDir * (distToMove - walked);
                    break;
                }
                walked += len;
                goal = b;
            }

            if (StalkPredictTime > 0 && goalSegment == m_Corners.Count - 1)
            {
                Vector3 extrapolation = Vector3.ClampMagnitude(m_TargetVelocity * StalkPredictTime, StalkPredictMaxDist);
                Vector3 blobPathDir = lastDir;
                float distToCancel = -Vector3.Dot(blobPathDir, extrapolation);
                const float toCancel = 1.1f, fromCancel = 0.6f;
                distToCancel *= distToCancel > 0 ? toCancel : fromCancel;
                extrapolation += distToCancel * blobPathDir;
                if (!lunging)
                {
                    Vector3 testPos = goal + extrapolation;
                    for (int guard = 0; guard < 32 && Vector3.Distance(testPos, m_TargetGround) < StalkDistance * 0.5f; ++guard)
                    {
                        Vector3 dirToTestPos = (testPos - from).normalized;
                        float extrapolatedDist = Mathf.Clamp(Vector3.Dot(extrapolation, dirToTestPos), 0, 4.0f);
                        if (extrapolatedDist < 0.1f) break;
                        extrapolation -= extrapolatedDist * dirToTestPos;
                        testPos = goal + extrapolation;
                    }
                }
                extrapolation *= HullTraceFraction(goal, goal + extrapolation);
                goal += extrapolation;
            }
            m_StalkGoal = goal;
            m_GoalPathDistance = distToMove;

            m_MoveTarget = goal;
            float along = 0;
            for (int i = 1; i < m_Corners.Count; ++i)
            {
                along += Vector3.Distance(m_Corners[i - 1], m_Corners[i]);
                if (along >= distToMove) break;
                if (i < m_Corners.Count - 1 && Vector3.Distance(from, m_Corners[i]) > 2.0f * ParticleRadius)
                {
                    m_MoveTarget = m_Corners[i];
                    break;
                }
            }
        }

        void BuildPath(Vector3 fromSource, Vector3 toSource)
        {
            m_Corners.Clear();
            Vector3 from = SourceUnits.ToMeters(fromSource), to = SourceUnits.ToMeters(toSource);
            if (m_Path == null) m_Path = new NavMeshPath();
            var filter = new NavMeshQueryFilter { agentTypeID = NavMeshAgentTypeId, areaMask = NavMesh.AllAreas };
            if (NavMesh.SamplePosition(from, out NavMeshHit a, 1.5f, filter) &&
                NavMesh.SamplePosition(to, out NavMeshHit b, 1.5f, filter) &&
                NavMesh.CalculatePath(a.position, b.position, filter, m_Path) &&
                m_Path.status != NavMeshPathStatus.PathInvalid && m_Path.corners.Length >= 2)
            {
                m_Corners.Add(fromSource);
                Vector3[] corners = m_Path.corners;
                for (int i = 1; i < corners.Length - 1; ++i) m_Corners.Add(SourceUnits.ToSource(corners[i]));
                m_Corners.Add(toSource);
                return;
            }
            m_Corners.Add(fromSource);
            m_Corners.Add(toSource);
        }

        float HullTraceFraction(Vector3 fromSource, Vector3 toSource)
        {
            Vector3 from = SourceUnits.ToMeters(fromSource) + Vector3.up * RadiusMeters * 2;
            Vector3 delta = SourceUnits.ToMeters(toSource - fromSource);
            float length = delta.magnitude;
            if (length < 1e-4f) return 1.0f;
            return Physics.SphereCast(from, RadiusMeters, delta / length, out RaycastHit hit, length, CollisionMask, QueryTriggerInteraction.Ignore) &&
                   !m_Ignored.Contains(hit.collider) ? hit.distance / length : 1.0f;
        }

        const int MAX_NEIGHBORS = 50;
        const float NEIGHBOR_GOAL = 30.0f;
        const float NEIGHBOR_DESIRED_COMPRESSION = 0.2f;

        struct BondForceInfo
        {
            public float TouchDistance, LJAttraction, LJRepulsion, LinearAttraction, LinearRepulsion, MaxAttraction, MaxRepulsion;
        }

        bool IsBirth(int i) => m_Time - m_BirthTime[i] < BIRTH_DURATION;

        void DoPhysics(float dt)
        {
            FindNeighbors();
            if (m_Time >= m_NextTreeUpdate)
            {
                m_NextTreeUpdate = m_Time + TreeUpdateInterval;
                OrganizeParticleStructure();
                ImproveGroupTrees();
            }
            UpdateSupport(dt);
            for (int i = 0; i < m_Count; ++i) m_Acc[i] = Vector3.zero;
            Vector3 center = SourceUnits.ToSource(CenterMeters);
            Vector3 brain = BrainCenter();
            float melt = MeltFraction();
            if (!m_Dead)
            {
                for (int i = 0; i < m_Count; ++i)
                {
                    if (m_DeathTime[i] < 0) MoveTowardsGoal(i, center, dt);
                }
            }

            ApplyNeighborForces(melt);
            ApplyNeighborViscosity();
            ApplyParentBondForces(melt);
            ApplyGlobalViscosity();
            Vector3 gravity = SourceUnits.ToSource(Physics.gravity);
            for (int i = 0; i < m_Count; ++i)
            {
                bool dying = m_DeathTime[i] >= 0;
                ApplyGravity(i, gravity, dying || melt > 0);
                if (dying) continue;
                ApplyStickyForce(i, melt);
                ApplyRandomForce(i);
                ApplyBirthForce(i, brain);
            }
            ApplyBrainForces(melt);
            Integrate(dt, brain);
            SolveBrainConstraints(melt);
        }

        long CellKey(Vector3 p, float cell)
        {
            long x = Mathf.FloorToInt(p.x / cell) & 0x1FFFFF;
            long y = Mathf.FloorToInt(p.y / cell) & 0x1FFFFF;
            long z = Mathf.FloorToInt(p.z / cell) & 0x1FFFFF;
            return x | (y << 21) | (z << 42);
        }

        void AddNeighbor(int a, int b, float dist, Vector3 dir)
        {
            int start = a * MAX_NEIGHBORS;
            int n = m_Neighbors[a];
            if (n == MAX_NEIGHBORS)
            {
                int far = 0;
                for (int k = 1; k < n; ++k)
                    if (m_NeighborDistance[start + k] > m_NeighborDistance[start + far]) far = k;
                if (m_NeighborDistance[start + far] <= dist) return;
                m_NeighborIndex[start + far] = b;
                m_NeighborDistance[start + far] = dist;
                m_NeighborDir[start + far] = dir;
                return;
            }
            m_NeighborIndex[start + n] = b;
            m_NeighborDistance[start + n] = dist;
            m_NeighborDir[start + n] = dir;
            m_Neighbors[a] = n + 1;
        }

        void FindNeighbors()
        {
            float lastAverage = m_AverageNeighbors > 0.0f ? m_AverageNeighbors : 1.0f;
            float newScale = m_InteractionScale * (NEIGHBOR_GOAL / lastAverage);
            m_InteractionScale = newScale * 0.05f + m_InteractionScale * 0.95f;
            if (m_InteractionScale > 1.0f || m_InteractionScale <= 0.0f || float.IsNaN(m_InteractionScale) || float.IsInfinity(m_InteractionScale))
            {
                m_InteractionScale = 1.0f;
            }

            float h = InteractionDistance;
            m_Grid.Clear();
            for (int i = 0; i < m_Count; ++i)
            {
                m_Neighbors[i] = 0;
                m_Next[i] = -1;
                if (m_DeathTime[i] >= 0) continue;
                long key = CellKey(m_Pos[i], h);
                if (m_Grid.TryGetValue(key, out int head)) m_Next[i] = head;
                m_Grid[key] = i;
            }
            float h2 = h * h;
            int live = 0;
            for (int i = 0; i < m_Count; ++i)
            {
                if (m_DeathTime[i] >= 0) continue;
                live++;
                Vector3 p = m_Pos[i];
                int cx = Mathf.FloorToInt(p.x / h), cy = Mathf.FloorToInt(p.y / h), cz = Mathf.FloorToInt(p.z / h);
                for (int dx = -1; dx <= 1; ++dx)
                    for (int dy = -1; dy <= 1; ++dy)
                        for (int dz = -1; dz <= 1; ++dz)
                        {
                            long key = ((long)((cx + dx) & 0x1FFFFF)) | ((long)((cy + dy) & 0x1FFFFF) << 21) | ((long)((cz + dz) & 0x1FFFFF) << 42);
                            if (!m_Grid.TryGetValue(key, out int j)) continue;
                            for (; j >= 0; j = m_Next[j])
                            {
                                if (j <= i) continue;
                                Vector3 d = m_Pos[j] - p;
                                float d2 = d.sqrMagnitude;
                                if (d2 >= h2 || d2 < 1e-8f) continue;
                                float dist = Mathf.Sqrt(d2);
                                Vector3 dir = d / dist;
                                AddNeighbor(i, j, dist, dir);
                                AddNeighbor(j, i, dist, -dir);
                            }
                        }
            }

            int total = 0;
            for (int i = 0; i < m_Count; ++i)
            {
                int n = m_Neighbors[i];
                total += n;
                int start = i * MAX_NEIGHBORS;
                for (int a = 1; a < n; ++a)
                {
                    int idx = m_NeighborIndex[start + a];
                    float dist = m_NeighborDistance[start + a];
                    Vector3 dir = m_NeighborDir[start + a];
                    int b = a - 1;
                    while (b >= 0 && m_NeighborDistance[start + b] > dist)
                    {
                        m_NeighborIndex[start + b + 1] = m_NeighborIndex[start + b];
                        m_NeighborDistance[start + b + 1] = m_NeighborDistance[start + b];
                        m_NeighborDir[start + b + 1] = m_NeighborDir[start + b];
                        b--;
                    }
                    m_NeighborIndex[start + b + 1] = idx;
                    m_NeighborDistance[start + b + 1] = dist;
                    m_NeighborDir[start + b + 1] = dir;
                }
            }
            m_AverageNeighbors = live > 0 ? (float)total / live : 0.0f;
        }

        void UpdateSupport(float dt)
        {
            float lerp = 1.0f - Mathf.Pow(0.9f, dt * 60.0f);
            for (int i = 0; i < m_Count; ++i)
            {
                bool strong = m_Type[i] == Ep3BlobParticleType.Sticky || m_Type[i] == Ep3BlobParticleType.Root || m_Brain[i];
                float target = m_DeathTime[i] >= 0 ? 0 : m_Contact[i] * (strong ? 5.0f : 1.0f);
                m_Support[i] = Mathf.Lerp(m_Support[i], target, lerp);
                m_BlurSupport[i] = m_Support[i];
                m_BlurWeight[i] = 1.0f;
                m_AvgSurface[i] = m_Surface[i];
            }
            float blurRadius = 2.5f * ParticleRadius;
            float oneOverRadiusSqr = 1.0f / (blurRadius * blurRadius);
            for (int i = 0; i < m_Count; ++i)
            {
                int start = i * MAX_NEIGHBORS;
                for (int k = 0; k < m_Neighbors[i]; ++k)
                {
                    int j = m_NeighborIndex[start + k];
                    float d = m_NeighborDistance[start + k];
                    m_AvgSurface[j] += m_Surface[i];
                    if (d >= blurRadius) continue;
                    float w = Mathf.Exp(-d * d * oneOverRadiusSqr);
                    m_BlurSupport[j] += w * m_Support[i];
                    m_BlurWeight[j] += w;
                }
            }
            for (int i = 0; i < m_Count; ++i) m_Support[i] = m_BlurSupport[i] / m_BlurWeight[i];
        }

        static float ComputeBondForce(int neighborCount, float dist, float surfaceTension, in BondForceInfo info)
        {
            float oneOverDist = 1.0f / (dist + 0.0001f);
            float p1 = info.TouchDistance * oneOverDist;
            float p2 = p1 * p1;
            float p4 = p2 * p2;
            float surfaceTensionModifier = (12.0f * surfaceTension) / (neighborCount + 0.1f) + 1.0f;
            float force = surfaceTensionModifier * (info.LJAttraction * p2 - info.LJRepulsion * p4);
            float distFromGoal = dist - info.TouchDistance;
            force += Mathf.Max(info.LinearAttraction * distFromGoal, 0.0f);
            force += Mathf.Min(-info.LinearRepulsion * distFromGoal, 0.0f);
            return Mathf.Clamp(force, -info.MaxRepulsion, info.MaxAttraction);
        }

        void ApplyNeighborForces(float melt)
        {
            float rest = RestDistance;
            Vector3 gravity = SourceUnits.ToSource(Physics.gravity);
            float gravityLength = gravity.magnitude;
            if (gravityLength < 1e-3f) return;
            Vector3 gravityDir = gravity / gravityLength;
            float denominator = NEIGHBOR_DESIRED_COMPRESSION * rest;
            float springConstant = gravityLength / (denominator * denominator) * NeighborSpring * (1.0f - melt);

            for (int b1 = 0; b1 < m_Count; ++b1)
            {
                if (m_DeathTime[b1] >= 0 || IsBirth(b1)) continue;
                float availableSupport = m_Support[b1];
                int start = b1 * MAX_NEIGHBORS;
                for (int k = 0; k < m_Neighbors[b1]; ++k)
                {
                    int b2 = m_NeighborIndex[start + k];
                    if (b2 == m_Root) continue;
                    Vector3 dir = m_NeighborDir[start + k];

                    float compress = rest - m_NeighborDistance[start + k];
                    Vector3 force = dir * (springConstant * compress * compress);

                    Vector3 moveDir = m_Acc[b2];
                    float moveLength = moveDir.magnitude;
                    if (moveLength > 1e-3f)
                    {
                        moveDir /= moveLength;
                        force -= 0.5f * Vector3.Dot(moveDir, force) * moveDir;
                    }
                    m_Acc[b2] += force;

                    if (m_Type[b2] < m_Type[b1]) continue;
                    if (m_Brain[b2] && !m_Brain[b1]) continue;
                    if (availableSupport < m_Support[b2]) continue;
                    float dot = Vector3.Dot(m_Surface[b1], dir);
                    float deltaSupport = availableSupport - m_Support[b2];
                    availableSupport -= deltaSupport;

                    Vector3 tangent = m_Surface[b1] - dot * dir;
                    if (tangent.magnitude < 1e-3f)
                    {
                        tangent = new Vector3(-m_Surface[b1].y, m_Surface[b1].x, 0.0f);
                        if (tangent.magnitude < 1e-3f) tangent = new Vector3(-m_Surface[b1].z, 0.0f, m_Surface[b1].x);
                    }
                    tangent.Normalize();
                    float tangentForce = Mathf.Lerp(2.0f, 1.0f, Mathf.Clamp01(dot + 1.0f)) * 2.0f * gravityLength * deltaSupport;
                    m_Acc[b2] += tangent * (tangentForce * (1.0f - melt));

                    float against = Vector3.Dot(m_Surface[b1], gravityDir) + 1.0f;
                    m_Acc[b2] -= gravityDir * (gravityLength * 0.75f * against * Mathf.Clamp01(deltaSupport) * (1.0f - melt));
                }
            }
        }

        void ApplyNeighborViscosity()
        {
            for (int i = 0; i < m_Count; ++i)
            {
                if (i == m_Root || m_DeathTime[i] >= 0 || IsBirth(i)) continue;
                int n = m_Neighbors[i];
                if (n == 0) continue;
                Vector3 average = Vector3.zero;
                int start = i * MAX_NEIGHBORS;
                for (int k = 0; k < n; ++k) average += m_Vel[m_NeighborIndex[start + k]];
                average /= n;
                Vector3 relative = m_Vel[i] - average;
                float speed = relative.magnitude;
                if (speed < 1e-4f) continue;
                float damp = Mathf.Min(NeighborViscosity * speed * speed, ViscosityLimit * speed);
                m_Acc[i] -= relative / speed * damp;
            }
        }

        void ApplyParentBondForces(float melt)
        {
            var info = new BondForceInfo
            {
                TouchDistance = RestDistance,
                LJAttraction = BondLJAttraction,
                LJRepulsion = BondLJRepulsion,
                LinearAttraction = BondLinearAttraction,
                LinearRepulsion = BondLinearRepulsion,
                MaxAttraction = BondMaxAttraction,
                MaxRepulsion = BondMaxRepulsion,
            };
            float scale = 1.0f - melt;
            for (int i = 0; i < m_Count; ++i)
            {
                if (m_DeathTime[i] >= 0 || IsBirth(i)) continue;
                int parent = m_Parent[i];
                if (parent < 0 || parent >= m_Count || m_DeathTime[parent] >= 0) continue;
                Vector3 dir = m_Pos[parent] - m_Pos[i] + BondBrakeTime * (m_Vel[parent] - m_Vel[i]);
                float dist = dir.magnitude;
                if (dist < 1e-5f) continue;
                dir /= dist;
                float force = ComputeBondForce(m_Neighbors[i], dist, BondSurfaceTension, in info) * scale;
                if (i != m_Root) m_Acc[i] += dir * force;
                if (parent != m_Root) m_Acc[parent] -= dir * force;
            }
        }

        void MoveTowardsGoal(int i, Vector3 center, float dt)
        {
            if (m_StalkState == Ep3BlobStalkState.None) return;
            float support = Mathf.Min(m_Support[i], 1.0f);
            if (support <= 0.001f) return;
            Vector3 toGoal = m_MoveTarget - center;
            toGoal.y *= 0.25f;
            float distance = toGoal.magnitude;
            float speed = m_StalkState == Ep3BlobStalkState.Lunging ? LungeSpeed : MaxSpeed;
            float remaining = m_StalkState == Ep3BlobStalkState.Lunging ? distance : Vector3.Distance(m_StalkGoal, center);
            float brake = Mathf.Clamp01(remaining / Mathf.Max(BrakeDistance, 1e-3f));
            float factor = 1.0f;
            if (distance > 1e-3f && m_Root >= 0 && i != m_Root)
            {
                float ahead = Vector3.Dot(m_Pos[i] - m_Pos[m_Root], toGoal / distance) / (WaypointSpacing * ParticleRadius);
                factor = ahead >= 0 ? Mathf.Lerp(1.0f, 0.6f, Mathf.Clamp01(ahead / 3.0f)) : Mathf.Lerp(1.0f, 3.0f, Mathf.Clamp01(-ahead / 3.0f));
            }
            Vector3 desired = distance > 1e-3f ? toGoal / distance * speed * brake * factor : Vector3.zero;
            Vector3 n = m_Surface[i];
            float into = Vector3.Dot(desired, n);
            if (into < 0) desired -= into * n;
            Vector3 v = m_Vel[i];
            Vector3 vTangent = v - Vector3.Dot(v, n) * n;
            Vector3 accel = Vector3.ClampMagnitude((desired - vTangent) / Mathf.Max(TimeToMaxSpeed, dt), MaxGoalAcceleration);
            m_Acc[i] += accel * support;
        }

        void ApplyGlobalViscosity()
        {
            for (int i = 0; i < m_Count; ++i)
            {
                if (i == m_Root) continue;
                Vector3 v = m_Vel[i];
                float speed = v.magnitude;
                if (speed < 1e-4f) continue;
                float viscosity = Mathf.Clamp01(m_Support[i]) * GlobalViscosity;
                float damp = Mathf.Min(viscosity * speed * speed, ViscosityLimit * speed);
                m_Acc[i] -= v / speed * damp;
            }
        }

        void ApplyGravity(int i, Vector3 gravity, bool full)
        {
            if (!full && IsBirth(i)) return;
            float x = Mathf.Clamp01(1.0f - m_Support[i]);
            float scale = full ? 1.0f : (3 * x * x - 2 * x * x * x) * UnsupportedGravityScale;
            m_Acc[i] += gravity * scale;
        }

        void ApplyStickyForce(int i, float melt)
        {
            if (i == m_Root || IsBirth(i)) return;
            float sticky;
            switch (m_Type[i])
            {
                case Ep3BlobParticleType.Root: sticky = StickyRoot; break;
                case Ep3BlobParticleType.Core: sticky = StickyCore; break;
                case Ep3BlobParticleType.Sticky: sticky = StickySticky; break;
                case Ep3BlobParticleType.Skin: sticky = StickySkin; break;
                default: sticky = StickyTentacle; break;
            }
            m_Acc[i] -= m_Surface[i] * (sticky * Mathf.Clamp01(m_Support[i]) * (1.0f - melt));
        }

        void ApplyRandomForce(int i)
        {
            if (i == m_Root || IsBirth(i)) return;
            m_Acc[i] += RandomUnit() * RandomForce;
        }

        Vector3 RandomUnit()
        {
            for (int tries = 0; tries < 8; ++tries)
            {
                Vector3 v = Jitter(1.0f);
                float length = v.magnitude;
                if (length > 0.05f && length <= 1.0f) return v / length;
            }
            return Vector3.up;
        }

        void ApplyBirthForce(int i, Vector3 brain)
        {
            float birth = (m_Time - m_BirthTime[i]) / BIRTH_DURATION;
            if (birth >= 1.0f) return;
            Vector3 inward = brain - m_Pos[i];
            float distance = inward.magnitude;
            if (distance > 2.0f * RestDistance) m_Acc[i] += inward / distance * (600.0f * (1.0f - Mathf.Clamp01(birth)));
        }

        void ApplyBrainForces(float melt)
        {
            if (melt > 0.0f) return;
            int n = GatherBrain();
            if (n == 0) return;
            Vector3 brainVelocity = Vector3.zero;
            for (int a = 0; a < n; ++a) brainVelocity += m_Vel[m_BrainList[a]];
            brainVelocity /= n;
            var info = new BondForceInfo
            {
                TouchDistance = RestDistance,
                LJAttraction = BrainLJAttraction,
                LJRepulsion = BrainLJRepulsion,
                LinearAttraction = BrainLinearAttraction,
                LinearRepulsion = BrainLinearRepulsion,
                MaxAttraction = BrainMaxAttraction,
                MaxRepulsion = BrainMaxRepulsion,
            };
            for (int a = 0; a < n; ++a)
            {
                int b1 = m_BrainList[a];
                if (b1 == m_Root) continue;
                Vector3 relative = m_Vel[b1] - brainVelocity;
                float speed = relative.magnitude;
                if (speed > 1e-4f)
                {
                    float damp = Mathf.Min(BrainViscosity * speed * speed, ViscosityLimit * speed);
                    m_Acc[b1] -= relative / speed * damp;
                }
                for (int b = 0; b < n; ++b)
                {
                    if (b == a) continue;
                    Vector3 dir = m_Pos[m_BrainList[b]] - m_Pos[b1];
                    float dist = dir.magnitude;
                    if (dist < 1e-5f) continue;
                    m_Acc[b1] += dir / dist * ComputeBondForce(0, dist, 0.0f, in info);
                }
            }
        }

        int GatherBrain()
        {
            int n = 0;
            for (int i = 0; i < m_Count; ++i)
            {
                if (m_Brain[i] && m_DeathTime[i] < 0) m_BrainList[n++] = i;
            }
            return n;
        }

        void SolveBrainConstraints(float melt)
        {
            if (melt > 0.0f) return;
            int n = GatherBrain();
            if (n < 2) return;
            float hi = 1.732f * ParticleRadius, lo = 0.4f * ParticleRadius;
            int offset = n / 2;
            for (int iteration = 0; iteration < 3; ++iteration)
            {
                for (int a = 0; a < n; ++a)
                {
                    ConstrainLength(m_BrainList[a], m_BrainList[(a + 1) % n], lo, hi);
                    if (offset + a < n) ConstrainLength(m_BrainList[a], m_BrainList[offset + a], lo, hi);
                }
            }
        }

        void ConstrainLength(int a, int b, float lo, float hi)
        {
            if (a == b) return;
            Vector3 d = m_Pos[b] - m_Pos[a];
            float dist = d.magnitude;
            if (dist < 1e-5f) return;
            float error = dist > hi ? dist - hi : dist < lo ? dist - lo : 0.0f;
            if (error == 0.0f) return;
            float wa = a == m_Root ? 0.0f : 1.0f, wb = b == m_Root ? 0.0f : 1.0f;
            float total = wa + wb;
            if (total <= 0.0f) return;
            Vector3 correction = d / dist * error;
            m_Pos[a] += correction * (wa / total);
            m_Pos[b] -= correction * (wb / total);
        }

        float TreeDistance(int p)
        {
            float dist = 0.0f;
            for (int guard = 0; guard <= m_Count && m_Parent[p] >= 0; ++guard)
            {
                dist += (m_Pos[m_Parent[p]] - m_Pos[p]).magnitude;
                p = m_Parent[p];
            }
            return dist;
        }

        bool IsChild(int possibleParent, int possibleChild)
        {
            for (int guard = 0; guard <= m_Count && m_Parent[possibleChild] >= 0; ++guard)
            {
                if (m_Parent[possibleChild] == possibleParent) return true;
                possibleChild = m_Parent[possibleChild];
            }
            return false;
        }

        bool IsObstacleBetween(int a, int b)
        {
            Vector3 from = SourceUnits.ToMeters(m_Pos[a]), to = SourceUnits.ToMeters(m_Pos[b]);
            return Physics.Linecast(from, to, out RaycastHit hit, CollisionMask, QueryTriggerInteraction.Ignore) && !m_Ignored.Contains(hit.collider);
        }

        void OrganizeParticleStructure()
        {
            m_Sorted.Clear();
            for (int i = 0; i < m_Count; ++i)
            {
                if (m_DeathTime[i] >= 0) continue;
                m_TreeDistance[i] = TreeDistance(i);
                m_Sorted.Add(i);
            }
            int groupSize = m_Sorted.Count;
            if (groupSize == 0) return;
            m_Sorted.Sort((a, b) =>
            {
                int c = m_TreeDistance[a].CompareTo(m_TreeDistance[b]);
                return c != 0 ? c : a.CompareTo(b);
            });

            int nonRoot = groupSize - 1;
            int left = nonRoot;
            int core = Mathf.Min(Mathf.RoundToInt(nonRoot * 0.05f), left); left -= core;
            int sticky = Mathf.Min(Mathf.RoundToInt(nonRoot * 0.50f), left); left -= sticky;
            int skin = Mathf.Min(Mathf.RoundToInt(nonRoot * 0.35f), left); left -= skin;
            int tentacle = Mathf.Min(Mathf.RoundToInt(nonRoot * 0.10f), left); left -= tentacle;
            skin += left;

            int index = 0;
            m_Type[m_Sorted[index]] = Ep3BlobParticleType.Root;
            m_Root = m_Sorted[index++];
            for (int k = 0; k < core; ++k) m_Type[m_Sorted[index++]] = Ep3BlobParticleType.Core;
            for (int k = 0; k < sticky; ++k) m_Type[m_Sorted[index++]] = Ep3BlobParticleType.Sticky;
            for (int k = 0; k < skin; ++k) m_Type[m_Sorted[index++]] = Ep3BlobParticleType.Skin;
            for (int k = 0; k < tentacle; ++k) m_Type[m_Sorted[index++]] = Ep3BlobParticleType.Tentacle;
        }

        void ImproveGroupTrees()
        {
            if (m_Root < 0 || m_Root >= m_Count) return;
            float bondStrainDistance = RestDistance * BondStrain;
            Vector3 rootPosition = m_Pos[m_Root];
            for (int p = 0; p < m_Count; ++p)
            {
                if (m_DeathTime[p] >= 0 || p == m_Root || m_Parent[p] < 0) continue;
                int best = -1;
                float bestScore = float.MaxValue;
                int start = p * MAX_NEIGHBORS;
                for (int k = 0; k < m_Neighbors[p]; ++k)
                {
                    int np = m_NeighborIndex[start + k];
                    float dist = m_NeighborDistance[start + k];
                    if (dist >= bondStrainDistance) continue;
                    float score = dist + Vector3.Distance(m_Pos[np], rootPosition);
                    if (score < bestScore && !IsChild(p, np) && !IsObstacleBetween(p, np))
                    {
                        best = np;
                        bestScore = score;
                    }
                }
                if (best >= 0) m_Parent[p] = best;
            }
        }

        void Integrate(float dt, Vector3 brain)
        {
            float r = RadiusMeters;
            int contacting = 0;
            float contactLerp = 1.0f - Mathf.Pow(0.5f, dt * 60.0f);
            float looseLerp = 1.0f - Mathf.Pow(0.9f, dt * 60.0f);
            float strayDistance = Mathf.Pow(0.24f * Mathf.Max(LiveParticleCount, 1), 1.0f / 3.0f) * RestDistance * 1.8f + 3.0f * ParticleRadius;
            for (int i = 0; i < m_Count; ++i)
            {
                bool dying = m_DeathTime[i] >= 0;
                Vector3 v = m_Vel[i];
                bool farAway = (m_Pos[i] - brain).sqrMagnitude > strayDistance * strayDistance;
                if (!dying && !m_Dead && (m_Neighbors[i] == 0 || farAway))
                {
                    m_StrayTime[i] += dt;
                    if (m_StrayTime[i] > 0.5f)
                    {
                        Vector3 back = brain - m_Pos[i];
                        if (back.sqrMagnitude > 1e-4f) v = Vector3.Lerp(v, back.normalized * STRAGGLER_SPEED, 0.2f);
                    }
                }
                else
                {
                    m_StrayTime[i] = 0;
                }
                v += m_Acc[i] * dt;
                v = Vector3.ClampMagnitude(v, MaxParticleSpeed);

                Vector3 pm = SourceUnits.ToMeters(m_Pos[i]);
                Vector3 next = SourceUnits.ToMeters(m_Pos[i] + v * dt);
                Vector3 normalSum = Vector3.zero;

                Vector3 delta = next - pm;
                float length = delta.magnitude;
                if (length > r * 0.5f &&
                    Physics.SphereCast(pm, r * 0.5f, delta / length, out RaycastHit hit, length, CollisionMask, QueryTriggerInteraction.Ignore) &&
                    !m_Ignored.Contains(hit.collider))
                {
                    next = pm + delta / length * Mathf.Max(0, hit.distance - 0.001f);
                    normalSum += hit.normal;
                }

                m_Probe.radius = r;
                int count = Physics.OverlapSphereNonAlloc(next, r, m_Overlaps, CollisionMask, QueryTriggerInteraction.Ignore);
                for (int c = 0; c < count; ++c)
                {
                    Collider other = m_Overlaps[c];
                    if (other == null || m_Ignored.Contains(other)) continue;
                    if (Physics.ComputePenetration(m_Probe, next, Quaternion.identity, other, other.transform.position, other.transform.rotation,
                                                   out Vector3 direction, out float distance))
                    {
                        next += direction * distance;
                        normalSum += direction;
                    }
                }

                if (normalSum.sqrMagnitude > 1e-8f)
                {
                    Vector3 n = normalSum.normalized;
                    float vn = Vector3.Dot(v, n);
                    if (vn < 0) v -= vn * n;
                    m_ContactNormal[i] = n;
                    m_LastContact[i] = m_Time;
                }
                m_Pos[i] = SourceUnits.ToSource(next);
                m_Vel[i] = v;

                bool inContact = m_Time - m_LastContact[i] < BLOB_CONTACT_RETAIN_TIME;
                if (inContact)
                {
                    if (m_Contact[i] < 0.2f) m_ContactStart[i] = m_Time;
                    m_Contact[i] = Mathf.Lerp(m_Contact[i], 1.0f, contactLerp);
                    m_Surface[i] = m_ContactNormal[i];
                    if (!dying) contacting++;
                }
                else
                {
                    m_Contact[i] = Mathf.Lerp(m_Contact[i], 0.0f, looseLerp);
                    if (m_AvgSurface[i].sqrMagnitude > 1e-6f) m_Surface[i] = m_AvgSurface[i].normalized;
                }
            }
            ContactingParticles = contacting;
        }

        float MeltFraction() => m_Dead ? Mathf.Clamp01((m_Time - m_DeathStart - DEATH_PAUSE) / DEATH_MELT) : 0.0f;

        void RemoveExpiredParticles()
        {
            for (int i = m_Count - 1; i >= 0; --i)
            {
                if (m_DeathTime[i] < 0 || m_Time - m_DeathTime[i] < DYING_PARTICLE_TIME) continue;
                int last = --m_Count;
                int grandParent = m_Parent[i];
                if (grandParent == last) grandParent = i;
                for (int j = 0; j <= last; ++j)
                {
                    if (m_Parent[j] == i) m_Parent[j] = grandParent;
                    else if (m_Parent[j] == last) m_Parent[j] = i;
                }
                for (int j = 0; j <= last; ++j)
                {
                    List<ArmSegment> segments = m_ArmSegments[j];
                    for (int s = segments.Count - 1; s >= 0; --s)
                    {
                        ArmSegment segment = segments[s];
                        if (segment.Start == i) segments.RemoveAt(s);
                        else if (segment.Start == last) { segment.Start = i; segments[s] = segment; }
                    }
                    if (m_ConnectedBy[j] == i) m_ConnectedBy[j] = -1;
                    else if (m_ConnectedBy[j] == last) m_ConnectedBy[j] = i;
                }
                if (m_Root == last) m_Root = i;
                if (i == last) continue;
                (m_ArmSegments[i], m_ArmSegments[last]) = (m_ArmSegments[last], m_ArmSegments[i]);
                m_Parent[i] = m_Parent[last];
                m_ConnectedBy[i] = m_ConnectedBy[last];
                m_Pulse[i] = m_Pulse[last];
                m_MeleeTime[i] = m_MeleeTime[last];
                m_ContactStart[i] = m_ContactStart[last];
                m_CoreField[i] = m_CoreField[last];
                m_Pos[i] = m_Pos[last];
                m_Vel[i] = m_Vel[last];
                m_Surface[i] = m_Surface[last];
                m_ContactNormal[i] = m_ContactNormal[last];
                m_Type[i] = m_Type[last];
                m_Brain[i] = m_Brain[last];
                m_Support[i] = m_Support[last];
                m_Contact[i] = m_Contact[last];
                m_LastContact[i] = m_LastContact[last];
                m_StrayTime[i] = m_StrayTime[last];
                m_BirthTime[i] = m_BirthTime[last];
                m_DeathTime[i] = m_DeathTime[last];
            }
        }

        Vector3 BrainCenter()
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            for (int i = 0; i < m_Count; ++i)
            {
                if (!m_Brain[i] || m_DeathTime[i] >= 0) continue;
                sum += m_Pos[i];
                n++;
            }
            return n > 0 ? sum / n : SourceUnits.ToSource(CenterMeters);
        }

        void UpdateStats()
        {
            int live = 0, brain = 0;
            Vector3 sum = Vector3.zero;
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < m_Count; ++i)
            {
                if (m_DeathTime[i] >= 0) continue;
                live++;
                if (m_Brain[i]) brain++;
                sum += m_Pos[i];
                min = Vector3.Min(min, m_Pos[i]);
                max = Vector3.Max(max, m_Pos[i]);
            }
            LiveParticleCount = live;
            LiveBrainCount = brain;
            if (live > 0)
            {
                CenterMeters = SourceUnits.ToMeters(sum / live);
                Vector3 pad = Vector3.one * (1.6f * ParticleRadius);
                var bounds = new Bounds();
                bounds.SetMinMax(SourceUnits.ToMeters(min - pad), SourceUnits.ToMeters(max + pad));
                BoundsMeters = bounds;
                transform.position = CenterMeters;
            }
        }

        void UpdateTouch()
        {
            if (Target == null || m_Dead) return;
            if (m_Time < m_NextTouchTime) return;
            Vector3 top = Target.position, bottom = top + Vector3.down * TargetHeight;
            float reach = RadiusMeters * 1.6f + TargetRadius;
            float reach2 = reach * reach;
            Vector3 segment = bottom - top;
            float segLen2 = Mathf.Max(segment.sqrMagnitude, 1e-6f);
            for (int i = 0; i < m_Count; ++i)
            {
                if (m_DeathTime[i] >= 0 || m_Brain[i]) continue;
                Vector3 p = SourceUnits.ToMeters(m_Pos[i]);
                float t = Mathf.Clamp01(Vector3.Dot(p - top, segment) / segLen2);
                if ((top + segment * t - p).sqrMagnitude > reach2) continue;
                m_NextTouchTime = m_Time + TouchDamageFrequency;
                TouchCount++;
                float melee2 = reach2;
                for (int k = 0; k < m_Count; ++k)
                {
                    if (m_DeathTime[k] >= 0) continue;
                    Vector3 q = SourceUnits.ToMeters(m_Pos[k]);
                    float tq = Mathf.Clamp01(Vector3.Dot(q - top, segment) / segLen2);
                    if ((top + segment * tq - q).sqrMagnitude <= melee2) m_MeleeTime[k] = m_Time;
                }
                TouchedTarget?.Invoke(Target);
                return;
            }
        }

        const float ARM_BREAK_DISTANCE = 4.0f;
        const float ARM_EXTEND = 1.3f;
        const float ARM_BEND = 0.33f;
        const int ARM_TESSELLATION = 4;
        const float ARM_PULSE_SPEED = 2.0f;
        const float ARM_PULSE_FREQUENCY = 0.3f;
        const float ARM_FLAG_TIME = 0.5f;

        struct ArmSegment
        {
            public int Start;
            public float Length;
            public Vector4 Pulse;
        }

        struct ArmNode
        {
            public float MinDistToRoot, MaxDistToRoot, DistToFirstCore, LengthToFirstCore, MinArmLength, MaxArmLength, ArmLength, DistToRoot;
            public Vector3 AvgTangent;
            public bool Leaf, RootNode;
            public int Visited;
        }

        void UpdateArmature(float dt)
        {
            float breakDistance = ARM_BREAK_DISTANCE * ParticleRadius;
            float breakDistanceSqr = breakDistance * breakDistance;
            for (int i = 0; i < m_Count; ++i)
            {
                int parent = m_Parent[i];
                if (parent < 0) m_ConnectedBy[i] = -1;
                Vector3 myPosition = m_Pos[i];
                List<ArmSegment> segments = m_ArmSegments[i];
                bool haveSegmentToParent = false;
                for (int j = 0; j < segments.Count; ++j)
                {
                    ArmSegment seg = segments[j];
                    seg.Pulse.w = Mathf.Max(seg.Pulse.w - ARM_PULSE_SPEED * dt, -1.0f);
                    float distSqr = (myPosition - m_Pos[seg.Start]).sqrMagnitude;
                    if (distSqr >= breakDistanceSqr)
                    {
                        seg.Length = Mathf.Min(breakDistance / Mathf.Sqrt(distSqr), seg.Length - 5.5f * dt);
                    }
                    else if (seg.Start == parent)
                    {
                        seg.Length += (m_ConnectedBy[i] == -1 ? 5.5f : 2.2f) * dt;
                    }
                    else if (seg.Start != m_ConnectedBy[i])
                    {
                        seg.Length -= 2.2f * dt;
                    }

                    if (seg.Length <= 0.0f)
                    {
                        if (seg.Start == m_ConnectedBy[i]) m_ConnectedBy[i] = -1;
                        segments[j] = segments[segments.Count - 1];
                        segments.RemoveAt(segments.Count - 1);
                        j--;
                        continue;
                    }
                    if (seg.Length >= 1.0f)
                    {
                        seg.Length = 1.0f;
                        m_ConnectedBy[i] = seg.Start;
                    }
                    else if (seg.Start == m_ConnectedBy[i])
                    {
                        m_ConnectedBy[i] = -1;
                    }
                    if (seg.Start == parent) haveSegmentToParent = true;
                    segments[j] = seg;
                }

                if (!haveSegmentToParent && parent >= 0 && !IsBirth(i) && m_DeathTime[i] < 0 && (myPosition - m_Pos[parent]).sqrMagnitude < breakDistanceSqr)
                {
                    segments.Add(new ArmSegment { Start = parent, Length = 0.0f, Pulse = new Vector4(0, 0, 0, -1) });
                }

                Vector4 pulse = m_Pulse[i];
                pulse.w = Mathf.Max(pulse.w - ARM_PULSE_SPEED * dt, -1.0f);
                m_Pulse[i] = pulse;
            }

            for (int i = 0; i < m_Count; ++i)
            {
                m_ArmNodes[i] = new ArmNode { MinDistToRoot = -1.0f, MaxDistToRoot = -1.0f, Leaf = true };
            }
            for (int i = 0; i < m_Count; ++i) WalkGraph(i, false);
            int visitId = 2;
            for (int i = 0; i < m_Count; ++i)
            {
                ArmNode node = m_ArmNodes[i];
                node.AvgTangent = node.AvgTangent.sqrMagnitude < 0.0001f ? Vector3.zero : node.AvgTangent.normalized;
                m_ArmNodes[i] = node;
                if (node.Leaf)
                {
                    Vector4 pulse = GetArmPulse(i, dt);
                    PropagateArmLength(node.MinDistToRoot, node.MaxDistToRoot, node.DistToFirstCore, pulse, i, visitId++);
                }
            }
        }

        int WalkGraph(int id, bool passedCoreParticle)
        {
            if (id < 0 || id >= m_Count) return -1;
            if (m_ArmNodes[id].MinDistToRoot >= 0.0f) return 0;
            if (m_ArmNodes[id].Visited == 1) return -1;
            m_ArmNodes[id].Visited = 1;

            Vector3 myPosition = m_Pos[id];
            m_ArmNodes[id].MinDistToRoot = float.MaxValue;
            m_ArmNodes[id].MaxDistToRoot = -float.MaxValue;
            m_ArmNodes[id].DistToFirstCore = float.MaxValue;
            if (m_Type[id] == Ep3BlobParticleType.Core || m_Type[id] == Ep3BlobParticleType.Root || passedCoreParticle)
            {
                m_ArmNodes[id].DistToFirstCore = 0.0f;
                passedCoreParticle = true;
            }

            int segmentCount = 0;
            List<ArmSegment> segments = m_ArmSegments[id];
            for (int j = 0; j < segments.Count; ++j)
            {
                ArmSegment seg = segments[j];
                if (seg.Start < 0 || seg.Start >= m_Count) continue;
                segmentCount++;
                m_ArmNodes[seg.Start].Leaf = false;
                if (WalkGraph(seg.Start, passedCoreParticle) == -1)
                {
                    m_ArmNodes[id].MinDistToRoot = 0.0f;
                    m_ArmNodes[id].MaxDistToRoot = 0.0f;
                    m_ArmNodes[id].DistToFirstCore = 0.0f;
                    m_ArmNodes[id].RootNode = true;
                }
                else
                {
                    Vector3 startPosition = m_Pos[seg.Start];
                    float segmentLength = (myPosition - startPosition).magnitude;
                    ArmNode start = m_ArmNodes[seg.Start];
                    m_ArmNodes[id].MinDistToRoot = Mathf.Min(m_ArmNodes[id].MinDistToRoot, start.MinDistToRoot + segmentLength);
                    m_ArmNodes[id].MaxDistToRoot = Mathf.Max(m_ArmNodes[id].MinDistToRoot, start.MaxDistToRoot + segmentLength);
                    if (!passedCoreParticle)
                    {
                        m_ArmNodes[id].DistToFirstCore = Mathf.Min(m_ArmNodes[id].DistToFirstCore, start.DistToFirstCore + segmentLength);
                    }
                    Vector3 tangent = seg.Length * (startPosition - myPosition);
                    m_ArmNodes[id].AvgTangent += tangent;
                    m_ArmNodes[seg.Start].AvgTangent += tangent;
                }
            }

            if (segmentCount == 0)
            {
                m_ArmNodes[id].MinDistToRoot = 0.0f;
                m_ArmNodes[id].MaxDistToRoot = 0.0f;
                m_ArmNodes[id].RootNode = true;
            }

            m_ArmNodes[id].MinArmLength = m_ArmNodes[id].MinDistToRoot;
            m_ArmNodes[id].MaxArmLength = m_ArmNodes[id].MaxDistToRoot;
            m_ArmNodes[id].LengthToFirstCore = m_ArmNodes[id].DistToFirstCore;
            m_ArmNodes[id].DistToRoot = m_ArmNodes[id].MinDistToRoot;
            return 0;
        }

        void PropagateArmLength(float minLength, float maxLength, float coreParticleLength, Vector4 pulse, int id, int visitId)
        {
            if (id < 0 || id >= m_Count) return;
            if (m_ArmNodes[id].Visited == visitId) return;
            m_ArmNodes[id].Visited = visitId;
            m_ArmNodes[id].MaxArmLength = Mathf.Max(maxLength, m_ArmNodes[id].MaxArmLength);
            m_ArmNodes[id].MinArmLength = Mathf.Max(minLength, m_ArmNodes[id].MinArmLength);
            m_ArmNodes[id].ArmLength = m_ArmNodes[id].MinArmLength;
            m_ArmNodes[id].LengthToFirstCore = Mathf.Max(coreParticleLength, m_ArmNodes[id].LengthToFirstCore);

            if (pulse.w > m_Pulse[id].w) m_Pulse[id] = pulse;
            List<ArmSegment> segments = m_ArmSegments[id];
            for (int j = 0; j < segments.Count; ++j)
            {
                ArmSegment seg = segments[j];
                if (pulse.w > seg.Pulse.w)
                {
                    seg.Pulse = pulse;
                    segments[j] = seg;
                }
                if (seg.Length >= 0.99f) PropagateArmLength(minLength, maxLength, coreParticleLength, pulse, seg.Start, visitId);
            }
        }

        Vector4 GetArmPulse(int id, float dt)
        {
            float pulse = 0.0f;
            Vector4 color = new Vector4(1, 1, 1, 0);
            if (m_Pulse[id].w < 0.3f)
            {
                float frequency;
                if (m_Time - m_MeleeTime[id] < ARM_FLAG_TIME) { frequency = 3.0f; color = new Vector4(1, 1, 0, 0); }
                else if (m_DeathTime[id] >= 0) { frequency = 3.0f; color = new Vector4(1, 0, 1, 0); }
                else if (m_Time - m_ContactStart[id] < ARM_FLAG_TIME) { frequency = 0.5f; color = new Vector4(0.1f, 0.1f, 1, 0); }
                else frequency = 0.2f * ARM_PULSE_FREQUENCY;
                if (!m_Dead && m_PulseRandom.NextDouble() < dt * frequency)
                {
                    pulse = 1.0f;
                    PulseCount++;
                }
            }
            color.w = pulse;
            return color;
        }

        Vector3 ArmPosition(int id)
        {
            ArmNode node = m_ArmNodes[id];
            float normalizedDistToCore = 0.0f;
            if (node.LengthToFirstCore > 0.001f && node.LengthToFirstCore < 1e8f && node.DistToFirstCore < 1e8f)
            {
                normalizedDistToCore = node.DistToFirstCore / node.LengthToFirstCore;
            }
            return m_Pos[id] - normalizedDistToCore * ARM_EXTEND * ParticleRadius * node.AvgTangent;
        }

        float ArmWidthAt(int id)
        {
            ArmNode node = m_ArmNodes[id];
            return node.ArmLength > 0.001f ? 1.0f - node.DistToRoot / node.ArmLength : 0.5f;
        }

        static float PulseBand(float armPos, float pulse)
        {
            const float pulseWidth = 0.3f;
            float a = Mathf.Clamp01((armPos - (pulse - pulseWidth)) / pulseWidth);
            float b = Mathf.Clamp01(1.0f - (armPos - pulse) / pulseWidth);
            return a * b;
        }

        Vector3 ComputeBrainGlow()
        {
            Vector3 glow = Vector3.zero;
            int count = 0;
            for (int i = 0; i < m_Count; ++i)
            {
                if (!(m_Brain[i] || m_Type[i] == Ep3BlobParticleType.Root || m_Type[i] == Ep3BlobParticleType.Core) || m_DeathTime[i] >= 0) continue;
                ArmNode node = m_ArmNodes[i];
                float armPos = node.ArmLength > 0.001f ? node.DistToRoot / node.ArmLength : 0.5f;
                float band = Mathf.Sqrt(PulseBand(armPos, m_Pulse[i].w));
                glow += new Vector3(m_Pulse[i].x, m_Pulse[i].y, m_Pulse[i].z) * band;
                count++;
            }
            return count > 0 ? glow / count : Vector3.zero;
        }

        void BuildArmMesh(float melt)
        {
            if (m_ArmMesh == null) return;
            m_ArmVertices.Clear();
            m_ArmNormals.Clear();
            m_ArmUVs.Clear();
            m_ArmColors.Clear();
            m_ArmIndices.Clear();
            Transform frame = m_ArmRenderer.transform;
            int segmentTotal = 0;
            if (melt < 1.0f)
            {
                for (int i = 0; i < m_Count; ++i)
                {
                    ArmNode node = m_ArmNodes[i];
                    Vector3 myPosition = ArmPosition(i);
                    float childWidth = ArmWidthAt(i);
                    float childU = node.DistToRoot;
                    List<ArmSegment> segments = m_ArmSegments[i];
                    for (int j = 0; j < segments.Count; ++j)
                    {
                        ArmSegment seg = segments[j];
                        if (seg.Start < 0 || seg.Start >= m_Count) continue;
                        ArmNode start = m_ArmNodes[seg.Start];
                        Vector3 v1 = ArmPosition(seg.Start);
                        float parentWidth = ArmWidthAt(seg.Start);
                        float parentU = start.DistToRoot;
                        float segChildWidth = childWidth;
                        float segChildU = childU;
                        if (seg.Length < 0.99f)
                        {
                            segChildWidth = 0.0f;
                            segChildU = Mathf.Lerp(parentU, childU, seg.Length);
                        }
                        Vector3 v2 = Vector3.Lerp(v1, myPosition, seg.Length);
                        float segmentLength = (v2 - v1).magnitude;
                        if (segmentLength <= 0.01f) continue;

                        float tangentScale = ARM_BEND * segmentLength;
                        Vector3 c0 = v1;
                        Vector3 c1 = v1 - tangentScale * start.AvgTangent;
                        Vector3 c2 = v2 + tangentScale * node.AvgTangent;
                        Vector3 c3 = v2;
                        int baseIndex = m_ArmVertices.Count;
                        var color = new Color(seg.Pulse.x, seg.Pulse.y, seg.Pulse.z, 1);
                        for (int k = 0; k <= ARM_TESSELLATION; ++k)
                        {
                            float t = (float)k / ARM_TESSELLATION;
                            float it = 1.0f - t;
                            Vector3 point = it * it * it * c0 + 3 * it * it * t * c1 + 3 * it * t * t * c2 + t * t * t * c3;
                            Vector3 tangent = 3 * it * it * (c1 - c0) + 6 * it * t * (c2 - c1) + 3 * t * t * (c3 - c2);
                            if (tangent.sqrMagnitude < 1e-8f) tangent = v2 - v1;
                            Vector3 local = frame.InverseTransformPoint(SourceUnits.ToMeters(point));
                            Vector3 localTangent = frame.InverseTransformDirection(tangent.normalized);
                            float width = Mathf.Lerp(parentWidth, segChildWidth, t);
                            float pulse = seg.Pulse.w;
                            for (int side = 0; side < 2; ++side)
                            {
                                m_ArmVertices.Add(local);
                                m_ArmNormals.Add(localTangent);
                                m_ArmUVs.Add(new Vector4(Mathf.Lerp(parentU, segChildU, t), side, width, pulse));
                                m_ArmColors.Add(color);
                            }
                            if (k > 0)
                            {
                                int a = baseIndex + (k - 1) * 2;
                                m_ArmIndices.Add(a); m_ArmIndices.Add(a + 1); m_ArmIndices.Add(a + 3);
                                m_ArmIndices.Add(a); m_ArmIndices.Add(a + 3); m_ArmIndices.Add(a + 2);
                            }
                        }
                        segmentTotal++;
                    }
                }
            }
            ArmSegmentCount = segmentTotal;
            if (m_ArmMaterial != null) m_ArmMaterial.SetFloat("_ArmFade", 1.0f - melt);
            m_ArmMesh.Clear();
            if (segmentTotal == 0) return;
            m_ArmMesh.SetVertices(m_ArmVertices);
            m_ArmMesh.SetNormals(m_ArmNormals);
            m_ArmMesh.SetUVs(0, m_ArmUVs);
            m_ArmMesh.SetColors(m_ArmColors);
            m_ArmMesh.SetTriangles(m_ArmIndices, 0, false);
            m_ArmMesh.RecalculateBounds();
            Bounds bounds = m_ArmMesh.bounds;
            bounds.Expand(SourceUnits.ToMeters(8.0f));
            m_ArmMesh.bounds = bounds;
        }

        void UpdateRenderers()
        {
            if (m_SkinRenderer == null) return;
            Camera camera = ViewCamera;
            m_SkinRenderer.ViewCamera = camera;
            m_BrainRenderer.ViewCamera = camera;
            m_SkinRenderer.ClearParticles();
            m_BrainRenderer.ClearParticles();
            float exposure = BrainExposure;
            float melt = MeltFraction();
            float coreLerp = 1.0f - Mathf.Pow(1.0f - 0.025f, Mathf.Min(Time.deltaTime, 0.1f) * 66.0f);
            for (int i = 0; i < m_Count; ++i)
            {
                float radius = 1.0f;
                float birth = (m_Time - m_BirthTime[i]) / BIRTH_DURATION;
                if (birth < 1.0f) radius *= Mathf.Clamp01(birth);
                if (m_DeathTime[i] >= 0) radius *= 1.0f - Mathf.Clamp01((m_Time - m_DeathTime[i]) / DYING_PARTICLE_TIME);
                radius *= 1.0f - melt;
                Vector3 position = SourceUnits.ToMeters(m_Pos[i]);

                float fieldStrength = radius;
                if (m_Brain[i]) fieldStrength = Mathf.Lerp(fieldStrength, 0.0f, exposure);
                if (fieldStrength > 0.01f) m_SkinRenderer.AddParticle(position, fieldStrength);

                bool contained = m_Brain[i] || m_Type[i] == Ep3BlobParticleType.Root || m_Type[i] == Ep3BlobParticleType.Core;
                m_CoreField[i] = Mathf.Lerp(m_CoreField[i], contained ? 1.0f : 0.0f, coreLerp);
                if (m_DeathTime[i] >= 0) continue;
                float adjusted = m_CoreField[i] * 0.75f;
                if (m_Brain[i])
                {
                    adjusted = Mathf.Lerp(0.7f * adjusted, 1.0f, exposure);
                    const float speed = 0.7f;
                    float offset1 = 1 + Mathf.Sin((i + m_Time) * 17.1f * Mathf.PI * speed);
                    float offset2 = 1 + Mathf.Sin((i + m_Time) * 11.8f * Mathf.PI * speed);
                    float offset3 = 1 + Mathf.Sin((i + m_Time) * 6.90f * Mathf.PI * speed);
                    adjusted = Mathf.Clamp01(adjusted + 0.14f * exposure * offset1 * offset2 * offset3);
                }
                if (adjusted > 0.075f) m_BrainRenderer.AddParticle(position, adjusted * radius * BRAIN_RADIUS_SCALE);
            }
            BuildArmMesh(melt);
            Vector3 glow = m_Dead && melt >= 1 ? Vector3.zero : ComputeBrainGlow() * (1.0f - melt);
            BrainGlow = glow.magnitude;
            MaxBrainGlow = Mathf.Max(MaxBrainGlow, BrainGlow);
            if (m_BrainMaterial != null && m_BrainMaterial.HasProperty("_PulseColor"))
                m_BrainMaterial.SetColor("_PulseColor", new Color(glow.x, glow.y, glow.z, 1));
            if (m_SkinMaterial != null && m_SkinMaterial.HasProperty("_BlobThickness"))
            {
                Vector3 size = SourceUnits.ToSource(BoundsMeters.size);
                m_SkinMaterial.SetFloat("_BlobThickness", Mathf.Min(size.x, Mathf.Min(size.y, size.z)));
            }
        }
    }
}
