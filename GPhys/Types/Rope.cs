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

        public Material RopeMaterial;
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
            public Vector3 predicted;
        }

        private RopeNode[] _nodes;
        private float[] _nodeSpringDistsSqr;
        public float _ropeLength;
        public float _springLength;
        private float _springLengthSqr;
        private float _uvOffset;
        private bool _initialized;
        private bool _broken;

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
            SimulateAndRender(Time.deltaTime > 0f ? Time.deltaTime : (1f / 60f));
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

            if (Breakable && BreakImpulseThreshold > 0f && force.magnitude >= BreakImpulseThreshold)
                Break();
        }

        public bool Break()
        {
            if (_broken) return false;

            _broken = true;
            LockStartPoint = false;
            LockEndPoint = false;
            EndDetached = true;
            EndPoint = null;
            return true;
        }

        public void DetachPoint(int pointIndex)
        {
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
            Segments = Mathf.Clamp(Segments, 2, 256);
            SolverIterations = Mathf.Clamp(SolverIterations, 1, 32);
            Width = Mathf.Max(0.001f, Width);
            TextureScale = Mathf.Max(0.1f, TextureScale);
            Slack = Mathf.Max(0f, Slack);
            CollisionRadius = Mathf.Max(0f, CollisionRadius);
            Energy = Mathf.Clamp(Energy, 0.80f, 1.0f);

            EnsureLineRenderer();

            Vector3 a = GetStartWorld();
            Vector3 b = GetEndWorldFallback(a + Vector3.down * 2f);

            _ropeLength = Mathf.Max(0.01f, Vector3.Distance(a, b) + Slack);

            AllocateBuffersIfNeeded();
            ResetSpringLength(0.1f);
            RebuildNodes(a, b, InitialHang);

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

            if (_nodeSpringDistsSqr == null || _nodeSpringDistsSqr.Length != Segments)
                _nodeSpringDistsSqr = new float[Segments];
        }

        private void ResetSpringLength(float springDist)
        {
            _springLength = Mathf.Max(springDist, 0f);
            _springLengthSqr = _springLength * _springLength;

            if (Segments <= 0) return;

            float eachSqr = _springLengthSqr / Segments;
            for (int i = 0; i < Segments; i++)
                _nodeSpringDistsSqr[i] = eachSqr;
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
                _nodes[i].predicted = p;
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

        private void SimulateAndRender(float dt)
        {
            if (_nodes == null || _nodes.Length < 2) return;

            EndpointsChanged(false);

            if (SimulateRope)
                Simulate(dt);

            Render();
        }

        private void Simulate(float dt)
        {
            Segments = Mathf.Clamp(Segments, 2, 256);
            AllocateBuffersIfNeeded();

            if (_nodes == null || _nodes.Length < 2 || _nodeSpringDistsSqr == null || _nodeSpringDistsSqr.Length != Segments)
                return;

            dt = Mathf.Clamp(dt, 1f / 240f, 1f / 20f);

            Vector3 gravity = Physics.gravity * GravityScale;
            Vector3 wind = EnableWindForces ? Wind : Vector3.zero;

            int last = _nodes.Length - 1;

            for (int i = 0; i < _nodes.Length; i++)
            {
                bool locked = (i == 0 && LockStartPoint) || (i == last && LockEndPoint);
                if (locked) continue;

                Vector3 p = _nodes[i].pos;
                Vector3 v = (_nodes[i].pos - _nodes[i].prevPos) * Energy;
                Vector3 a = gravity + wind;

                _nodes[i].predicted = p + v + a * (dt * dt);
                _nodes[i].prevPos = p;
                _nodes[i].pos = _nodes[i].predicted;
            }

            ApplyEndpointLocks();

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
                    float springDistSqr = _springLengthSqr > 0f ? (_springLengthSqr / Segments) : _nodeSpringDistsSqr[i];

                    if (distSqr > springDistSqr && distSqr > 1e-10f)
                    {
                        float dist = Mathf.Sqrt(distSqr);
                        float target = _springLength > 0f ? (_springLength / Segments) : Mathf.Sqrt(_nodeSpringDistsSqr[i]);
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

                ApplyEndpointLocks();

                if (Collide)
                    ApplyCollisions();
            }

            if (LockStartDirection) ApplyStartDirectionConstraint();
            if (LockEndDirection) ApplyEndDirectionConstraint();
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
            for (int i = 1; i < _nodes.Length - 1; i++)
            {
                Vector3 p = _nodes[i].pos;
                if (Physics.SphereCast(
                        p + Vector3.up * 0.001f,
                        CollisionRadius,
                        Vector3.down,
                        out RaycastHit hit,
                        0.002f,
                        CollisionMask,
                        QueryTriggerInteraction.Ignore))
                {
                    _nodes[i].pos = hit.point + hit.normal * CollisionRadius;
                }
            }
        }

        private void Render()
        {
            if (_line == null) return;

            if (_line.sharedMaterial == null && RopeMaterial != null)
                _line.sharedMaterial = RopeMaterial;

            _line.positionCount = _nodes.Length;
            _line.widthMultiplier = Width;

            for (int i = 0; i < _nodes.Length; i++)
                _line.SetPosition(i, _nodes[i].pos);

            if (_line.sharedMaterial != null)
            {
                float visualLen = 0f;
                for (int i = 1; i < _nodes.Length; i++)
                    visualLen += Vector3.Distance(_nodes[i - 1].pos, _nodes[i].pos);

                float xScale = TileTextureByLength
                    ? Mathf.Max(0.001f, visualLen / TextureScale)
                    : Mathf.Max(0.001f, TextureScale);

                _uvOffset += ScrollSpeed * Time.deltaTime;

                _line.textureMode = LineTextureMode.Tile;
                _line.material.mainTextureScale = new Vector2(xScale, 1f);
                _line.material.mainTextureOffset = new Vector2(_uvOffset, 0f);
            }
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