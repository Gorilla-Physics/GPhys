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

namespace GPhys.Types
{
    public sealed class Rope : MonoBehaviour
    {
        public Transform StartPoint;
        public Transform EndPoint;
        public bool EndDetached;

        public Vector3 StartLocalOffset = Vector3.zero;
        public Vector3 EndLocalOffset = Vector3.zero;

        public int Segments = 20;
        public float Slack = 0.0f;
        public float Width = 0.025f;
        public float TextureScale = 4.0f;
        public bool InitialHang = true;
        public bool ResizeToEndpointDistance = false;

        public int SolverIterations = 3;     
        public float Energy = 0.98f;         
        public float GravityScale = 1.0f;
        public bool SimulateRope = true;
        public bool Collide = false;
        public LayerMask CollisionMask = ~0;
        public float CollisionRadius = 0.01f;
        public bool EnableWindForces = true;
        public Vector3 Wind = Vector3.zero;

        internal bool UseBaseMap;
        public Material RopeMaterial;

        // hl2 map cables. they get little gusts, hang settled from the start and only bump into the world.
        internal bool Gusts, StartSettled;
        internal float GustForce, GustRange;
        internal Transform CollisionRoot;
        internal int Smoothing;
        internal float TextureRepeats;
        public bool TileTextureByLength = true;
        public float ScrollSpeed = 0f;

        public bool Breakable = false;
        public float BreakImpulseThreshold = 0f;

        public bool LockStartPoint = true;
        public bool LockEndPoint = true;
        public bool LockStartDirection = false;
        public bool LockEndDirection = false;

        public float RopeLength => _ropeLength;
        public bool IsBroken => _broken;

        private struct RopeNode
        {
            public Vector3 pos;
            public Vector3 prevPos;
            public Vector3 drawn;
            public bool touching;
        }

        private const float TimeStep = 1f / 50f, SettleSeconds = 20f, CalmDistance = .0002f;
        private const int MaxSteps = 5, CalmSteps = 10;

        private RopeNode[] _nodes;
        public float _ropeLength;
        public float _springLength;
        private float _uvOffset;
        private bool _initialized;
        private bool _broken;
        private float _pending, _gustTime, _gustLife, _nextGust;
        private Vector3 _gust, _gustNow;
        private int _calmSteps;
        private bool _resting;

        private LineRenderer _line;
        private Vector3 _cachedStartPos;
        private Vector3 _cachedEndPos;
        private bool _hadValidStart;
        private bool _hadValidEnd;

        private void Awake()
        {
            EnsureLineRenderer();
            Init();
        }

        private void OnEnable()
        {
            if (!_initialized)
            {
                EnsureLineRenderer();
                Init();
            }
        }

        private void Update()
        {
            if (!_initialized) Init();
            Advance(Time.deltaTime);
        }

        public void InputSetScrollSpeed(float speed)
        {
            ScrollSpeed = speed;
        }

        public void InputSetForce(Vector3 force)
        {
            if (!_initialized || _nodes == null || _nodes.Length == 0) return;

            float dt = Time.deltaTime > 0f ? Time.deltaTime : (1f / 60f);
            Vector3 impulse = force * Mathf.Max(0.0001f, dt);

            for (int i = 0; i < _nodes.Length; i++)
            {
                if ((i == 0 && LockStartPoint) || (i == _nodes.Length - 1 && LockEndPoint))
                    continue;

                _nodes[i].pos += impulse;
            }
            Wake();

            if (Breakable && BreakImpulseThreshold > 0f && force.magnitude >= BreakImpulseThreshold)
                Break();
        }

        public bool Break()
        {
            if (_broken) return false;

            _broken = true;
            Wake();
            LockStartPoint = false;
            LockEndPoint = false;
            EndDetached = true;
            EndPoint = null;
            return true;
        }

        public void DetachPoint(int pointIndex)
        {
            Wake();
            if (pointIndex == 0)
            {
                LockStartPoint = false;
            }
            else if (pointIndex == 1)
            {
                LockEndPoint = false;
                EndDetached = true;
            }
        }

