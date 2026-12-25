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

namespace GPhys.Types.Objects
{
    [DisallowMultipleComponent]
    public sealed class Beam : MonoBehaviour
    {
        public struct BeamInfo_t
        {
            public enum BeamType
            {
                TE_BEAMPOINTS = 0,
                TE_SPRITE = 1,
                TE_BEAMDISK = 2,
                TE_BEAMCYLINDER = 3,
                TE_BEAMFOLLOW = 4,
                TE_BEAMRING = 5,
                TE_BEAMSPLINE = 6,
                TE_BEAMRINGPOINT = 7,
                TE_BEAMLASER = 8,
                TE_BEAMTESLA = 9,
                TE_BEAMENTPOINT = 10
            }

            public BeamType m_nType;

            // entities
            public Transform m_pStartEnt;
            public Transform m_pEndEnt;

            // points
            public Vector3 m_vecStart;
            public Vector3 m_vecEnd;

            public Material m_nModel;

            // settings
            public float m_flLife;
            public float m_flWidth;
            public float m_flEndWidth;
            public float m_flFadeLength;
            public float m_flAmplitude;
            public float m_flSpeed;
            public float m_flDamping;
            public float m_flPitch;
            public float m_flYaw;
            public float m_flRoll;
            public float m_flScale;
            public float m_flRotation;
            public float m_flRotationX;
            public float m_flRotationY;
            public float m_flRotationZ;

            // straight pieces for a beam that changes width. one big tapered quad bends its texture along the diagonal.
            public int m_nSegments;

            public Color m_Color;

            public BeamInfo_t(
                BeamType type,
                Transform startEnt,
                Transform endEnt,
                Vector3 start,
                Vector3 end,
                Material model,
                float life,
                float width,
                float endWidth,
                float fadeLength,
                float amplitude,
                float speed,
                float damping,
                float pitch,
                float yaw,
                float roll,
                float scale,
                float rotation,
                float rotationX,
                float rotationY,
                float rotationZ,
                Color color)
            {
                m_nType = type;
                m_pStartEnt = startEnt;
                m_pEndEnt = endEnt;
                m_vecStart = start;
                m_vecEnd = end;
                m_nModel = model;
                m_flLife = life;
                m_flWidth = width;
                m_flEndWidth = endWidth;
                m_flFadeLength = fadeLength;
                m_flAmplitude = amplitude;
                m_flSpeed = speed;
                m_flDamping = damping;
                m_flPitch = pitch;
                m_flYaw = yaw;
                m_flRoll = roll;
                m_flScale = scale;
                m_flRotation = rotation;
                m_flRotationX = rotationX;
                m_flRotationY = rotationY;
                m_flRotationZ = rotationZ;
                m_nSegments = 1;
                m_Color = color;
            }
        }

        public BeamInfo_t beamInfo;

        private bool _playOnEnable = true;
        private bool _useUnscaledTime = false;
        private bool _optimizeUpdates = true;
        private float _endpointEpsilonSqr = 0.000001f;

        private LineRenderer _lr;
        private Gradient _cachedGradient;
        private GradientColorKey[] _gradientColors;
        private GradientAlphaKey[] _gradientAlphas;

        private Vector3 _lastStart;
        private Vector3 _lastEnd;
        private float _spawnTime;
        private float _life;
        private float _invLife;
        private bool _active;
        private bool _initialized;

        private const int BasePositionCount = 2;
        private const int NoisySegments = 20;

        private const string MainTexture = "_Texture";
        private const string SpriteTexture = "_Sprite";
        private static readonly int MainTex_ST = Shader.PropertyToID("_Texture_ST");
        private static readonly int SpriteTex_ST = Shader.PropertyToID("_Sprite_ST");

        private void Awake()
        {
            EnsureRenderer();
            BuildGradientCache();
            _initialized = true;
        }

        private void OnEnable()
        {
            if (_playOnEnable)
            {
                Activate(beamInfo);
            }
        }

        private void OnDisable()
        {
            if (_lr != null)
            {
                _lr.enabled = false;
            }

            _active = false;
        }

        public void Activate(in BeamInfo_t info)
        {
            beamInfo = info;
            EnsureRenderer();
            ApplyStaticState();

            _life = Mathf.Max(0f, beamInfo.m_flLife);
            _invLife = _life > 0f ? 1f / _life : 0f;
            _spawnTime = GetNow();
            _active = true;
            _lr.enabled = true;

            ResolveEndpoints(out _lastStart, out _lastEnd);
            ForceGeometryRebuild(_lastStart, _lastEnd);
            ApplyColor(beamInfo.m_Color, 1f);
        }

        public void Stop(bool destroyGameObject = false)
        {
            _active = false;
            if (_lr != null) _lr.enabled = false;

            if (destroyGameObject)
            {
                Destroy(gameObject);
            }
        }

