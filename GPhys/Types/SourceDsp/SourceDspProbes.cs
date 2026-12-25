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
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.SourceDsp
{
    internal sealed class DspRoomProbe
    {
        public Vector3 Position;
        public Vector3 TraceOrigin;

        public bool SkyAbove;
        public int Width;
        public int Length;
        public int Height;
        public float Reflectivity;
        public float Diffusion;

        public readonly float[] SurfaceRefl = new float[6];

        public bool Valid;
    }

    internal class SourceDspProbes : Singleton<SourceDspProbes>
    {
        internal const int DasCWalls = 20;
        internal const float DasRoomTraceLenInches = 400.0f * 12.0f;

        internal const int IvecDiagUp = 8;
        internal const int IvecUp = 18;
        internal const int IvecDown = 19;

        private const float DasReflectivityNorm = 0.5f;
        private const float DasReflectivitySky = 0.0f;

        private const int DasDoorHeight = 112;
        private const int DasWallHeight = 128;
        private const int DasLowCeiling = 108;

        private const int DasMaxZTraceLength = 72;

        private const float DasSkyRiseInches = 200.0f * 12.0f;

        private const float ProbeSpacing = 4f;
        private const float BatchInterval = 0.04f;
        private const int TracesPerBatch = 3;
        internal static float EyeHeight = 1.6f;

        internal static bool ComputeDiffusion = false;

        internal static Func<Collider, float> SurfaceReflectivity;

        private static readonly Vector3[] TraceVectors = new Vector3[DasCWalls];

        private static int _traceMask;
        private static readonly RaycastHit[] HitBuffer = new RaycastHit[32];

        private readonly Dictionary<Vector3Int, DspRoomProbe> _cache = new Dictionary<Vector3Int, DspRoomProbe>();
        private IEnumerator _steps;
        private Vector3 _anchor;
        private Vector3 _previous;
        private float _previousTime;
        private float _nextBatch;
        private bool _started;
        private bool _retryWhenSlow;
        internal int ProbeCount => _cache.Count;
        internal bool Measuring => _steps != null;
        internal float Spacing { get; private set; } = ProbeSpacing;

        private readonly int[] _wallSpans = new int[4];
        private readonly int[] _dist = new int[DasCWalls];
        private readonly float[] _reflect = new float[DasCWalls];
        private readonly float[] _skyhits = new float[DasCWalls];
        private readonly Vector3[] _hit = new Vector3[DasCWalls];
        private readonly float[] _reflWalls = new float[6];

        private Vector3 _vplayer;
        private Vector3 _vplayerEyes;
        private int _lowCeiling;

        static SourceDspProbes()
        {
            BuildTraceVectors();
        }

        private static void BuildTraceVectors()
        {
            float vl = DasRoomTraceLenInches * DspMath.SourceToUnity;
            float vlu = vl * 0.52f;
            float vlu2 = vl * 0.48f;

            TraceVectors[0] = new Vector3(vl, 0f, 0f);
            TraceVectors[1] = new Vector3(-vl, 0f, 0f);

            TraceVectors[2] = new Vector3(0f, 0f, vl);
            TraceVectors[3] = new Vector3(0f, 0f, -vl);

            TraceVectors[4] = new Vector3(-vlu, 0f, vlu2);
            TraceVectors[5] = new Vector3(vlu, 0f, -vlu2);

            TraceVectors[6] = new Vector3(vlu, 0f, vlu2);
            TraceVectors[7] = new Vector3(-vlu, 0f, -vlu2);

            TraceVectors[8] = new Vector3(vlu, vlu / 2.0f, vlu2);
            TraceVectors[9] = new Vector3(vlu, vlu, vlu2);
            TraceVectors[10] = new Vector3(vlu / 2.0f, vlu, vlu2 / 2.0f);

            TraceVectors[11] = new Vector3(-vlu, vlu / 2.0f, -vlu2);
            TraceVectors[12] = new Vector3(-vlu, vlu, -vlu2);
            TraceVectors[13] = new Vector3(-vlu / 2.0f, vlu, -vlu2 / 2.0f);

            TraceVectors[14] = new Vector3(-vlu, vlu, 0f);
            TraceVectors[15] = new Vector3(0f, vlu, vlu / 2.0f);

            TraceVectors[16] = new Vector3(0f, vlu, -vlu);
            TraceVectors[17] = new Vector3(vlu / 2.0f, vlu, 0f);

            TraceVectors[18] = new Vector3(0f, vl, 0f);
            TraceVectors[19] = new Vector3(0f, -vl, 0f);
        }

        private static int TraceMask
        {
            get
            {
                if (_traceMask == 0)
                    _traceMask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

                return _traceMask;
            }
        }

        internal void Rebuild()
        {
            _cache.Clear();
            _steps = null;
            _started = false;
            _retryWhenSlow = false;
            _nextBatch = 0f;
        }

        internal static float DistanceForSpeed(float speed) =>
            ProbeSpacing + Mathf.Clamp(speed - 3f, 0f, 32f) * 0.75f;

        internal DspRoomProbe Poll(Vector3 ears, float now)
        {
            if (now < _nextBatch) return null;
            _nextBatch = now + BatchInterval;

            float speed = _started ? (ears - _previous).magnitude / Mathf.Max(now - _previousTime, 0.001f) : 0f;
            _previous = ears;
            _previousTime = now;
            Spacing = DistanceForSpeed(speed);

            if (_steps == null)
            {
                if (_started && (ears - _anchor).sqrMagnitude < Spacing * Spacing &&
                    !(_retryWhenSlow && speed < 3f))
                    return null;

                _started = true;
                _anchor = ears;
                _retryWhenSlow = speed >= 3f;
                var key = Vector3Int.FloorToInt(ears / ProbeSpacing);
                if (_cache.TryGetValue(key, out var cached) &&
                    (cached.Position + Vector3.up * EyeHeight - ears).sqrMagnitude < ProbeSpacing * ProbeSpacing)
                {
                    _retryWhenSlow = false;
                    return cached;
                }

                _steps = MeasureRoomSteps(ears - Vector3.up * EyeHeight);
            }

            for (int i = 0; i < TracesPerBatch; i++)
            {
                if (_steps.MoveNext()) continue;
                _steps = null;
                if (_measured == null || !_measured.Valid)
                {
                    _retryWhenSlow |= speed >= 3f;
                    return null;
                }

                _retryWhenSlow = false;
                if (_cache.Count >= 512) _cache.Clear();
                _cache[Vector3Int.FloorToInt(_anchor / ProbeSpacing)] = _measured;
                return _measured;
            }
            return null;
        }

        private static bool Trace(Vector3 start, Vector3 dir, float length, out RaycastHit hit)
        {
            hit = default;

            if (length <= 0f)
                return false;

            if (!Physics.Raycast(start, dir, out hit, length, TraceMask, QueryTriggerInteraction.Ignore))
                return false;
            if (hit.distance > 0f && hit.collider.attachedRigidbody == null)
                return true;

            int count = Physics.RaycastNonAlloc(start, dir, HitBuffer, length, TraceMask, QueryTriggerInteraction.Ignore);
            float bestWorld = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = HitBuffer[i];
                if (candidate.distance <= 0f || candidate.distance >= bestWorld)
                    continue;

                Collider collider = candidate.collider;
                if (collider == null) continue;
                if (collider.attachedRigidbody == null)
                {
                    hit = candidate;
                    bestWorld = candidate.distance;
                }
                else if (bestWorld == float.MaxValue && (hit.distance <= 0f || candidate.distance < hit.distance))
                    hit = candidate;
            }

            return hit.distance > 0f;
        }

        private static bool HitSky(bool didHit, RaycastHit hit, Vector3 start, Vector3 end)
        {
            if (didHit)
            {
                Collider c = hit.collider;

                if (c != null)
                {
                    string n = c.gameObject.name;

                    if (!string.IsNullOrEmpty(n) && (n.IndexOf("skybox", StringComparison.OrdinalIgnoreCase) >= 0
                                                  || n.IndexOf("toolsskybox", StringComparison.OrdinalIgnoreCase) >= 0))
                        return true;
                }

                return false;
            }

            float dy = (end.y - start.y) * DspMath.UnityToSource;

            return dy > DasSkyRiseInches;
        }

        private static bool ScanningForHeight(int iwall) => iwall >= IvecDiagUp;
        private static bool ScanningForWidth(int iwall) => iwall < IvecDiagUp;
        private static bool ScanningForFloor(int iwall) => iwall == IvecDown;

        private void SetTraceHeight(Vector3 upEnd, Vector3 downEnd)
        {
            int zup = (int)Mathf.Abs((upEnd.y - _vplayer.y) * DspMath.UnityToSource);
            int zdown = (int)Mathf.Abs((downEnd.y - _vplayer.y) * DspMath.UnityToSource);

            int h = zup + zdown;

            float floorY = Mathf.Min(downEnd.y, _vplayer.y);

            Vector3 v = _vplayer;

            if (h > DasLowCeiling && h <= DasWallHeight)
            {
                if (h > DasDoorHeight)
                    v.y = floorY + (DasDoorHeight + 1) * DspMath.SourceToUnity;
                else
                    v.y = floorY + (h - 1) * DspMath.SourceToUnity;
            }
            else if (h > DasWallHeight)
            {
                v.y = floorY + (DasWallHeight + 1) * DspMath.SourceToUnity;
            }
            else
            {
                v.y = floorY + (h - 1) * DspMath.SourceToUnity;
                _lowCeiling = h;
            }

            _vplayer = v;
        }

        internal DspRoomProbe MeasureRoom(Vector3 groundPosition)
        {
            IEnumerator steps = MeasureRoomSteps(groundPosition);

            while (steps.MoveNext())
            {
            }

            return _measured;
        }

        private DspRoomProbe _measured;

        private IEnumerator MeasureRoomSteps(Vector3 groundPosition)
        {
            _measured = null;

            Array.Clear(_dist, 0, _dist.Length);
            Array.Clear(_reflect, 0, _reflect.Length);
            Array.Clear(_skyhits, 0, _skyhits.Length);
            Array.Clear(_reflWalls, 0, _reflWalls.Length);

            _lowCeiling = 0;

            _vplayerEyes = groundPosition + Vector3.up * EyeHeight;
            _vplayer = _vplayerEyes;

            Vector3 downDir = TraceVectors[IvecDown];
            float downLen = downDir.magnitude;

            bool downHit = Trace(_vplayer, downDir / downLen, downLen, out RaycastHit trD);

            yield return null;

            Vector3 downEnd = downHit ? trD.point : _vplayer + downDir;

            if (downHit && Mathf.Abs((downEnd.y - _vplayer.y) * DspMath.UnityToSource) > DasMaxZTraceLength)
                yield break;

            Vector3 upDir = TraceVectors[IvecUp];
            float upLen = upDir.magnitude;

            bool upHit = Trace(_vplayer, upDir / upLen, upLen, out RaycastHit trU);

            yield return null;

            Vector3 upEnd = upHit ? trU.point : _vplayer + upDir;

            if (downHit)
                SetTraceHeight(upEnd, downEnd);

            for (int iwall = 0; iwall < DasCWalls; iwall++)
            {
                Vector3 vdir = TraceVectors[iwall];
                float len = vdir.magnitude;
                Vector3 dir = vdir / len;

                Vector3 start = ScanningForHeight(iwall) ? _vplayerEyes : _vplayer;
                Vector3 end = start + vdir;

                bool hitSolid = Trace(start, dir, len, out RaycastHit tr);

                yield return null;

                float dist = DasRoomTraceLenInches;
                float reflectivity = DasReflectivitySky;
                Vector3 hitPoint = end;

                bool bskyhit = HitSky(hitSolid, tr, start, end);

                if (bskyhit && ScanningForWidth(iwall))
                {
                    dist = 1.0f;
                }

                if (hitSolid && !bskyhit)
                {
                    reflectivity = SurfaceReflectivity != null
                        ? SurfaceReflectivity(tr.collider)
                        : DasReflectivityNorm;

                    hitPoint = tr.point;
                    dist = (tr.point - start).magnitude * DspMath.UnityToSource;

                    if (ScanningForHeight(iwall) && !ScanningForFloor(iwall))
                    {
                        float len2 = DasRoomTraceLenInches * DspMath.SourceToUnity;

                        if (Trace(hitPoint, Vector3.down, len2, out RaycastHit tr2))
                            dist = (tr2.point - hitPoint).magnitude * DspMath.UnityToSource;

                        yield return null;
                    }
                }

                _dist[iwall] = (int)dist;
                _reflect[iwall] = Mathf.Clamp01(reflectivity);
                _skyhits[iwall] = bskyhit ? 0.1f : 0.0f;
                _hit[iwall] = hitPoint;
            }

            _measured = CalcRoomProps(groundPosition);
        }

        private DspRoomProbe CalcRoomProps(Vector3 groundPosition)
        {
            bool bDiagHitSky = false;

            for (int i = IvecDiagUp; i < IvecUp; i++)
            {
                if (_skyhits[i] > 0.0f)
                    bDiagHitSky = true;
            }

            if (bDiagHitSky && !(_skyhits[IvecUp] > 0.0f))
                return null;

            int[] dist = _wallSpans;

            for (int i = 0; i < IvecDiagUp; i += 2)
                dist[i / 2] = _dist[i] + _dist[i + 1];

            float area1 = dist[0] * dist[1];
            float area2 = dist[2] * dist[3];

            area1 = (int)area1 == 0 ? 1.0f : area1;
            area2 = (int)area2 == 0 ? 1.0f : area2;

            int j;

            if (DspMath.PercentDifference(area1, area2) > 0.25f)
            {
                j = area1 > area2 ? 0 : 2;
            }
            else
            {
                int k = 0;
                int dmax = 0;

                for (int i = 0; i < 4; i++)
                {
                    if (dist[i] > dmax)
                    {
                        dmax = dist[i];
                        k = i;
                    }
                }

                j = k > 1 ? 2 : 0;
            }

            int widthMax = Math.Min(dist[j], dist[j + 1]);
            int lengthMax = Math.Max(dist[j], dist[j + 1]);

            int heightMax = 0;

            for (int i = IvecDiagUp; i < IvecDown; i++)
            {
                if (_dist[i] > heightMax)
                    heightMax = _dist[i];
            }

            float refl = 0.0f;

            for (int k = 0, i = j * 2; i < 4 + (j * 2); i++, k++)
            {
                refl += _reflect[i];
                _reflWalls[k] = _reflect[i];
            }

            _reflWalls[4] = 0.0f;

            for (int i = IvecDiagUp; i < IvecDown; i++)
            {
                if (_reflect[i] == 0.0f)
                {
                    _reflWalls[4] = 0.0f;
                    break;
                }

                _reflWalls[4] = _reflect[i];
            }

            refl += _reflWalls[4];

            refl += _reflect[IvecDown];
            _reflWalls[5] = _reflect[IvecDown];

            float reflAvg = refl / 6.0f;

            bool bskyabove = false;

            for (int i = IvecDiagUp; i < IvecDown; i++)
            {
                if (_skyhits[i] > 0.0f)
                    bskyabove = true;
            }

            DspRoomProbe probe = new DspRoomProbe
            {
                Position = groundPosition,
                TraceOrigin = _vplayer,
                SkyAbove = bskyabove,
                Width = widthMax,
                Length = lengthMax,
                Height = heightMax,
                Reflectivity = reflAvg,
                Diffusion = ComputeDiffusion ? MeasureDiffusion(groundPosition, widthMax, lengthMax, heightMax) : 0.0f,
                Valid = true,
            };

            Array.Copy(_reflWalls, probe.SurfaceRefl, 6);

            return probe;
        }

        private static float MeasureDiffusion(Vector3 centre, int widthIn, int lengthIn, int heightIn)
        {
            float w = widthIn * DspMath.SourceToUnity;
            float l = lengthIn * DspMath.SourceToUnity;
            float h = heightIn * DspMath.SourceToUnity;

            if (w <= 0f || l <= 0f || h <= 0f)
                return 0f;

            Vector3 half = new Vector3(w * 0.5f, h * 0.5f, l * 0.5f);

            Collider[] found = Physics.OverlapBox(centre + Vector3.up * (h * 0.5f), half, Quaternion.identity,
                                                  TraceMask, QueryTriggerInteraction.Ignore);

            if (found == null || found.Length == 0)
                return 0f;

            float volume = 0f;

            for (int i = 0; i < found.Length; i++)
            {
                if (found[i] == null || found[i].attachedRigidbody == null)
                    continue;

                Vector3 size = found[i].bounds.size;
                volume += Mathf.Abs(size.x * size.y * size.z);
            }

            float roomVolume = w * l * h;

            return roomVolume > 0f ? Mathf.Clamp01(volume / roomVolume) : 0f;
        }
    }
}