        public void EnableCollision()
        {
            Collide = true;
            Wake();
        }

        public void EnableWind(bool enable)
        {
            EnableWindForces = enable;
        }

        public bool SetupHangDistance(float hangDistance)
        {
            if (StartPoint == null || (EndPoint == null && !EndDetached)) return false;

            Vector3 a = GetStartWorld();
            Vector3 b = GetEndWorldFallback(a + Vector3.down * Mathf.Max(0.1f, _ropeLength));

            float straight = Vector3.Distance(a, b);
            Wake();
            _ropeLength = Mathf.Max(straight, straight + Mathf.Max(0f, hangDistance));
            Slack = Mathf.Max(0f, _ropeLength - straight);

            ResetSpringLength(_ropeLength);
            RebuildNodes(a, b, InitialHang);
            return true;
        }

        public static void ShakeRopes(Rope[] ropes, Vector3 center, float radius, float magnitude)
        {
            if (ropes == null) return;
            float r2 = radius * radius;

            for (int i = 0; i < ropes.Length; i++)
            {
                Rope rope = ropes[i];
                if (rope == null || !rope._initialized || rope._nodes == null) continue;
                rope.Wake();

                for (int n = 0; n < rope._nodes.Length; n++)
                {
                    Vector3 d = rope._nodes[n].pos - center;
                    float ds = d.sqrMagnitude;
                    if (ds > r2) continue;

                    float atten = 1f - Mathf.Clamp01(Mathf.Sqrt(ds) / Mathf.Max(0.0001f, radius));
                    Vector3 dir = ds > 1e-6f ? d.normalized : Vector3.up;
                    rope._nodes[n].pos += dir * (magnitude * atten * 0.05f);
                }
            }
        }

        private void EnsureLineRenderer()
        {
            _line = GetComponent<LineRenderer>();
            if (_line == null) _line = gameObject.AddComponent<LineRenderer>();

            _line.useWorldSpace = true;
            _line.alignment = LineAlignment.View;
            _line.numCapVertices = 2;
            _line.numCornerVertices = 2;
            _line.textureMode = LineTextureMode.Tile;
            _line.widthMultiplier = Mathf.Max(0.001f, Width);

            if (RopeMaterial != null)
                _line.sharedMaterial = RopeMaterial;
        }

        private void Init()
        {
            Segments = Mathf.Clamp(Segments, 1, 256);
            SolverIterations = Mathf.Clamp(SolverIterations, 1, 32);
            Width = Mathf.Max(0.001f, Width);
            TextureScale = Mathf.Max(0.1f, TextureScale);
            CollisionRadius = Mathf.Max(0f, CollisionRadius);
            Energy = Mathf.Clamp(Energy, 0.80f, 1.0f);

            EnsureLineRenderer();

            Vector3 a = GetStartWorld();
            Vector3 b = GetEndWorldFallback(a + Vector3.down * 2f);

            _ropeLength = Mathf.Max(0.01f, Vector3.Distance(a, b) + Slack);

            AllocateBuffersIfNeeded();
            ResetSpringLength(_ropeLength);
            RebuildNodes(a, b, InitialHang && !StartSettled);
            _nextGust = Random.Range(1f, 3f);
            if (StartSettled && InitialHang) Settle(SettleSeconds);

            _cachedStartPos = a;
            _cachedEndPos = b;
            _hadValidStart = StartPoint != null;
            _hadValidEnd = EndPoint != null || EndDetached;

            _initialized = true;
        }

        private void AllocateBuffersIfNeeded()
        {
            int nodeCount = Segments + 1;
            if (_nodes == null || _nodes.Length != nodeCount)
                _nodes = new RopeNode[nodeCount];
        }

        private void ResetSpringLength(float springDist)
        {
            _springLength = Mathf.Max(springDist, 0f);
        }