        private void Update()
        {
            if (beamInfo.m_nType != BeamInfo_t.BeamType.TE_BEAMENTPOINT) Tick();
        }

        private void LateUpdate()
        {
            if (beamInfo.m_nType == BeamInfo_t.BeamType.TE_BEAMENTPOINT) Tick();
        }

        private void Tick()
        {
            if (!_active || _lr == null) return;

            float now = GetNow();
            float age = now - _spawnTime;

            if (_life > 0f && age >= _life)
            {
                Stop();
                return;
            }

            ResolveEndpoints(out Vector3 start, out Vector3 end);

            bool dirtyEndpoints = !_optimizeUpdates
                                  || (start - _lastStart).sqrMagnitude > _endpointEpsilonSqr
                                  || (end - _lastEnd).sqrMagnitude > _endpointEpsilonSqr;

            if (dirtyEndpoints)
            {
                RebuildGeometry(start, end, age);
                _lastStart = start;
                _lastEnd = end;
            }
            else if (beamInfo.m_flAmplitude > 0f && beamInfo.m_nType == BeamInfo_t.BeamType.TE_BEAMSPLINE)
            {
                RebuildGeometry(start, end, age);
            }

            float alpha = 1f;
            if (beamInfo.m_flFadeLength > 0f && _life > 0f)
            {
                float fadeStart = Mathf.Max(0f, _life - beamInfo.m_flFadeLength);
                if (age > fadeStart)
                {
                    float fadeT = (age - fadeStart) / Mathf.Max(beamInfo.m_flFadeLength, 0.0001f);
                    alpha = 1f - Mathf.Clamp01(fadeT);
                }
            }

            ApplyColor(beamInfo.m_Color, alpha);
            if (beamInfo.m_nType != BeamInfo_t.BeamType.TE_BEAMENTPOINT ||
                beamInfo.m_flSpeed != 0f || beamInfo.m_flRotationX != 0f || beamInfo.m_flRotationY != 0f || beamInfo.m_flScale > 0f)
                AnimateTexture(age);
        }

        private void EnsureRenderer()
        {
            if (_lr == null)
            {
                _lr = GetComponent<LineRenderer>();
                if (_lr == null) _lr = gameObject.AddComponent<LineRenderer>();
            }

            _lr.useWorldSpace = true;
            _lr.alignment = LineAlignment.View;
            _lr.textureMode = LineTextureMode.Tile;
            _lr.numCornerVertices = 0;
            _lr.numCapVertices = 0;
            _lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _lr.receiveShadows = false;
            _lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            _lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            _lr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _lr.enabled = false;
        }

        private void BuildGradientCache()
        {
            _cachedGradient = new Gradient();
            _gradientColors = new GradientColorKey[2];
            _gradientAlphas = new GradientAlphaKey[2];
        }

        private void ApplyStaticState()
        {
            _lr.sharedMaterial = beamInfo.m_nModel;
            _lr.startWidth = Mathf.Max(0.0001f, beamInfo.m_flWidth * Mathf.Max(0.0001f, beamInfo.m_flScale <= 0f ? 1f : beamInfo.m_flScale));
            _lr.endWidth = Mathf.Max(0.0001f, beamInfo.m_flEndWidth * Mathf.Max(0.0001f, beamInfo.m_flScale <= 0f ? 1f : beamInfo.m_flScale));

            _lr.positionCount = BasePositionCount;
            _lr.loop = false;
        }

        private void ResolveEndpoints(out Vector3 start, out Vector3 end)
        {
            start = beamInfo.m_pStartEnt != null ? beamInfo.m_pStartEnt.position : beamInfo.m_vecStart;
            end = beamInfo.m_nType != BeamInfo_t.BeamType.TE_BEAMENTPOINT && beamInfo.m_pEndEnt != null ? beamInfo.m_pEndEnt.position : beamInfo.m_vecEnd;
        }

        private void ForceGeometryRebuild(in Vector3 start, in Vector3 end)
        {
            RebuildGeometry(start, end, 0f);
        }

        private void RebuildGeometry(in Vector3 start, in Vector3 end, float age)
        {
            switch (beamInfo.m_nType)
            {
                case BeamInfo_t.BeamType.TE_BEAMSPLINE:
                case BeamInfo_t.BeamType.TE_BEAMTESLA:
                    BuildNoisyLine(start, end, age);
                    break;

                case BeamInfo_t.BeamType.TE_BEAMRINGPOINT:
                case BeamInfo_t.BeamType.TE_BEAMRING:
                case BeamInfo_t.BeamType.TE_BEAMCYLINDER:
                case BeamInfo_t.BeamType.TE_BEAMDISK:
                    BuildRing(start, end);
                    break;

                case BeamInfo_t.BeamType.TE_BEAMFOLLOW:
                case BeamInfo_t.BeamType.TE_BEAMPOINTS:
                case BeamInfo_t.BeamType.TE_BEAMENTPOINT:
                case BeamInfo_t.BeamType.TE_BEAMLASER:
                default:
                    int pieces = Mathf.Max(1, beamInfo.m_nSegments);
                    _lr.positionCount = pieces + 1;
                    for (int i = 0; i <= pieces; i++) _lr.SetPosition(i, Vector3.Lerp(start, end, i / (float)pieces));
                    break;
            }
        }