        private void RebuildNodes(Vector3 a, Vector3 b, bool hang)
        {
            AllocateBuffersIfNeeded();

            int n = _nodes.Length;
            Vector3 delta = b - a;
            float length = delta.magnitude;
            Vector3 dir = length > 1e-6f ? (delta / length) : Vector3.right;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / (n - 1);
                Vector3 p = a + dir * (length * t);

                if (hang)
                {
                    float sag = Mathf.Sin(t * Mathf.PI) * Slack;
                    p += Vector3.down * sag;
                }

                _nodes[i].pos = p;
                _nodes[i].prevPos = p;
                _nodes[i].drawn = p;
            }
        }

        private void EndpointsChanged(bool forceRebuild)
        {
            Vector3 a = GetStartWorld();
            Vector3 b = GetEndWorldFallback(_nodes != null && _nodes.Length > 0 ? _nodes[_nodes.Length - 1].pos : a);

            bool validStart = StartPoint != null;
            bool validEnd = EndPoint != null || EndDetached;

            bool moved = (a - _cachedStartPos).sqrMagnitude > 1e-8f || (b - _cachedEndPos).sqrMagnitude > 1e-8f;
            bool validityChanged = validStart != _hadValidStart || validEnd != _hadValidEnd;

            if (forceRebuild || moved || validityChanged)
            {
                Wake();
                if (ResizeToEndpointDistance && validStart && validEnd)
                {
                    float len = Vector3.Distance(a, b) + Slack;
                    if (!Mathf.Approximately(len, _ropeLength))
                    {
                        _ropeLength = len;
                        ResetSpringLength(_ropeLength);
                    }
                }

                if (forceRebuild)
                    RebuildNodes(a, b, InitialHang);

                _cachedStartPos = a;
                _cachedEndPos = b;
                _hadValidStart = validStart;
                _hadValidEnd = validEnd;
            }
        }

        // the solver only ever sees 1/50 s. feeding it raw frame times pumped energy in on every hitch and ropes never calmed down.
        internal void Advance(float dt)
        {
            if (_nodes == null || _nodes.Length < 2) return;

            EndpointsChanged(false);
            UpdateGust(dt);

            if (SimulateRope && !_resting && dt > 0f)
            {
                _pending = Mathf.Min(_pending + dt, MaxSteps * TimeStep);
                while (_pending >= TimeStep)
                {
                    _pending -= TimeStep;
                    Step();
                }
            }

            Render();
        }

        private void UpdateGust(float dt)
        {
            if (!Gusts || !EnableWindForces) return;
            _gustTime += dt;
            _nextGust -= dt;
            if (_nextGust <= 0f)
            {
                _gustTime = 0f;
                _gustLife = Random.Range(2f, 3f);
                _nextGust = Random.Range(3f, 4f);
                var viewer = Camera.main;
                bool near = viewer && (viewer.transform.position - (_nodes[0].pos + _nodes[_nodes.Length - 1].pos) * .5f).sqrMagnitude <
                    Mathf.Pow(GustRange + _ropeLength * .5f, 2f);
                _gust = near ? Random.onUnitSphere * (GustForce * Random.Range(-1f, 1f)) : Vector3.zero;
            }
            _gustNow = _gustTime < _gustLife ? _gust * (1f - Mathf.Cos(_gustTime / _gustLife * Mathf.PI)) : Vector3.zero;
            if (_gustNow != Vector3.zero) Wake();
        }

        private void Wake()
        {
            _resting = false;
            _calmSteps = 0;
        }

        // lets it sag before anybody sees it. valve stops after five seconds, long loose ones still bounce by then.
        private void Settle(float seconds)
        {
            for (int i = Mathf.RoundToInt(seconds / TimeStep); i > 0 && !_resting; i--) Step();
            foreach (ref var node in System.MemoryExtensions.AsSpan(_nodes)) node.prevPos = node.pos;
        }

        private void Step()
        {
            Vector3 gravity = Physics.gravity * GravityScale;
            Vector3 wind = EnableWindForces ? Wind + _gustNow : Vector3.zero;

            int last = _nodes.Length - 1;

            for (int i = 0; i < _nodes.Length; i++)
            {
                bool locked = (i == 0 && LockStartPoint) || (i == last && LockEndPoint);
                if (locked)
                {
                    _nodes[i].prevPos = _nodes[i].pos;
                    continue;
                }

                Vector3 p = _nodes[i].pos;
                Vector3 a = _nodes[i].touching ? gravity : gravity + wind;
                _nodes[i].pos = p + (p - _nodes[i].prevPos) * Energy + a * (TimeStep * TimeStep);
                _nodes[i].prevPos = p;
                _nodes[i].touching = false;
            }

            ApplyEndpointLocks();

            // squared after the split, not before. the other way round pieces stretched to three times their length and then snapped back.
            float target = _springLength / Segments;
            for (int iter = 0; iter < SolverIterations; iter++)
            {
                for (int i = 0; i < Segments; i++)
                {
                    int i1 = i;
                    int i2 = i + 1;

                    Vector3 p1 = _nodes[i1].pos;
                    Vector3 p2 = _nodes[i2].pos;
                    Vector3 vTo = p1 - p2;

                    float distSqr = vTo.sqrMagnitude;

                    if (distSqr > target * target && distSqr > 1e-10f)
                    {
                        float dist = Mathf.Sqrt(distSqr);
                        float correctionScale = 1f - (target / dist);
                        Vector3 correction = vTo * correctionScale;

                        bool lock1 = (i1 == 0 && LockStartPoint) || (i1 == last && LockEndPoint);
                        bool lock2 = (i2 == 0 && LockStartPoint) || (i2 == last && LockEndPoint);

                        if (!lock1 && !lock2)
                        {
                            _nodes[i1].pos -= correction * 0.5f;
                            _nodes[i2].pos += correction * 0.5f;
                        }
                        else if (lock1 && !lock2)
                        {
                            _nodes[i2].pos += correction;
                        }
                        else if (!lock1 && lock2)
                        {
                            _nodes[i1].pos -= correction;
                        }
                    }
                }

                if (Collide)
                    ApplyCollisions();

                ApplyEndpointLocks();
            }

            if (LockStartDirection) ApplyStartDirectionConstraint();
            if (LockEndDirection) ApplyEndDirectionConstraint();

            float moved = 0f;
            for (int i = 0; i < _nodes.Length; i++)
                moved = Mathf.Max(moved, (_nodes[i].pos - _nodes[i].prevPos).sqrMagnitude);
            _calmSteps = moved < CalmDistance * CalmDistance ? _calmSteps + 1 : 0;
            _resting = _calmSteps >= CalmSteps;
        }

        private void ApplyEndpointLocks()
        {
            int last = _nodes.Length - 1;

            if (LockStartPoint && StartPoint != null)
                _nodes[0].pos = GetStartWorld();

            if (LockEndPoint && EndPoint != null)
                _nodes[last].pos = GetEndWorld();
        }

        private void ApplyStartDirectionConstraint()
        {
            if (_nodes.Length < 2 || StartPoint == null) return;
            Vector3 anchor = GetStartWorld();
            Vector3 forward = StartPoint.forward;
            float segLen = _springLength > 0f ? (_springLength / Segments) : Vector3.Distance(_nodes[0].pos, _nodes[1].pos);
            _nodes[1].pos = anchor + forward.normalized * segLen;
        }

        private void ApplyEndDirectionConstraint()
        {
            if (_nodes.Length < 2 || EndPoint == null) return;
            int last = _nodes.Length - 1;
            Vector3 anchor = GetEndWorld();
            Vector3 backward = -EndPoint.forward;
            float segLen = _springLength > 0f ? (_springLength / Segments) : Vector3.Distance(_nodes[last].pos, _nodes[last - 1].pos);
            _nodes[last - 1].pos = anchor + backward.normalized * segLen;
        }