        private void BuildNoisyLine(in Vector3 start, in Vector3 end, float age)
        {
            int count = NoisySegments + 1;
            if (_lr.positionCount != count) _lr.positionCount = count;

            Vector3 dir = end - start;
            float length = dir.magnitude;
            if (length <= 0.0001f)
            {
                _lr.SetPosition(0, start);
                for (int i = 1; i < count; i++) _lr.SetPosition(i, start);
                return;
            }

            dir /= length;

            Vector3 side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 0.0001f)
            {
                side = Vector3.Cross(dir, Vector3.right);
            }
            side.Normalize();

            Vector3 up = Vector3.Cross(side, dir).normalized;

            float amp = beamInfo.m_flAmplitude;
            float speed = beamInfo.m_flSpeed;
            float damping = Mathf.Clamp01(beamInfo.m_flDamping <= 0f ? 1f : beamInfo.m_flDamping);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)NoisySegments;
                Vector3 p = Vector3.LerpUnclamped(start, end, t);

                if (i != 0 && i != NoisySegments && amp > 0f)
                {
                    float phase = (t * 23.173f) + (age * speed);
                    float n1 = Mathf.Sin(phase);
                    float n2 = Mathf.Cos(phase * 1.6180339f);

                    float envelope = 1f - Mathf.Abs(t - 0.5f) * 2f;
                    envelope = Mathf.Pow(Mathf.Clamp01(envelope), damping);

                    Vector3 offset = (side * n1 + up * n2) * (amp * envelope);
                    p += offset;
                }

                _lr.SetPosition(i, p);
            }
        }

        private void BuildRing(in Vector3 start, in Vector3 end)
        {
            Vector3 center = start;
            float radius = Vector3.Distance(start, end);
            radius = Mathf.Max(0.01f, radius);

            const int ringSegments = 32;
            int count = ringSegments + 1;
            if (_lr.positionCount != count) _lr.positionCount = count;
            _lr.loop = false;

            float yaw = beamInfo.m_flYaw;
            float pitch = beamInfo.m_flPitch;
            float roll = beamInfo.m_flRoll;
            Quaternion rot = Quaternion.Euler(pitch, yaw, roll);

            float step = 360f / ringSegments;
            for (int i = 0; i <= ringSegments; i++)
            {
                float a = Mathf.Deg2Rad * (i * step + beamInfo.m_flRotation);
                Vector3 p = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                p = rot * p + center;
                _lr.SetPosition(i, p);
            }
        }

        private void ApplyColor(Color baseColor, float alphaMul)
        {
            float a = Mathf.Clamp01(baseColor.a * alphaMul);
            Color c = new Color(baseColor.r, baseColor.g, baseColor.b, a);

            _gradientColors[0] = new GradientColorKey(c, 0f);
            _gradientColors[1] = new GradientColorKey(c, 1f);
            _gradientAlphas[0] = new GradientAlphaKey(a, 0f);
            _gradientAlphas[1] = new GradientAlphaKey(a, 1f);

            _cachedGradient.SetKeys(_gradientColors, _gradientAlphas);
            _lr.colorGradient = _cachedGradient;
        }

        private void AnimateTexture(float age)
        {
            if (_lr.sharedMaterial == null) return;

            float scroll = beamInfo.m_flSpeed * age;
            Vector2 scale = new Vector2(Mathf.Max(0.0001f, beamInfo.m_flScale <= 0f ? 1f : beamInfo.m_flScale), 1f);
            Vector2 offset = new Vector2(scroll + beamInfo.m_flRotationX, beamInfo.m_flRotationY);
            Material material = _lr.material;
            string textureProperty;
            int textureScaleOffsetProperty;
            if (material.HasProperty(MainTexture))
            {
                textureProperty = MainTexture;
                textureScaleOffsetProperty = MainTex_ST;
            }
            else if (material.HasProperty(SpriteTexture))
            {
                textureProperty = SpriteTexture;
                textureScaleOffsetProperty = SpriteTex_ST;
            }
            else return;

            _lr.textureMode = LineTextureMode.Tile;
            material.SetTextureScale(textureProperty, scale);
            material.SetTextureOffset(textureProperty, offset);

            if (material.HasProperty(textureScaleOffsetProperty))
            {
                Vector4 st = new Vector4(scale.x, scale.y, offset.x, offset.y);
                material.SetVector(textureScaleOffsetProperty, st);
            }
        }

        private float GetNow()
        {
            return _useUnscaledTime ? Time.unscaledTime : Time.time;
        }
    }
}