        private void ApplyCollisions()
        {
            const float friction = .3f, lift = 1.1f;
            const int tries = 10;
            for (int i = 0; i < _nodes.Length; i++)
            {
                int attempt = 0;
                for (; attempt < tries; attempt++)
                {
                    Vector3 from = _nodes[i].prevPos, delta = _nodes[i].pos - from;
                    float distance = delta.magnitude;
                    if (distance < 1e-5f || !Physics.SphereCast(from, CollisionRadius, delta / distance, out var hit, distance,
                        CollisionMask, QueryTriggerInteraction.Ignore)) break;
                    if (CollisionRoot && (hit.collider.attachedRigidbody || !hit.collider.transform.IsChildOf(CollisionRoot))) break;
                    _nodes[i].touching = true;
                    Vector3 pos = _nodes[i].pos - delta * friction;
                    _nodes[i].pos = pos + hit.normal * (CollisionRadius * lift - Vector3.Dot(pos - hit.point, hit.normal));
                }
                if (attempt == tries) _nodes[i].pos = _nodes[i].prevPos;
            }
        }

        private void Render()
        {
            if (_line == null) return;

            if (_line.sharedMaterial == null && RopeMaterial != null)
                _line.sharedMaterial = RopeMaterial;

            _line.widthMultiplier = Width;
            DrawNodes();

            if (_line.sharedMaterial != null)
            {
                // the rope's own length, not how stretched it looks right now. otherwise the texture crawls.
                float visualLen = _ropeLength;
                if (LockStartPoint && LockEndPoint)
                    visualLen = Mathf.Max(visualLen, Vector3.Distance(_nodes[0].pos, _nodes[_nodes.Length - 1].pos));

                float xScale = TextureRepeats > 0f ? TextureRepeats : TileTextureByLength
                    ? Mathf.Max(0.001f, visualLen / TextureScale)
                    : Mathf.Max(0.001f, TextureScale);

                _uvOffset += ScrollSpeed * Time.deltaTime;

                _line.textureMode = TextureRepeats > 0f ? LineTextureMode.Stretch : LineTextureMode.Tile;
                if (UseBaseMap)
                {
                    _line.sharedMaterial.SetTextureScale("_BaseMap", new Vector2(xScale, 1f));
                    _line.sharedMaterial.SetTextureOffset("_BaseMap", new Vector2(_uvOffset, 0f));
                }
                else
                {
                    _line.material.mainTextureScale = new Vector2(xScale, 1f);
                    _line.material.mainTextureOffset = new Vector2(_uvOffset, 0f);
                }
            }
        }

        private void DrawNodes()
        {
            int last = _nodes.Length - 1;
            float blend = _resting ? 1f : _pending / TimeStep;
            for (int i = 0; i <= last; i++)
                _nodes[i].drawn = Vector3.Lerp(_nodes[i].prevPos, _nodes[i].pos, blend);
            // the ends sit on whatever they're tied to this frame, not on the last step.
            if (LockStartPoint && StartPoint) _nodes[0].drawn = GetStartWorld();
            if (LockEndPoint && EndPoint) _nodes[last].drawn = GetEndWorld();

            int parts = Mathf.Max(0, Smoothing) + 1, at = 0;
            _line.positionCount = last * parts + 1;
            for (int i = 0; i < last; i++)
            {
                Vector3 a = _nodes[Mathf.Max(i - 1, 0)].drawn, b = _nodes[i].drawn, c = _nodes[i + 1].drawn, d = _nodes[Mathf.Min(i + 2, last)].drawn;
                _line.SetPosition(at++, b);
                for (int part = 1; part < parts; part++)
                {
                    float t = part / (float)parts;
                    _line.SetPosition(at++, .5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t)));
                }
            }
            _line.SetPosition(at, _nodes[last].drawn);
        }

        private Vector3 GetStartWorld()
        {
            if (StartPoint == null) return transform.position;
            return StartPoint.TransformPoint(StartLocalOffset);
        }

        private Vector3 GetEndWorld()
        {
            if (EndPoint == null) return transform.position;
            return EndPoint.TransformPoint(EndLocalOffset);
        }

        private Vector3 GetEndWorldFallback(Vector3 fallback)
        {
            if (EndDetached || EndPoint == null)
            {
                if (_nodes != null && _nodes.Length > 0)
                    return _nodes[_nodes.Length - 1].pos;
                return fallback;
            }

            return GetEndWorld();
        }
    }
}