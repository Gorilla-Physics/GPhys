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

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GPhys.Types
{
    //
    //
    public class HL2FXLibrary : MonoBehaviour
    {
        public const float HU = 0.019f;
        const float COLLISION_EPSILON = 0.001f;

        public LayerMask collisionMask = Physics.DefaultRaycastLayers;

        static HL2FXLibrary instance;
        // hand rolled Instance number i lost count. Singleton<T> is RIGHT THERE. could fix it. wont
        public static HL2FXLibrary Instance
        {
            get
            {
                if (instance == null)
                {
                    var go = new GameObject("HL2FXLibrary");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<HL2FXLibrary>();
                }
                return instance;
            }
        }

        public static bool Ready => instance != null && instance.buckets.Count > 0;

        class Bucket
        {
            public string name;
            public Mesh mesh;
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<Color> colors = new List<Color>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<int> tris = new List<int>();
            public readonly List<QuadRec> quads = new List<QuadRec>();
        }

        struct QuadRec
        {
            public Vector3 a, b, c, d;
            public Vector2 ua, ub, uc, ud;
            public Color color;
            public float sortKey;
        }

        readonly Dictionary<string, Bucket> buckets = new Dictionary<string, Bucket>();

        Bucket B(string name) => buckets.TryGetValue(name, out var b) ? b : null;

        Texture lightning;

        public static void LoadMaterials(GameObject rigPrefab, Texture lightningSprite = null)
        {
            if (rigPrefab == null) return;
            var lib = Instance;
            lib.lightning = lightningSprite;
            foreach (var mr in rigPrefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr.sharedMaterial == null || lib.buckets.ContainsKey(mr.name))
                    continue;

                var go = new GameObject("HL2FX " + mr.name);
                go.transform.SetParent(lib.transform, false);
                var bucket = new Bucket { name = mr.name, mesh = new Mesh { name = "HL2FX " + mr.name } };
                bucket.mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = bucket.mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mr.sharedMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                lib.buckets[mr.name] = bucket;
            }
        }

        static bool Destroyed(Object o) => !ReferenceEquals(o, null) && o == null;

        static float RF(float a, float b) => Random.Range(a, b);
        static int RI(int a, int b) => Random.Range(a, b + 1);
        static Vector3 RandomVector(float a, float b) => new Vector3(RF(a, b), RF(a, b), RF(a, b));
        static byte UC(float v) => (byte)Mathf.Clamp((int)v, 0, 255);

        static float Bias(float x, float amt) => Mathf.Pow(x, Mathf.Log(amt) / Mathf.Log(0.5f));
        static float SimpleSpline(float v) { float s = v * v; return 3f * s - 2f * s * v; }

        static void VectorVectors(Vector3 forward, out Vector3 right, out Vector3 up)
        {
            if (Mathf.Abs(forward.x) < 1e-6f && Mathf.Abs(forward.z) < 1e-6f)
            {
                right = new Vector3(0f, 0f, -1f);
                up = new Vector3(-forward.y, 0f, 0f);
            }
            else
            {
                right = Vector3.Cross(forward, Vector3.up).normalized;
                up = Vector3.Cross(right, forward).normalized;
            }
        }

        enum Kind { Simple, Smoke, RocketSmoke, Explosion, Fleck, Trail, Dust, Splash, Bubble, Attractor, ThumperDust }

        class Particle
        {
            public Kind kind;
            public Bucket bucket;
            public Transform space;
            public Vector3 pos;
            public Vector3 vel;
            public float life, die;
            public float startSize, endSize;
            public float startAlpha, endAlpha;
            public Color color = Color.white;
            public float roll, rollDelta;
            public float nearMin = 16f, nearMax = 64f;
            public float gravity, collisionDampen, velocityDampen, width, length;
            public bool collide;
            public float glowDeath = -1f;
            public float visibility = 1f;
            public float dist, dwell;
            public float clipY;
            public Vector3 target;
        }

        readonly List<Particle> particles = new List<Particle>();

        Particle Add(Kind kind, string material, Vector3 posMetres)
        {
            var b = B(material);
            if (b == null) return null;
            var p = new Particle { kind = kind, bucket = b, pos = posMetres };
            particles.Add(p);
            return p;
        }

        bool MoveParticle(Particle p, float dt)
        {
            if (p.vel == Vector3.zero)
                return false;

            p.vel.y -= p.gravity * dt;
            Vector3 test = p.pos + p.vel * (HU * dt);

            if (p.collide)
            {
                Vector3 delta = test - p.pos;
                float len = delta.magnitude;
                if (len > 1e-6f && Physics.Raycast(p.pos, delta / len, out RaycastHit hit, len, collisionMask, QueryTriggerInteraction.Ignore))
                {
                    float fraction = hit.distance / len;
                    if (hit.normal.y >= 0.5f && Mathf.Abs(p.vel.y) <= 48f)
                    {
                        p.pos += p.vel * ((fraction - COLLISION_EPSILON) * dt * HU);
                        p.vel = Vector3.zero;
                        p.rollDelta = 0f;
                        return false;
                    }

                    p.pos += p.vel * ((fraction - COLLISION_EPSILON) * dt * HU);
                    float proj = Vector3.Dot(p.vel, hit.normal);
                    p.vel += hit.normal * (-proj * 2f);
                    p.vel *= RF(p.collisionDampen - 0.1f, p.collisionDampen + 0.1f);
                    p.rollDelta *= -0.25f;
                    return true;
                }
            }

            p.pos = test;
            return false;
        }

        void Simulate(float dt)
        {
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i];
                if (Destroyed(p.space))
                {
                    particles.RemoveAt(i);
                    continue;
                }
                bool dead;
                switch (p.kind)
                {
                    case Kind.Trail:
                        MoveParticle(p, dt);
                        if (p.velocityDampen > 0f)
                            p.vel *= Mathf.Max(0f, 1f - dt * p.velocityDampen);
                        p.life += dt;
                        dead = p.life >= p.die;
                        break;

                    case Kind.Fleck:
                        p.life += dt;
                        dead = p.life >= p.die;
                        if (!dead)
                        {
                            p.roll += p.rollDelta * dt;
                            MoveParticle(p, dt);
                        }
                        break;

                    case Kind.Dust:
                        dead = SimulateDust(p, dt);
                        break;

                    default:
                        if (p.glowDeath >= 0f && Time.time > p.glowDeath)
                        {
                            dead = true;
                            break;
                        }
                        if (p.kind == Kind.Explosion)
                        {
                            Vector3 save = p.vel;
                            p.vel *= Mathf.Exp(Mathf.Log(0.0001f) * dt / 0.5f);
                            if (p.vel.sqrMagnitude < 32f * 32f)
                                p.vel = save.normalized * 32f;
                        }
                        else if (p.kind == Kind.Splash)
                        {
                            p.vel *= Mathf.Exp(Mathf.Log(0.0001f) * dt / 3f);
                            p.vel.y -= 800f * dt;
                        }
                        else if (p.kind == Kind.Attractor)
                        {
                            // valve adds this once a frame, so it's timed for 60 of them.
                            float speed = Mathf.Min(p.vel.magnitude * 1.2f, 1024f);
                            p.vel = Vector3.Lerp(p.vel, p.vel.normalized + (p.target - p.pos).normalized * speed, Mathf.Min(1f, dt * 60f));
                        }
                        else if (p.kind == Kind.ThumperDust)
                        {
                            p.vel *= Mathf.Pow(0.9f, dt / 0.03f);
                            p.vel.y -= 8f * dt;
                        }
                        p.pos += p.vel * (HU * dt);
                        p.life += dt;
                        p.roll += p.rollDelta * dt;
                        if (p.kind != Kind.Simple && p.kind != Kind.Bubble && p.kind != Kind.Attractor)
                        {
                            p.rollDelta += p.rollDelta * (dt * (p.kind == Kind.Splash ? -4f : -8f));
                            if (Mathf.Abs(p.rollDelta) < 0.5f)
                                p.rollDelta = p.rollDelta > 0f ? 0.5f : -0.5f;
                        }
                        dead = p.life >= p.die;
                        break;
                }
                if (dead)
                    particles.RemoveAt(i);
            }
        }

        bool SimulateDust(Particle p, float dt)
        {
            float frame = dt;
            if (dt > 0.05f) dt = 0.05f;
            p.life += dt;
            if (p.life > p.dwell)
                return true;

            p.roll += p.rollDelta * frame;
            if (p.life >= 0f)
            {
                p.pos += p.vel * (HU * dt);
                p.dist += p.vel.magnitude * dt;
                float d = p.vel.magnitude * dt;
                float r = d * d;
                p.vel *= 100f / (100f + r);
                if (Mathf.Abs(p.rollDelta) > 0.2f)
                    p.rollDelta *= Mathf.Exp(Mathf.Log(0.3f) / 1.0f * dt);
            }
            return false;
        }

        class FXQuad
        {
            public Bucket bucket;
            public Vector3 origin, normal;
            public float startScale, endScale, scaleBias, startAlpha, endAlpha, alphaBias;
            public float yaw, deltaYaw, life, die;
            public Color color = Color.white;
        }

        class FXLine
        {
            public Bucket bucket;
            public Vector3 start, end, startVel, endVel;
            public float startScale, endScale, startAlpha, endAlpha, life, die;
        }

        class DiscreetLine
        {
            public Bucket bucket;
            public Vector3 origin, direction;
            public float velocity, length, clipLength, scale, age, die;
        }

        readonly List<FXQuad> fxQuads = new List<FXQuad>();
        readonly List<FXLine> fxLines = new List<FXLine>();
        readonly List<DiscreetLine> discreetLines = new List<DiscreetLine>();

        void AddQuad(Vector3 origin, Vector3 normal, float startSize, float endSize, float sizeBias,
            float startAlpha, float endAlpha, float alphaBias, float yaw, float deltaYaw, float lifeTime, string material, Color? color = null)
        {
            var b = B(material);
            if (b == null) return;
            fxQuads.Add(new FXQuad
            {
                bucket = b, origin = origin, normal = normal.normalized, startScale = startSize, endScale = endSize,
                scaleBias = sizeBias, startAlpha = startAlpha, endAlpha = endAlpha, alphaBias = alphaBias,
                yaw = yaw, deltaYaw = deltaYaw, die = lifeTime, color = color ?? Color.white
            });
        }

        void AddLine(Vector3 start, Vector3 end, Vector3 endVelocityHU, float startScale, float endScale, float dieTime, string material)
        {
            var b = B(material);
            if (b == null) return;
            fxLines.Add(new FXLine
            {
                bucket = b, start = start, end = end, endVel = endVelocityHU * HU, startScale = startScale,
                endScale = endScale, startAlpha = 1f, endAlpha = 0f, die = dieTime
            });
        }

        void AddDiscreetLine(Vector3 start, Vector3 direction, float velocity, float length, float clipLength,
            float scale, float life, string material)
        {
            var b = B(material);
            if (b == null || life <= 0f) return;
            discreetLines.Add(new DiscreetLine
            {
                bucket = b, origin = start, direction = direction.normalized, velocity = velocity,
                length = length, clipLength = clipLength, scale = scale, die = life
            });
        }

        public void GaussTracer(Vector3 start, Vector3 end, float velocity = 6500f)
        {
            Vector3 shotDir = end - start;
            float totalDist = shotDir.magnitude / HU;
            if (totalDist <= 256f) return;
            shotDir /= shotDir.magnitude;
            float length = RF(250f, 500f);
            float life = (totalDist + length) / Mathf.Max(velocity, 1f);
            AddDiscreetLine(start, shotDir, velocity, length, totalDist, RF(5f, 8f), life, "spark");
        }

        void DrawDiscreetLines(Camera cam, Vector3 camPos, Vector3 camFwd)
        {
            float halfScreen = cam.pixelWidth * 0.5f;
            foreach (var l in discreetLines)
            {
                float sDistance = l.velocity * l.age;
                float eDistance = sDistance - l.length;
                sDistance = Mathf.Max(0f, sDistance);
                eDistance = Mathf.Max(0f, eDistance);
                if (sDistance == 0f && eDistance == 0f) continue;
                if (l.clipLength != 0f)
                {
                    sDistance = Mathf.Min(sDistance, l.clipLength);
                    eDistance = Mathf.Min(eDistance, l.clipLength);
                }
                float dTotal = l.length != 0f ? l.length : 0.01f;
                float fOffset = Mathf.Abs(sDistance - eDistance) / dTotal;
                Vector3 vecEnd = l.origin + l.direction * (sDistance * HU);
                Vector3 vecStart = l.origin + l.direction * (eDistance * HU);
                Vector3 cross = Vector3.Cross(vecEnd - vecStart, vecEnd - camPos).normalized;
                float zCoord = Vector3.Dot(vecStart - camPos, camFwd) / HU;
                if (zCoord <= 0.0001f) continue;
                float flScreenSpaceWidth = l.scale * halfScreen / zCoord;
                float flAlpha, flScale;
                if (flScreenSpaceWidth < 0.5f)
                {
                    flAlpha = Mathf.Clamp(Mathf.LerpUnclamped(0.3f, 1f, (flScreenSpaceWidth - 0.25f) / 1.75f), 0.25f, 1f);
                    flScale = 0.5f * zCoord / halfScreen;
                }
                else
                {
                    flAlpha = 1f;
                    flScale = l.scale;
                }
                float depth = Vector3.Dot((vecStart + vecEnd) * 0.5f - camPos, camFwd) / HU;
                for (int pass = 0; pass < 2; pass++)
                {
                    float w = (pass == 0 ? flScale : flScale * 2f) * HU;
                    float v = (int)((pass == 0 ? 255f : 64f) * flAlpha) / 255f;
                    Push(l.bucket, vecStart - cross * w, vecStart + cross * w, vecEnd + cross * w, vecEnd - cross * w,
                        UV(1f, 0f), UV(0f, 0f), UV(0f, fOffset), UV(1f, fOffset), new Color(v, v, v, 1f), depth);
                }
            }
        }

        internal class DLight
        {
            public Light light;
            public Transform follow;
            public float radius, decay, die;
            public bool afterglow;
        }

        readonly List<DLight> lights = new List<DLight>();
        readonly Stack<Light> lightPool = new Stack<Light>();

        DLight AllocLight(Vector3 pos, Color color, float radiusHU, float decayHU, float dieTime, float intensity)
        {
            Light l = lightPool.Count > 0 ? lightPool.Pop() : null;
            if (l == null)
            {
                var go = new GameObject("HL2FX Light");
                go.transform.SetParent(transform, false);
                l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.shadows = LightShadows.None;
            }
            l.gameObject.SetActive(true);
            l.transform.position = pos;
            l.color = color;
            l.intensity = intensity;
            l.range = radiusHU * HU;
            var d = new DLight { light = l, radius = radiusHU, decay = decayHU, die = dieTime };
            lights.Add(d);
            return d;
        }

        void UpdateLights(float dt)
        {
            for (int i = lights.Count - 1; i >= 0; i--)
            {
                var d = lights[i];
                if (d.afterglow) continue;
                d.radius -= d.decay * dt;
                if (Time.time >= d.die || d.radius <= 0f || d.light == null)
                {
                    if (d.light != null) { d.light.gameObject.SetActive(false); lightPool.Push(d.light); }
                    lights.RemoveAt(i);
                    continue;
                }
                d.light.range = d.radius * HU;
                if (d.follow != null) d.light.transform.position = d.follow.position;
            }
        }

        public void GunshipMuzzleFlash(Transform attachment, Vector3 dir)
        {
            if (attachment == null) return;
            float flScale = RF(2.5f, 4.5f);
            Vector3 world = attachment.position + dir.normalized * (2f * flScale * HU);

            var p = Add(Kind.Simple, "gunshipmuzzle", attachment.InverseTransformPoint(world));
            if (p != null)
            {
                p.space = attachment;
                p.die = RF(0.05f, 0.1f);
                p.startAlpha = 1f;
                p.endAlpha = 128f / 255f;
                p.startSize = UC(RF(6f, 8f) * 10f / 7f * flScale);
                p.endSize = p.startSize;
                p.roll = RI(0, 360);
                p.rollDelta = 0f;
            }

            float radius = RI(128, 256);
            var l = AllocLight(attachment.position, new Color(1f, 192f / 255f, 64f / 255f), radius, radius / 0.05f, Time.time + 0.1f, 4f);
            l.follow = attachment;
        }

        enum Interp { Linear, Spline, Accelerate, Decelerate }
        struct Key { public float t, v; public Interp i; public Key(float t, Interp i, float v) { this.t = t; this.i = i; this.v = v; } }

        static readonly Key[] FlareColor = { new Key(0f, Interp.Linear, 0f), new Key(0.5f, Interp.Spline, 1f), new Key(2.9f, Interp.Linear, 1f), new Key(3.2f, Interp.Decelerate, 0f) };
        static readonly Key[] FlareSize = { new Key(0f, Interp.Linear, 0f), new Key(2.9f, Interp.Accelerate, 1f), new Key(5.0f, Interp.Linear, 1f) };
        static readonly Key[] NarrowBeamColor = { new Key(0f, Interp.Linear, 0f), new Key(2.5f, Interp.Spline, 1f), new Key(3.0f, Interp.Linear, 1f), new Key(3.2f, Interp.Accelerate, 0f) };
        static readonly Key[] NarrowBeamSize = { new Key(0f, Interp.Linear, 0f), new Key(2.5f, Interp.Spline, 0.25f), new Key(2.8f, Interp.Accelerate, 1f), new Key(3.0f, Interp.Accelerate, 4f), new Key(3.2f, Interp.Decelerate, 0f) };
        static readonly Key[] AfterglowColor = { new Key(0f, Interp.Linear, 0f), new Key(3.0f, Interp.Linear, 1f), new Key(5.0f, Interp.Spline, 0f) };

        const float NARROW_BEAM_WIDTH = 32f;
        const float FLARE_SIZE = 128f;
        public const float GUNSHIPFX_BIG_SHOT_TIME = 3.0f;

        static bool Envelope(Key[] keys, float t, out float value)
        {
            value = 0f;
            int start = -1;
            for (int i = 0; i < keys.Length; i++)
            {
                if (t < keys[i].t)
                {
                    if (start < 0) return false;
                    Key a = keys[start], b = keys[i];
                    float delta = b.t - a.t;
                    float u = delta > 0f ? Mathf.Clamp(t - a.t, 0f, delta) / delta : 1f;
                    switch (b.i)
                    {
                        case Interp.Spline: u = SimpleSpline(u); break;
                        case Interp.Accelerate: u *= u; break;
                        case Interp.Decelerate: u = Mathf.Sqrt(u); break;
                    }
                    value = (1f - u) * a.v + u * b.v;
                    return true;
                }
                start = i;
            }
            return false;
        }

        public class GunshipCannon
        {
            internal bool active;
            internal float t, tMax;
            internal Transform attachment;
            internal Vector3 worldPos, beamEnd;
            internal DLight glow;
            public Vector3 Target;
            public bool Active => active;

            public void Start(Transform bellyGun, Vector3 target)
            {
                active = true;
                attachment = bellyGun;
                t = 0f;
                tMax = GUNSHIPFX_BIG_SHOT_TIME;
                Target = target;
                worldPos = beamEnd = bellyGun ? bellyGun.position : target;
            }

            public void BigShot()
            {
                if (!active) return;
                t = GUNSHIPFX_BIG_SHOT_TIME;
                tMax = 0f;
            }

            public void Shutdown() => active = false;
        }

        readonly List<GunshipCannon> cannons = new List<GunshipCannon>();

        public GunshipCannon CreateGunshipCannon()
        {
            var c = new GunshipCannon();
            cannons.Add(c);
            return c;
        }

        void ReleaseLight(ref DLight d)
        {
            if (d == null) return;
            if (d.light != null) { d.light.gameObject.SetActive(false); lightPool.Push(d.light); }
            lights.Remove(d);
            d = null;
        }

        void UpdateCannons(float dt)
        {
            for (int i = cannons.Count - 1; i >= 0; i--)
            {
                var c = cannons[i];
                if (Destroyed(c.attachment))
                {
                    c.active = false;
                    ReleaseLight(ref c.glow);
                    cannons.RemoveAt(i);
                    continue;
                }
                if (!c.active)
                {
                    ReleaseLight(ref c.glow);
                    continue;
                }
                if (c.attachment != null)
                    c.worldPos = c.attachment.position;

                c.t += dt;
                if (c.tMax > 0f)
                {
                    c.t = Mathf.Clamp(c.t, 0f, c.tMax);
                    c.beamEnd = c.worldPos;
                }

                bool any = false;
                any |= Envelope(FlareColor, c.t, out _);
                any |= Envelope(FlareSize, c.t, out _);
                any |= Envelope(NarrowBeamColor, c.t, out _);
                any |= Envelope(NarrowBeamSize, c.t, out _);
                bool glow = Envelope(AfterglowColor, c.t, out float glowKey);
                any |= glow;

                if (glow)
                {
                    if (c.glow == null)
                    {
                        c.glow = AllocLight(c.worldPos, Color.black, 128f, 0f, float.MaxValue, 0f);
                        c.glow.afterglow = true;
                    }
                    c.glow.light.transform.position = c.worldPos;
                    c.glow.light.color = new Color(40f / 255f, 60f / 255f, 1f);
                    c.glow.light.intensity = 4f * glowKey;
                }
                else
                {
                    ReleaseLight(ref c.glow);
                }

                if (c.t >= 4.0f && !any)
                    c.active = false;
            }
        }

        public void Sparks(Vector3 pos, int nMagnitude, int nTrailLength, Vector3 vecDir)
        {
            int numSparks = (int)(nMagnitude * nMagnitude * RF(2f, 4f));
            for (int i = 0; i < numSparks; i++)
            {
                var p = Add(Kind.Trail, "spark", pos);
                if (p == null) return;
                p.die = nMagnitude * RF(1f, 2f);
                Vector3 dir = RandomVector(-1f, 1f);
                dir.y = RF(0.5f, 1f);
                dir = (dir + 2f * vecDir).normalized;
                p.width = RF(2f, 5f);
                p.length = nTrailLength * RF(0.02f, 0.05f);
                p.vel = dir * RF(64f, 300f);
                p.gravity = 800f;
                p.collisionDampen = 0.3f;
                p.collide = true;
            }

            numSparks = nMagnitude * RI(16, 32);
            for (int i = 0; i < numSparks; i++)
            {
                var p = Add(Kind.Trail, "spark", pos);
                if (p == null) return;
                Vector3 dir = (RandomVector(-1f, 1f) + vecDir).normalized;
                p.width = RF(2f, 4f);
                p.length = nTrailLength * RF(0.02f, 0.03f);
                p.die = nMagnitude * RF(0.1f, 0.2f);
                p.vel = dir * RF(128f, 256f);
                p.gravity = 400f;
            }

            float vis = Visible(pos) ? 1f : 0f;
            var g = Add(Kind.Simple, "yellowflare_noz", pos);
            if (g != null)
            {
                g.die = 0.2f; g.glowDeath = Time.time + 0.2f; g.visibility = vis;
                g.startAlpha = 1f; g.endAlpha = 1f;
                g.startSize = UC(nMagnitude * RI(4, 8)); g.endSize = 0f;
                g.roll = RI(0, 360);
            }
            g = Add(Kind.Simple, "yellowflare_noz", pos);
            if (g != null)
            {
                g.die = 0.2f; g.glowDeath = Time.time + 0.2f; g.visibility = vis;
                float c = RI(32, 64) / 255f;
                g.color = new Color(c, c, c);
                g.startAlpha = c; g.endAlpha = 0f;
                g.startSize = UC(nMagnitude * RI(32, 64)); g.endSize = 0f;
                g.roll = RI(0, 360); g.rollDelta = RF(-1f, 1f);
            }
            Vector3 sOffs = pos + new Vector3(RF(-4f, 4f), 0f, RF(-4f, 4f)) * HU;
            g = Add(Kind.Simple, "particle_noisesphere", sOffs);
            if (g != null)
            {
                g.die = 1f; g.glowDeath = Time.time + 0.2f; g.visibility = vis;
                g.vel = new Vector3(RF(-16f, 16f), 16f, RF(-16f, 16f));
                g.color = new Color(1f, 1f, 200f / 255f);
                g.startAlpha = RI(16, 32) / 255f; g.endAlpha = 0f;
                g.startSize = RI(4, 8); g.endSize = UC(g.startSize * 4f);
                g.roll = RI(0, 360); g.rollDelta = RF(-2f, 2f);
            }
        }

        public void GaussExplosion(Vector3 pos, Vector3 dir)
        {
            Vector3 vDir = (dir + RandomVector(-1f, 1f)).normalized;

            int numSparks = RI(16, 32);
            for (int i = 0; i < numSparks; i++)
            {
                var p = Add(Kind.Trail, "spark", pos);
                if (p == null) break;
                vDir = (RandomVector(-0.6f, 0.6f) + dir).normalized;
                p.width = RF(1f, 4f);
                p.length = RF(0.01f, 0.1f);
                p.die = RF(0.25f, 1f);
                p.vel = vDir * RF(128f, 512f);
                p.gravity = 800f;
                p.collisionDampen = 0.3f;
                p.collide = true;
            }

            Sparks(pos, 1, 1, vDir);
        }

        public void EnergySplash(Vector3 pos, Vector3 normal)
        {
            AddQuad(pos, normal, 64f, 0f, 0.75f, 1f, 0f, 0.4f, RI(0, 360), 0f, 0.25f, "combinemuzzle1_nocull");
            AddQuad(pos, normal, 16f, 32f, 0.75f, 1f, 0f, 0.4f, RI(0, 360), 0f, 0.5f, "combinemuzzle2_nocull");

            for (int j = 0; j < 8; j++)
            {
                Vector3 offset = pos + new Vector3(RF(-8f, 8f), RF(0f, 4f), RF(-8f, 8f)) * HU;
                var p = Add(Kind.Simple, "spark", offset);
                if (p == null) return;
                p.vel = new Vector3(RF(-4f, 4f), RF(16f, 64f), RF(-4f, 4f));
                p.startSize = UC(RF(2f, 4f));
                p.endSize = 0f;
                p.die = RF(0.4f, 0.6f);
                p.roll = RI(0, 360);
                p.rollDelta = RF(-4f, 4f);
                p.startAlpha = 1f;
                p.endAlpha = 0f;
            }
        }

        public void AR2Explosion(Vector3 origin, Vector3 normal, float radiusHU)
        {
            float lifetime = RF(0.4f, 0.75f);

            AddQuad(origin, normal, radiusHU, radiusHU * 4f, 0.85f, 1f, 0f, 0.25f, RI(0, 360), RF(-4f, 4f), lifetime, "combinemuzzle1");

            float radius = radiusHU * 0.15f;

            Vector3 end = origin + normal * (RF(radius * 2f, radius * 4f) * HU);
            AddLine(origin, end, normal * RF(200f, 350f), radius * 4f, radius * 5f, lifetime, "ar2ground2");

            end = origin + normal * (RF(16f, radius * 0.25f) * HU);
            AddLine(origin, end, normal * RF(64f, 128f), radius * 2f, radius * 4f, lifetime - 0.1f, "ar2ground2");
        }

        class Ring
        {
            public Vector3 center;
            public float start, end, width, brightness, life, age;
        }

        readonly List<Ring> rings = new List<Ring>();
        static readonly Color RingColor = new Color(1f, 1f, 225f / 255f);

        Bucket LightningBucket() => B("lgtning") ?? MakeSprite("lgtning", lightning, true);

        // the hl2fx prefab only has some of valve's sprites. the rest are plain textures in the bundle,
        // so they borrow a material that blends the same way.
        public static void AddSprite(string name, Texture texture, bool additive)
        {
            if (instance != null && instance.B(name) == null) instance.MakeSprite(name, texture, additive);
        }

        Bucket MakeSprite(string name, Texture texture, bool additive)
        {
            var donor = transform.Find(additive ? "HL2FX spark" : "HL2FX fleck_cement1");
            if (!texture || !donor) return null;

            var go = Instantiate(donor.gameObject, transform);
            go.name = "HL2FX " + name;
            var bucket = new Bucket { name = name, mesh = new Mesh { name = go.name } };
            bucket.mesh.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh = bucket.mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = new Material(r.sharedMaterial) { name = name };
            r.sharedMaterial.SetTexture("_MainTex", texture);
            return buckets[name] = bucket;
        }

        void BeamRing(Vector3 center, float start, float end, float life, float width, float brightness) =>
            rings.Add(new Ring { center = center, start = start, end = end, life = life, width = width, brightness = brightness });

        // view_beams.cpp TE_BEAMRINGPOINT and beamdraw.cpp DrawRing. valve's "radius" is really the diameter.
        void DrawRings(Vector3 camPos)
        {
            if (rings.Count == 0 || LightningBucket() is not { } bucket) return;
            foreach (var ring in rings)
            {
                float t = Mathf.Clamp01(ring.age / ring.life);
                float diameter = Mathf.Lerp(ring.start, ring.end, t);
                int segments = Mathf.Clamp((int)((int)(diameter * .075f + 3f) * Mathf.PI), 8, 128);
                float vStep = Mathf.Max(.5f, diameter * .01f * Mathf.PI) / segments / 8f;
                Color c = RingColor * (ring.brightness * (1f - t));
                c.a = 1f;

                Vector3 Point(int i)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    return ring.center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (diameter * .5f * HU);
                }
                Vector3 Side(int i)
                {
                    Vector3 along = Point(i + 1) - Point(i - 1);
                    return Vector3.Cross(along, Point(i) - camPos).normalized * (ring.width * HU);
                }

                Vector3 last = Point(0), lastSide = Side(0);
                for (int i = 1; i <= segments; i++)
                {
                    Vector3 next = Point(i), side = Side(i);
                    Push(bucket, last - lastSide, last + lastSide, next + side, next - side,
                        UV(1f, (i - 1) * vStep), UV(0f, (i - 1) * vStep), UV(0f, i * vStep), UV(1f, i * vStep),
                        c, Vector3.Distance(camPos, next) / HU);
                    last = next;
                    lastSide = side;
                }
            }
        }

        // cball_explode and the two shockrings from CPropCombineBall::DoExplosion
        public void CombineBallExplosion(Vector3 position)
        {
            Sparks(position, 4, 1, Vector3.up);
            BeamRing(position, 10f, 1024f, .2f, 64f, 32f / 255f);
            BeamRing(position, 10f, 1024f, .5f, 64f, 64f / 255f);
        }

        // cball_bounce
        public void CombineBallBounce(Vector3 position, Vector3 normal)
        {
            AddQuad(position, normal, 160f, 0f, .75f, 1f, 0f, .4f, RI(0, 360), 0f, .25f, "combinemuzzle1_nocull");
            AddQuad(position, normal, 32f, 64f, .75f, 1f, 0f, .4f, RI(0, 360), 0f, .5f, "combinemuzzle2_nocull");
            Sparks(position, 2, 1, normal);
        }

        static float Remap(float v, float a, float b, float c, float d) => Mathf.Lerp(c, d, Mathf.InverseLerp(a, b, v));

        // FX_GetSplashLighting. the tint and the brightness come back separately.
        Color SplashLight(Vector3 at, out float luminosity)
        {
            Vector3 light = WorldLight(at);
            luminosity = light.x * .3f + light.y * .59f + light.z * .11f;
            float most = Mathf.Max(light.x, light.y, light.z);
            return most > 0f ? new Color(light.x / most, light.y / most, light.z / most) : Color.black;
        }

        static Color Ramp(Color c, float ramp, float alpha = 1f) =>
            new Color(Mathf.Min(1f, c.r * ramp), Mathf.Min(1f, c.g * ramp), Mathf.Min(1f, c.b * ramp), alpha);

        void SplashTrails(int count, Vector3 origin, float spread, Vector3 normal, float cone, float minSpeed, float maxSpeed,
            float minUp, float maxUp, float minDie, float maxDie, float minWidth, float maxWidth, float maxLength, Color light, float minRamp, float maxRamp, float alpha)
        {
            for (int i = 0; i < count; i++)
            {
                var p = Add(Kind.Trail, "splash2", origin + new Vector3(RF(-spread, spread), 0f, RF(-spread, spread)) * HU);
                if (p == null) return;
                p.die = RF(minDie, maxDie);
                p.vel = (normal + RandomVector(-cone, cone)) * RF(minSpeed, maxSpeed);
                p.vel.y += RF(minUp, maxUp);
                p.width = RF(minWidth, maxWidth);
                p.length = RF(.025f, maxLength);
                p.gravity = 800f;
                p.velocityDampen = 2f;
                p.color = Ramp(light, RF(minRamp, maxRamp), alpha);
            }
        }

        void SplashGout(Vector3 origin, Vector3 normal, float scale, Color light, float luminosity)
        {
            for (int i = 0; i < 8; i++)
            {
                var p = Add(Kind.Splash, "splash2", origin);
                if (p == null) return;
                p.die = 2f;
                p.clipY = origin.y;
                p.vel = (RandomVector(-.2f, .2f) + normal * RF(4f, 6f)).normalized * (50f * scale * (8 - i));
                p.color = Ramp(light, RF(.75f, 1.25f));
                p.startSize = Mathf.Min(255f, 24f * scale * Remap(i, 7f, 0f, 1f, .5f));
                p.endSize = Mathf.Min(255f, p.startSize * 2f);
                p.startAlpha = Remap(i, 7f, 0f, 255f, 32f) / 255f * luminosity;
                p.roll = RI(0, 360);
                p.rollDelta = RF(-4f, 4f);
            }
        }

        // FX_GunshotSplash
        public void WaterSplash(Vector3 surface, Vector3 normal, float scale)
        {
            float s = Mathf.Min(scale / 8f, 4f);
            if (s <= 0f) return;
            Color light = SplashLight(surface + normal * (scale * HU), out float luminosity);
            SplashTrails(16, surface, 8f * s, normal, .8f, 150f * s, 300f * s, 32f * s, 64f * s,
                .25f, .5f, 1f, 3f, .05f, light, .75f, 1.25f, luminosity);
            SplashGout(surface, normal, s, light, luminosity);
            WaterRipple(surface, s, light, luminosity);
        }

        public void WaterRipple(Vector3 surface, float scale)
        {
            Color light = SplashLight(surface + Vector3.up * (4f * HU), out float luminosity);
            WaterRipple(surface, scale, light, luminosity);
        }

        void WaterRipple(Vector3 surface, float scale, Color light, float alpha) =>
            AddQuad(surface + Vector3.up * (.5f * HU), Vector3.up, 16f * scale, 128f * scale, .7f, alpha, 0f, .25f,
                RF(0f, 360f), RF(-16f, 16f), 1.5f, "splashwake1", light);

        // CTempEnts::BubbleTrail. they pop when they reach the top.
        public void Bubbles(Vector3 start, Vector3 end, int count, float surfaceY)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 at = Vector3.Lerp(start, end, RF(0f, 1f));
                float rise = RF(80f, 140f);
                float die = (surfaceY - at.y) / HU / rise - .1f;
                if (die <= 0f) continue;
                var p = Add(Kind.Bubble, "bubble", at);
                if (p == null) return;
                float angle = RF(-Mathf.PI, Mathf.PI);
                p.vel = new Vector3(8f * Mathf.Cos(angle), rise, 8f * Mathf.Sin(angle));
                p.die = Mathf.Min(die, 30f);
                p.width = 1f / RF(4f, 8f);
                p.startSize = p.endSize = 16f * p.width;
                p.startAlpha = p.endAlpha = 192f / 255f;
                p.nearMin = 2f; p.nearMax = 8f;
            }
        }

        // C_WaterExplosionEffect
        public void WaterExplosion(Vector3 position, float surfaceY, float magnitude)
        {
            var surface = new Vector3(position.x, surfaceY, position.z);
            Color light = SplashLight(surface + Vector3.up * (8f * HU), out float luminosity);
            float depth = (surfaceY - position.y) / HU;

            AddQuad(surface + Vector3.up * (2f * HU), Vector3.up, 64f, 256f, .85f, luminosity, 0f, .25f,
                RI(0, 360), RF(-4f, 4f), 2f, "splashwake1", light);
            float life = RF(.8f, 1f);
            AddLine(surface, surface + Vector3.up * (RF(50f, 75f) * HU), Vector3.up * RF(650f, 750f), 25f, 100f, life * .5f, "splash3");
            AddLine(surface, surface + Vector3.up * (RF(32f, 64f) * HU), Vector3.up * RF(64f, 128f), 50f, 100f, life * .5f, "splash3");

            if (depth > 128f)
            {
                GetForceDirection(position, magnitude, out Vector3 direction, out float force);
                for (int i = 0; i < 16; i++)
                {
                    var p = Add(Kind.Explosion, RI(0, 1) == 0 ? "splash1" : "splash2", position + RandomVector(-32f, 32f) * HU);
                    if (p == null) break;
                    p.die = RF(2f, 3f);
                    p.vel = (RandomVector(-1f, 1f) + direction).normalized;
                    float push = RF(1f, 1500f) * force;
                    ScaleForceByDeviation(p.vel, direction, 1f, ref push);
                    p.vel *= push;
                    p.color = Ramp(light, luminosity);
                    p.startSize = RI(32, 64); p.endSize = p.startSize * 2f;
                    p.startAlpha = 1f;
                    p.roll = RI(0, 360); p.rollDelta = RF(-8f, 8f);
                }
            }

            SplashTrails(32, surface, 32f, Vector3.up, 1f, 200f, 400f, 64f, 256f, .5f, 1f, 2f, 4f, .1f, light, 1.5f, 2f, luminosity);
            SplashTrails(4, surface, 32f, Vector3.up, .2f, 300f, 600f, 64f, 256f, .5f, 1f, 2f, 4f, .1f, light, 1.5f, 2f, luminosity);
            SplashGout(surface, Vector3.up, 2f, light, luminosity);
            SplashGout(surface, Vector3.up, 2f, light, luminosity);
        }

        // FX_StriderBlood
        public void StriderBlood(Vector3 origin, Vector3 normal, float scale)
        {
            float s = scale / 8f;
            Color light = SplashLight(origin, out float luminosity);
            float bright = Mathf.Max(200f / 255f, luminosity);
            for (int i = 0; i < 64; i++)
            {
                var p = Add(Kind.Trail, "slime1", origin + RandomVector(-8f * s, 8f * s) * HU);
                if (p == null) return;
                p.die = 1f;
                p.vel = (normal + RandomVector(-1f, 1f)) * RF(256f * s, 4096f * s);
                p.vel.y += RF(8f, 32f) * s;
                p.width = RF(20f, 26f) * s;
                p.length = RF(.1f, .2f) * s;
                p.gravity = 600f;
                p.velocityDampen = 2f;
                p.color = Ramp(light * .25f + Color.white * .75f, RF(.75f, 1f) * bright);
            }
        }

        const int THUMPER_MAX_PARTICLES = 24;

        // c_thumper_dust.cpp
        public void ThumperDust(Vector3 hammer, float scale)
        {
            Vector3 light = WorldLight(hammer + Vector3.up * (8f * HU));
            var color = Color.Lerp(new Color(light.x, light.y, light.z), new Color(.85f, .75f, .52f), .5f);
            for (int i = 0; i < THUMPER_MAX_PARTICLES; i++)
            {
                float yaw = i * Mathf.PI * 2f / THUMPER_MAX_PARTICLES;
                Vector3 around = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * 128f + RandomVector(-4f, 4f);
                around.y = Mathf.Abs(around.y);
                var p = Add(Kind.ThumperDust, RI(0, 1) == 0 ? "particle_smokegrenade" : "particle_noisesphere", hammer + around * HU);
                if (p == null) return;
                p.die = 1.5f;
                p.vel = new Vector3(around.x * 2f, scale / 3f, around.z * 2f);
                p.color = color;
                p.startAlpha = RI(64, 96) / 255f;
                p.startSize = scale * .25f; p.endSize = scale * .5f;
                p.nearMin = 32f; p.nearMax = 64f;
                p.roll = RI(0, 360); p.rollDelta = RF(-6f, 6f);
            }
        }

        // FX_SparkFan, what a manhack does to a wall.
        public void SparkFan(Vector3 position, Vector3 normal)
        {
            for (int i = 0; i < 35; i++)
            {
                var p = Add(Kind.Trail, "spark", position);
                if (p == null) break;
                float spread = RF(0f, 2f);
                p.die = 2f;
                p.vel = (normal + RandomVector(-.3f * spread, .3f * spread)) * (RF(128f, 512f) * (2f - spread));
                p.width = RF(2f, 5f);
                p.length = RF(.015f, .06f);
                p.gravity = 800f;
                p.collisionDampen = .4f;
                p.collide = true;
            }
            AllocLight(position, new Color(1f, 180f / 255f, 100f / 255f), 50f, 0f, Time.time + .3f, 1f);
        }

        // ImpactAR2
        public void AR2Impact(Vector3 position, Vector3 normal) =>
            AddQuad(position + normal * HU, normal, RF(24f, 32f), 0f, .75f, 1f, 0f, .4f, RI(0, 360), 0f, .25f, "combinemuzzle2_nocull");

        // ImpactAirboatGun and ImpactHelicopter. the helicopter only sparks off metal.
        public void AirboatGunImpact(Vector3 position, Vector3 normal, bool sparks = true)
        {
            if (sparks) MetalSparks(position, normal, normal, 2);
            AddQuad(position + normal * HU, normal, RF(16f, 32f), RF(32f, 48f), .75f, 1f, 0f, .4f, RI(0, 360), 0f, .05f, "combinemuzzle2_nocull");
        }

        public enum Surface { Concrete, Wood, Dirt, Metal, Computer, Glass }

        // PerformCustomEffects in c_impact_effects.cpp
        public void BulletImpact(Vector3 position, Vector3 normal, Surface surface, int scale = 1)
        {
            normal = normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.up;
            switch (surface)
            {
                case Surface.Metal: MetalSparks(position, normal, normal, scale); return;
                case Surface.Computer: Sparks(position + normal * HU, 1, 1, normal); return;
                case Surface.Glass: GlassImpact(position, normal); return;
            }
            Vector3 light = WorldLight(position + normal * (8f * HU));
            var color = surface == Surface.Wood ? new Color(.62f, .48f, .32f) : surface == Surface.Dirt ? new Color(.6f, .52f, .4f) : new Color(.65f, .63f, .6f);
            color = new Color(color.r * light.x, color.g * light.y, color.b * light.z);
            if (surface != Surface.Dirt) DebrisFlecks(position, normal, surface == Surface.Wood, color, scale);
            DustImpact(position, normal, color, scale);
        }

        void DebrisFlecks(Vector3 position, Vector3 normal, bool wood, Color color, int scale)
        {
            if (particles.Count > 3000) return;
            Vector3 origin = position + normal * HU;
            float spray = Mathf.Max(.2f, .6f - scale * .2f);
            int count = (int)(.5f + scale * RI(4, 16));
            for (int i = 0; i < count; i++)
            {
                int kind = RI(1, 2);
                var p = Add(Kind.Fleck, (wood ? "fleck_wood" : "fleck_cement") + kind, origin)
                    ?? Add(Kind.Fleck, "fleck_cement" + kind, origin);
                if (p == null) return;
                p.die = 3f;
                p.startSize = p.endSize = RI(1, 2);
                p.vel = (normal + RandomVector(-spray, spray)) * (RF(64f, 128f * scale) * (3f - p.startSize));
                p.roll = RF(0f, 360f); p.rollDelta = RF(0f, 360f);
                p.color = Ramp(color, RF(.75f, 1.25f));
                p.gravity = 800f;
                p.collisionDampen = .3f;
                p.collide = true;
            }
        }

        // FX_DustImpact
        void DustImpact(Vector3 position, Vector3 normal, Color color, int scale)
        {
            if (particles.Count > 3000) return;
            Vector3 origin = position + normal * HU;
            for (int i = 0; i < 2; i++)
            {
                var p = Add(Kind.RocketSmoke, "particle_noisesphere", origin);
                if (p == null) return;
                p.die = 1f;
                p.vel = (normal + RandomVector(-.2f, .2f)).normalized * (RF(2f, 24f) * scale * (i + 1));
                p.vel.y -= RF(8f, 32f) * (i + 1);
                p.color = Ramp(color, RF(.75f, 1.25f));
                p.startSize = RI(2, 4) * scale; p.endSize = p.startSize * 8f;
                p.startAlpha = RI(100, 200) / 255f;
                p.nearMin = 4f; p.nearMax = 16f;
                p.roll = RI(0, 360); p.rollDelta = RF(-1f, 1f);
            }
            var cap = Add(Kind.RocketSmoke, "particle_noisesphere", origin);
            if (cap == null) return;
            cap.die = RF(.5f, 1f);
            cap.vel = normal * RF(2f, 8f);
            cap.color = Ramp(color, RF(.75f, 1.25f));
            cap.startSize = RI(4, 8) * scale; cap.endSize = cap.startSize * 4f;
            cap.startAlpha = RI(100, 200) / 255f;
            cap.nearMin = 4f; cap.nearMax = 16f;
            cap.roll = RI(0, 360); cap.rollDelta = RF(-2f, 2f);
        }

        // FX_GlassImpact
        void GlassImpact(Vector3 position, Vector3 normal)
        {
            if (particles.Count > 3000) return;
            Vector3 origin = position + normal * HU;
            Vector3 light = WorldLight(origin);
            var bright = new Color(light.x, light.y, light.z);
            int shards = RI(2, 4);
            for (int i = 0; i < shards; i++)
            {
                var p = Add(Kind.Fleck, "fleck_glass" + RI(1, 2), origin);
                if (p == null) break;
                p.die = RF(2.5f, 5f);
                p.vel = (normal + RandomVector(-.8f, .8f)) * RF(1f, 300f);
                p.startSize = p.endSize = RI(2, 6) * RF(.5f, 1.5f);
                p.roll = RF(0f, 360f); p.rollDelta = RF(-360f, 360f);
                p.color = bright;
                p.gravity = 800f;
                p.collisionDampen = .3f;
                p.collide = true;
            }
            for (int i = 0; i < 4; i++)
            {
                var p = Add(Kind.RocketSmoke, "particle_noisesphere", origin);
                if (p == null) return;
                p.die = RF(.1f, .25f);
                p.vel = (normal + RandomVector(-.8f, .8f)) * RF(8f, 32f);
                p.color = new Color(64f / 255f, 64f / 255f, 92f / 255f);
                p.startSize = RI(1, 4); p.endSize = p.startSize * 8f;
                p.startAlpha = 1f;
                p.nearMin = 4f; p.nearMax = 16f;
                p.roll = RI(0, 360); p.rollDelta = RF(-1f, 1f);
            }
        }

        class Arc
        {
            public string sprite;
            public Transform from, to;
            public Vector3 start, end;
            public float life, age, startWidth, endWidth, amplitude, brightness, rolled = -1f;
            public Vector2[] noise;
        }

        readonly List<Arc> arcs = new List<Arc>();

        // TE_BEAMTESLA. widths and amplitude are hl2 units, and a transform wins over its point.
        public void TeslaBeam(string sprite, Vector3 start, Vector3 end, float life, float startWidth, float endWidth, float amplitude,
            int segments, float brightness = 1f, Transform from = null, Transform to = null)
        {
            if (arcs.Count >= 128) arcs.RemoveAt(0);
            arcs.Add(new Arc
            {
                sprite = sprite, start = start, end = end, from = from, to = to, life = Mathf.Max(.01f, life), startWidth = startWidth,
                endWidth = endWidth, amplitude = amplitude, brightness = brightness, noise = new Vector2[Mathf.Clamp(segments, 2, 64) + 1]
            });
        }

        // Noise() from beamdraw.cpp
        static void RollNoise(Vector2[] noise, int from, int to, float scale)
        {
            int mid = (from + to) / 2;
            if (mid == from) return;
            noise[mid] = (noise[from] + noise[to]) * .5f + new Vector2(RF(-scale, scale), RF(-scale, scale));
            RollNoise(noise, from, mid, scale * .5f);
            RollNoise(noise, mid, to, scale * .5f);
        }

        void DrawArcs(Vector3 camPos)
        {
            foreach (var arc in arcs)
            {
                var bucket = arc.sprite == "lgtning" ? LightningBucket() : B(arc.sprite);
                if (bucket == null) continue;
                if (arc.rolled < 0f || arc.age - arc.rolled > .05f)
                {
                    arc.rolled = arc.age;
                    RollNoise(arc.noise, 0, arc.noise.Length - 1, 1f);
                }
                Vector3 a = arc.from ? arc.from.position : arc.start, b = arc.to ? arc.to.position : arc.end;
                Vector3 along = b - a;
                if (along.sqrMagnitude < 1e-8f) continue;
                VectorVectors(along.normalized, out Vector3 right, out Vector3 up);
                int segments = arc.noise.Length - 1;
                float reach = Mathf.Min(arc.amplitude * HU, along.magnitude * .25f);
                float fade = arc.brightness * (1f - arc.age / arc.life);
                var color = new Color(fade, fade, fade, 1f);

                Vector3 Point(int i) => a + along * ((float)i / segments) + (right * arc.noise[i].x + up * arc.noise[i].y) * reach;
                Vector3 last = Point(0), lastSide = Vector3.zero;
                for (int i = 1; i <= segments; i++)
                {
                    Vector3 next = Point(i);
                    Vector3 side = Vector3.Cross(next - last, next - camPos).normalized;
                    if (i == 1) lastSide = side;
                    float w0 = Mathf.Lerp(arc.startWidth, arc.endWidth, (i - 1f) / segments) * .5f * HU;
                    float w1 = Mathf.Lerp(arc.startWidth, arc.endWidth, (float)i / segments) * .5f * HU;
                    float v0 = (i - 1f) / segments, v1 = (float)i / segments;
                    Push(bucket, last - lastSide * w0, last + lastSide * w0, next + side * w1, next - side * w1,
                        UV(1f, v0), UV(0f, v0), UV(0f, v1), UV(1f, v1), color, Vector3.Distance(camPos, next) / HU);
                    last = next;
                    lastSide = side;
                }
            }
        }

        void Glow(string sprite, Vector3 at, float startSize, float endSize, float alpha, float life)
        {
            var p = Add(Kind.Simple, sprite, at);
            if (p == null) return;
            p.die = life;
            p.startSize = startSize; p.endSize = endSize;
            p.startAlpha = alpha;
            p.nearMin = 2f; p.nearMax = 8f;
            p.roll = RI(0, 360);
        }

        // C_EntityDissolve::DrawModel, one hitbox of it. scale runs .75 to 1 as it burns.
        public void DissolveGlow(Vector3 position, float radiusHU, float scale)
        {
            var p = Add(Kind.Simple, "spark", position + RandomVector(-radiusHU, radiusHU) * HU);
            if (p == null) return;
            p.vel = new Vector3(RF(-4f, 4f), RF(16f, 64f), RF(-4f, 4f));
            p.die = RF(.4f, .5f);
            p.startSize = RF(4f, 6f) * scale;
            p.startAlpha = 1f;
            p.nearMin = 2f; p.nearMax = 8f;
            p.roll = RI(0, 360); p.rollDelta = RF(-8f, 8f);
            Glow("combinemuzzle2", position, Mathf.Max(10f, radiusHU) * scale, 0f, .5f, .15f);
        }

        // C_EntityDissolve::BuildTeslaEffect
        public void DissolveArc(Vector3 origin, float yaw, bool random, System.Predicate<Collider> ignore = null)
        {
            Vector3 dir = Vector3.up;
            RaycastHit hit = default;
            bool struck = false;
            for (int tries = 0; tries < 4 && !struck; tries++)
            {
                dir = random ? RandomVector(-1f, 1f) : Quaternion.Euler(0f, yaw, 0f) * Vector3.forward + Vector3.up * RF(-1f, 1f);
                if (dir.sqrMagnitude < 1e-4f) dir = Vector3.up;
                struck = Physics.Raycast(origin, dir.normalized, out hit, dir.magnitude * 192f * HU, collisionMask, QueryTriggerInteraction.Ignore)
                    && (ignore == null || !ignore(hit.collider));
            }
            Vector3 end = struck ? hit.point : origin + dir * (192f * HU);
            if (struck && Visible(end))
            {
                Vector3 flash = end + hit.normal * (2f * HU);
                EnergySplash(flash, hit.normal);
                Glow("tesla_glow", flash, RF(6f, 13f), 6f, 1f, RF(.5f, 1f));
            }
            TeslaBeam("lgtning", origin, end, RF(.25f, 1f), RF(8f, 14f), 1f, 24f, 18);
        }

        // CWeaponPhysCannon::DoEffectLaunch
        public void GravGunLaunch(Transform muzzle, Vector3 end)
        {
            if (!muzzle) return;
            Vector3 start = muzzle.position, dir = (end - start).normalized;
            TeslaBeam("orangelight1", start, end, .1f, 12.8f, 6.4f, 2f, 16, 1f, muzzle);
            GaussExplosion(end - dir * (4f * HU), RandomVector(-1f, 1f));
            // valve grows it to 128, but that is on a viewmodel. in vr it would cover your whole face.
            Glow("orangecore2", start, 6.4f, 24f, 1f, .1f);
        }

        public void GravGunHold(Transform prong, Transform muzzle)
        {
            if (prong && muzzle)
                TeslaBeam("orangelight1", prong.position, muzzle.position, .1f, RF(2f, 4f), .5f, RF(8f, 16f), 12, .5f, prong, muzzle);
        }

        public class BoltGlow
        {
            public Transform follow;
            public Vector3 direction;
            internal Vector3 last;
            internal float moved;
            internal bool Removed;
            public void Remove() => Removed = true;
        }

        readonly List<BoltGlow> boltGlows = new List<BoltGlow>();

        public BoltGlow CreateBoltGlow(Transform follow, Vector3 direction)
        {
            var glow = new BoltGlow { follow = follow, direction = direction, last = follow.position };
            boltGlows.Add(glow);
            return glow;
        }

        void UpdateBoltGlows()
        {
            boltGlows.RemoveAll(glow => glow.Removed || !glow.follow);
            foreach (var glow in boltGlows)
            {
                Vector3 at = glow.follow.position;
                glow.moved = (at - glow.last).magnitude / HU;
                if (glow.moved > .01f) glow.direction = (at - glow.last).normalized;
                glow.last = at;
            }
        }

        // C_CrossbowBolt::DrawModel. twenty halos so close together they look like one hot streak.
        void DrawBoltGlows(Vector3 camPos, Vector3 camFwd, Vector3 camRight, Vector3 camUp)
        {
            if (boltGlows.Count == 0 || B("muzzleflash1") is not { } bucket) return;
            foreach (var glow in boltGlows)
            {
                if (!glow.follow || glow.Removed) continue;
                float step = Mathf.Min(Mathf.Clamp(glow.moved, 0f, 32f) * .5f, 4f);
                if (step <= 0f) continue;
                for (int i = 0; i < 20; i++)
                {
                    Vector3 at = glow.follow.position + glow.direction * ((24f - step * i) * HU);
                    float bright = Remap(i, 5f, 11f, .25f, .05f);
                    DrawSpriteTangentSpace(bucket, at, 6f, new Color(bright, bright, bright, 1f), camPos, camRight, camUp, Vector3.Dot(at - camPos, camFwd) / HU);
                }
            }
        }

        // the bolt's own sprite once it's stuck in something.
        public void BoltStuck(Vector3 position, bool sparks)
        {
            if (sparks) Sparks(position, 1, 1, Vector3.zero);
            Glow("light_glow02", position, 12.8f, 12.8f, .5f, 3f);
        }

        // c_citadel_effects.cpp, env_citadel_energy_core.
        public class EnergyCore
        {
            public enum State { Off, Charging, Discharging }
            public Transform follow;
            public float scale = 1f;
            public bool noParticles;
            public State Current { get; private set; }
            public bool Removed { get; private set; }
            internal float began = float.NegativeInfinity, duration, emit;

            public void Charge(float warmUp) => Set(State.Charging, warmUp);
            public void Discharge() => Set(State.Discharging, 0f);
            public void Stop(float coolDown) => Set(State.Off, coolDown);
            public void Remove() => Removed = true;

            void Set(State state, float time)
            {
                Current = state;
                duration = time;
                began = Time.time;
            }
        }

        readonly List<EnergyCore> cores = new List<EnergyCore>();

        public EnergyCore CreateEnergyCore(Transform follow, float scale)
        {
            var core = new EnergyCore { follow = follow, scale = scale };
            cores.Add(core);
            return core;
        }

        void UpdateCores(float dt)
        {
            cores.RemoveAll(core => core.Removed || !core.follow);
            foreach (var core in cores)
            {
                // valve does one of these a frame and lets the frame rate decide how bright it is.
                core.emit = Mathf.Min(core.emit + dt * 60f, 4f);
                float done = core.duration > 0f ? Mathf.Clamp01((Time.time - core.began) / core.duration) : 0f;
                for (; core.emit >= 1f; core.emit -= 1f) EmitCore(core, done);
            }
        }

        void EmitCore(EnergyCore core, float done)
        {
            Vector3 at = core.follow.position, forward = core.follow.forward;
            if (core.Current == EnergyCore.State.Discharging)
            {
                float size = 8f * core.scale;
                CoreSprite("strider_muzzle", at, forward * 32f, 128f / 255f, size * 2f, size * 4f, .2f);
                CoreSprite("combinemuzzle2", at, forward * 32f, 100f / 255f, size, size * 2f, .2f);
                CoreSprite("combinemuzzle2", at, forward * 64f, 100f / 255f, size * 2f, 0f, .2f);
                if (!core.noParticles) CoreDust(core, "combinemuzzle2_dark", 4, core.scale, 2f * core.scale, 2f, 1f);
                return;
            }

            // stopped for good, or never started.
            float amount = done;
            if (core.Current == EnergyCore.State.Off)
            {
                if (core.duration <= 0f || done >= 1f) return;
                amount = 1f - done;
            }
            else if (amount > 0f)
            {
                float size = 4f * core.scale * amount;
                for (int i = 0; i < 2; i++) CoreSprite("strider_muzzle", at, Vector3.zero, 1f, size * (i + 1), size * (i + 1) * 2f, .1f);
            }
            if (!core.noParticles && amount > 0f) CoreDust(core, "strider_muzzle", (int)(4f * amount), amount, 4f, 8f, amount);
        }

        void CoreSprite(string sprite, Vector3 at, Vector3 velocity, float bright, float startSize, float endSize, float life)
        {
            var p = Add(Kind.Simple, sprite, at);
            if (p == null) return;
            p.vel = velocity;
            p.die = life;
            p.color = new Color(bright, bright, bright);
            p.startAlpha = bright;
            p.startSize = Mathf.Min(255f, startSize); p.endSize = Mathf.Min(255f, endSize);
            p.nearMin = 4f; p.nearMax = 16f;
            p.roll = RI(0, 360);
        }

        void CoreDust(EnergyCore core, string sprite, int count, float reach, float spread, float rise, float bright)
        {
            var body = core.follow;
            for (int i = 0; i < count; i++)
            {
                float ahead = RF(4f * reach, 64f * reach);
                float wide = Remap(ahead, 4f * reach, 64f * reach, 6f, 1f) * spread;
                Vector3 offset = body.forward * ahead + body.right * RF(-wide, wide) + body.up * RF(-wide, wide);
                var p = Add(Kind.Attractor, sprite, body.position + offset * HU);
                if (p == null) return;
                p.target = body.position;
                p.vel = Vector3.up * rise;
                p.die = .5f;
                p.color = new Color(bright, bright, bright);
                p.startAlpha = bright;
                p.startSize = RF(1f, 2f);
                p.nearMin = 2f; p.nearMax = 8f;
                p.roll = RI(0, 360);
            }
        }

        class Overlay { public Vector3 pos; public float life, horz, vert; }
        readonly List<Overlay> overlays = new List<Overlay>();

        public void Explosion(Vector3 position, float magnitude)
        {
            overlays.Add(new Overlay { pos = position, horz = 0.05f, vert = 0.025f });
            CreateBaseExplosion(position, magnitude);
        }

        // RPGShotDownCallback
        public void RocketShotDown(Vector3 position) =>
            overlays.Add(new Overlay { pos = position, horz = 0.01f, vert = 0.005f });

        // HelicopterMegaBomb. only the fireball, no smoke and no debris.
        public void MegaBomb(Vector3 position)
        {
            overlays.Add(new Overlay { pos = position, horz = 0.05f, vert = 0.025f });
            GetForceDirection(position, 100f, out Vector3 direction, out _);
            Fireballs(position, direction, 0.7f);
        }

        // One env_fire emission step (client/c_fire_smoke.cpp: env_fire_* particle systems, baked into one emitter).
        public void Fire(Vector3 position, float heightHU, float scale, bool smoke, bool glow, bool plasma)
        {
            float strength = Mathf.Clamp01(scale);
            if (strength <= .01f || heightHU <= 0f) return;
            float height = Mathf.Max(16f, heightHU * strength);
            float radius = Mathf.Max(8f, height * .22f);
            Color warm = plasma ? new Color(.55f, .8f, 1f) : new Color(1f, .72f, .38f);
            int flames = Mathf.Clamp(1 + (int)(height / 56f), 1, 5);
            for (int i = 0; i < flames; i++)
            {
                var p = Add(Kind.Simple, "fire_cloud2", position + new Vector3(RF(-radius, radius), RF(0f, height * .3f), RF(-radius, radius)) * HU);
                if (p == null) break;
                p.die = RF(.32f, .55f);
                p.vel = new Vector3(RF(-8f, 8f), height * RF(.5f, .9f) / p.die, RF(-8f, 8f));
                p.color = Color.Lerp(warm, new Color(1f, .92f, .7f), RF(0f, .35f));
                p.startAlpha = RF(.55f, .85f); p.endAlpha = 0f;
                p.startSize = Mathf.Clamp(height * RF(.28f, .42f), 10f, 110f);
                p.endSize = Mathf.Min(255f, p.startSize * RF(1.3f, 1.8f));
                p.roll = RI(0, 360); p.rollDelta = RF(-24f, 24f);
            }
            if (RI(0, 3) == 0)
            {
                var e = Add(Kind.Fleck, RI(0, 1) == 0 ? "fire_embers1" : "fire_embers2",
                    position + new Vector3(RF(-radius, radius), RF(height * .2f, height * .7f), RF(-radius, radius)) * HU);
                if (e != null)
                {
                    e.die = RF(.6f, 1.4f);
                    e.vel = new Vector3(RF(-18f, 18f), RF(48f, 110f), RF(-18f, 18f));
                    e.color = warm; e.startAlpha = 1f; e.endAlpha = 0f;
                    e.startSize = Mathf.Clamp(height * RF(.03f, .06f), 2f, 8f); e.endSize = 0f;
                    e.roll = RI(0, 360); e.rollDelta = RF(-90f, 90f);
                }
            }
            if (smoke && height > 20f)
            {
                var s = Add(Kind.Smoke, "particle_smokegrenade",
                    position + new Vector3(RF(-radius * .6f, radius * .6f), height * RF(.7f, 1f), RF(-radius * .6f, radius * .6f)) * HU);
                if (s != null)
                {
                    s.die = RF(1.1f, 1.8f);
                    s.vel = new Vector3(RF(-10f, 10f), RF(36f, 70f), RF(-10f, 10f));
                    s.color = new Color(.22f, .21f, .2f);
                    s.startAlpha = RF(.25f, .45f); s.endAlpha = 0f;
                    s.startSize = Mathf.Clamp(height * RF(.25f, .4f), 12f, 90f);
                    s.endSize = Mathf.Min(255f, s.startSize * RF(2f, 2.8f));
                    s.roll = RI(0, 360); s.rollDelta = RF(-18f, 18f);
                }
            }
            if (glow && (plasma || RF(0f, 1f) < .5f))
            {
                var g = Add(Kind.Simple, "yellowflare_noz", position + Vector3.up * (height * .35f * HU));
                if (g != null)
                {
                    g.die = .18f; g.glowDeath = Time.time + .18f;
                    g.color = plasma ? new Color(.55f, .8f, 1f) : new Color(1f, .58f, .24f);
                    g.startAlpha = .55f * strength; g.endAlpha = 0f;
                    g.startSize = Mathf.Clamp(height * .5f, 12f, 90f); g.endSize = 0f;
                    g.roll = RI(0, 360);
                }
            }
        }

        void GetForceDirection(Vector3 origin, float magnitude, out Vector3 direction, out float force)
        {
            Vector3[] d = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up, Vector3.down };
            direction = Vector3.zero;
            force = 1f;
            for (int i = 0; i < 6; i++)
            {
                float fraction = Physics.Raycast(origin, d[i], out RaycastHit hit, magnitude * HU, collisionMask, QueryTriggerInteraction.Ignore)
                    ? hit.distance / (magnitude * HU) : 1f;
                force += 1f - fraction;
                direction += -d[i] * (1f - fraction);
            }
            if (direction == Vector3.zero)
            {
                direction = Vector3.up;
                force = 2f;
            }
            direction.Normalize();
        }

        static float ScaleForceByDeviation(Vector3 deviant, Vector3 source, float spread, ref float force)
        {
            if (deviant == Vector3.zero || source == Vector3.zero) return 1f;
            float dot = spread * Mathf.Abs(Vector3.Dot(source, deviant));
            force *= dot;
            return dot;
        }

        static float ScaleForceByDeviation(Vector3 deviant, Vector3 source, float spread)
        {
            float unused = 1f;
            return ScaleForceByDeviation(deviant, source, spread, ref unused);
        }

        Vector3 WorldLight(Vector3 pos)
        {
            LightProbes.GetInterpolatedProbe(pos, null, out SphericalHarmonicsL2 sh);
            var res = new Color[1];
            sh.Evaluate(new[] { Vector3.up }, res);
            Color c = res[0];
            if (c.maxColorComponent < 0.01f)
                c = RenderSettings.ambientLight.linear;

            Light sun = RenderSettings.sun;
            if (sun == null)
            {
                foreach (var l in Light.GetLights(LightType.Directional, 0))
                    if (l.isActiveAndEnabled && (sun == null || l.intensity > sun.intensity)) sun = l;
            }
            if (sun != null && sun.isActiveAndEnabled)
            {
                Vector3 toSun = -sun.transform.forward;
                float ndotl = Mathf.Max(0f, toSun.y);
                if (ndotl > 0f && !Physics.Raycast(pos, toSun, 200f, collisionMask, QueryTriggerInteraction.Ignore))
                    c += sun.color.linear * (sun.intensity * ndotl);
            }

            if (QualitySettings.activeColorSpace == ColorSpace.Linear) c = c.gamma;
            return new Vector3(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b));
        }

        void CreateBaseExplosion(Vector3 origin, float magnitude)
        {
            GetForceDirection(origin, magnitude, out Vector3 direction, out float force);

            force = Mathf.Clamp(force, 2f, 2f);
            float spread = 1f - (0.15f * force);

            Vector3 worldLight = WorldLight(origin + direction * (32f * HU));
            float luminosity = (worldLight.x * 0.30f + worldLight.y * 0.59f + worldLight.z * 0.11f) * 255f;

            Color LitColor()
            {
                int n = RI((int)(luminosity * 0.5f), (int)luminosity);
                return new Color(UC(worldLight.x * n) / 255f, UC(worldLight.y * n) / 255f, UC(worldLight.z * n) / 255f);
            }

            for (int i = 0; i < 4; i++)
            {
                var p = Add(Kind.Explosion, "particle_noisesphere", origin);
                if (p == null) break;
                p.nearMin = 64f; p.nearMax = 128f;
                p.die = RF(2f, 3f);
                p.vel = (RandomVector(-spread, spread) + direction * RF(1f, 6f)).normalized;
                float fForce = RF(1f, 750f) * force;
                ScaleForceByDeviation(p.vel, direction, spread, ref fForce);
                p.vel *= fForce;
                p.color = LitColor();
                p.startSize = 72f; p.endSize = 144f;
                p.startAlpha = 1f; p.endAlpha = 0f;
                p.roll = RI(0, 360); p.rollDelta = RF(-2f, 2f);
            }

            for (int i = 0; i < 8; i++)
            {
                var p = Add(Kind.Explosion, "particle_noisesphere", origin + RandomVector(-16f, 16f) * HU);
                if (p == null) break;
                p.nearMin = 64f; p.nearMax = 128f;
                p.die = RF(0.5f, 1f);
                p.vel = (RandomVector(-spread, spread) + direction * RF(1f, 6f)).normalized;
                float fForce = RF(1f, 2000f) * force;
                ScaleForceByDeviation(p.vel, direction, spread, ref fForce);
                p.vel *= fForce;
                p.color = LitColor();
                p.startSize = RI(32, 64); p.endSize = UC(p.startSize * 2f);
                p.startAlpha = UC(RF(128f, 255f)) / 255f; p.endAlpha = 0f;
                p.roll = RI(0, 360); p.rollDelta = RF(-8f, 8f);
            }

            const int numRingSprites = 32;
            float flIncr = 2f * Mathf.PI / numRingSprites;
            float flYaw = 0f;
            for (int i = 0; i < numRingSprites; i++)
            {
                flYaw += flIncr;
                Vector3 forward = new Vector3(Mathf.Cos(flYaw), 0f, Mathf.Sin(flYaw));
                Vector3 offset = origin + (RandomVector(-4f, 4f) + forward * RF(8f, 16f)) * HU;
                var p = Add(Kind.Explosion, "particle_noisesphere", offset);
                if (p == null) break;
                p.nearMin = 64f; p.nearMax = 128f;
                p.die = RF(0.5f, 1.5f);
                p.vel = forward;
                float fForce = RF(500f, 2000f) * force;
                ScaleForceByDeviation(p.vel, p.vel, spread, ref fForce);
                p.vel *= fForce;
                p.color = LitColor();
                p.startSize = RI(16, 32); p.endSize = UC(p.startSize * 4f);
                p.startAlpha = UC(RF(16f, 32f)) / 255f; p.endAlpha = 0f;
                p.roll = RI(0, 360); p.rollDelta = RF(-8f, 8f);
            }

            for (int i = 0; i < 16; i++)
            {
                var p = Add(Kind.Explosion, RI(0, 1) == 0 ? "fire_embers1" : "fire_embers2", origin + RandomVector(-32f, 32f) * HU);
                if (p == null) break;
                p.nearMin = 64f; p.nearMax = 128f;
                p.die = RF(2f, 3f);
                p.vel = (RandomVector(-spread * 2f, spread * 2f) + direction).normalized;
                float fForce = RF(1f, 400f);
                float vDev = ScaleForceByDeviation(p.vel, direction, spread);
                p.vel *= fForce * (16f * (vDev * vDev * 0.5f));
                float c = RI(192, 255) / 255f;
                p.color = new Color(c, c, c);
                p.startSize = Mathf.Clamp(UC(RI(8, 16) * vDev), 4, 32);
                p.endSize = p.startSize;
                p.startAlpha = 1f; p.endAlpha = 0f;
                p.roll = RI(0, 360); p.rollDelta = RF(-8f, 8f);
            }

            Fireballs(origin, direction, spread);

            int numSparks = RI(8, 16);
            for (int i = 0; i < numSparks; i++)
            {
                var p = Add(Kind.Trail, "fire_cloud2", origin);
                if (p == null) break;
                p.die = RF(0.1f, 0.15f);
                Vector3 dir = (RandomVector(-1f, 1f) + direction).normalized;
                p.width = RF(2f, 16f);
                p.length = RF(0.05f, 0.1f);
                p.vel = dir * RF(1500f, 2500f);
                p.gravity = 200f;
                p.velocityDampen = 8f;
            }

            int numFlecks = RI(16, 32);
            for (int i = 0; i < numFlecks; i++)
            {
                Vector3 offset = origin + direction * (16f * HU) + RandomVector(-8f, 8f) * HU;
                var p = Add(Kind.Fleck, RI(0, 1) == 0 ? "fleck_cement1" : "fleck_cement2", offset);
                if (p == null) break;
                p.die = 3f;
                Vector3 dir = (direction + RandomVector(-1f, 1f)).normalized;
                p.startSize = p.endSize = RI(1, 3);
                float fForce = RF(64f, 256f) * (4f - p.startSize);
                float fDev = ScaleForceByDeviation(dir, direction, 0.8f);
                p.vel = dir * (fForce * (16f * (fDev * fDev * 0.5f)));
                p.roll = RF(0f, 360f);
                p.rollDelta = RF(0f, 360f);
                float g = Mathf.Min(1f, 0.25f * RF(0.5f, 1.5f));
                p.color = new Color(UC(g * 255f) / 255f, UC(g * 255f) / 255f, UC(g * 255f) / 255f);
                p.gravity = 800f;
                p.collisionDampen = 0.5f;
                p.collide = true;
            }
        }

        void Fireballs(Vector3 origin, Vector3 direction, float spread)
        {
            const int numFireballs = 32;
            for (int i = 0; i < numFireballs; i++)
            {
                var p = Add(Kind.Explosion, "fire_cloud2", origin + RandomVector(-48f, 48f) * HU);
                if (p == null) break;
                p.nearMin = 64f; p.nearMax = 128f;
                p.die = RF(0.2f, 0.4f);
                p.vel = (RandomVector(-spread * 0.75f, spread * 0.75f) + direction).normalized;
                float fForce = RF(400f, 800f);
                float vDev = ScaleForceByDeviation(p.vel, direction, spread);
                p.vel *= fForce * (16f * (vDev * vDev * 0.5f));
                float c = RI(128, 255) / 255f;
                p.color = new Color(c, c, c);
                p.startSize = Mathf.Clamp(UC(RI(32, 85) * vDev), 32, 85);
                p.endSize = (int)(p.startSize * 1.5f);
                p.startAlpha = 1f; p.endAlpha = 0f;
                p.roll = RI(0, 360); p.rollDelta = RF(-16f, 16f);
            }
        }

        const int NUM_AR2_EXPLOSION_PARTICLES = 70;
        const float AR2_DUST_RADIUS = 240f;
        const float AR2_DUST_LIFETIME = 4f;
        const float AR2_DUST_LIFETIME_DELTA = 6f;
        const float AR2_DUST_SPEED = 10000f;
        const float AR2_DUST_ALPHA = 0.5f;
        const float AR2_DUST_FADE_IN_TIME = 0.25f;
        static readonly Color AR2DustColor1 = new Color(0.35f, 0.345f, 0.33f);
        static readonly Color AR2DustColor2 = new Color(0.75f, 0.75f, 0.7f);

        public void HunterDamage(Vector3 origin, Vector3 normal)
        {
            for (int i = 0; i < 32; i++)
            {
                bool first = RI(0, 1) == 0;
                string material = first ? "fleck_antlion1" : "fleck_antlion2";
                bool fallback = B(material) == null;
                if (fallback) material = first ? "fleck_cement1" : "fleck_cement2";
                var p = Add(Kind.Fleck, material, origin + RandomVector(-32, 32) * HU);
                if (p == null) return;
                if (fallback) p.color = new Color(.68f, .55f, .3f);
                p.die = RF(2, 3);
                p.vel = (normal + RandomVector(-1, 1)) * RF(50, 400);
                p.startSize = p.endSize = RI(3, 8);
                p.roll = RF(0, 360);
                p.rollDelta = RF(-800, 800);
                p.gravity = 600;
                p.collisionDampen = .2f;
                p.collide = true;
            }
        }

        public void Dust(Vector3 vecOrigin, Vector3 vecDirection, float flSize, float flSpeed)
        {
            int count = Mathf.Clamp((int)(flSize * .5f), 1, 32);
            float speed = flSpeed < 0 ? 1 : Mathf.Min(48, flSpeed * .1f);
            Color light = RenderSettings.ambientLight;
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = RandomVector(-flSize * .25f, flSize * .25f) + vecDirection * flSize;
                var p = Add(Kind.Simple, "particle_noisesphere", vecOrigin + offset * HU);
                if (p == null) return;
                p.die = RF(.4f, 1);
                p.vel = vecDirection * (RF(speed * .5f, speed) * i);
                p.vel.y = 0;
                float c = RI(48, 64);
                p.color = new Color((c + 16 + light.r * c) / 255, (c + 8 + light.g * c) / 255, (c + light.b * c) / 255);
                p.startAlpha = RI(64, 128) / 255f;
                p.startSize = RI(2, 8);
                p.endSize = RI(24, 48);
                p.roll = RI(0, 360);
                p.rollDelta = RF(-.5f, .5f);
            }
        }

        public void AR2DustCloud(Vector3 vCenter)
        {
            int nParticles = 0;
            for (int i = 0; i < NUM_AR2_EXPLOSION_PARTICLES; i++)
            {
                for (int iTest = 0; iTest < 3; iTest++)
                {
                    Vector3 startPos = vCenter + RandomVector(-1f, 1f).normalized * (AR2_DUST_RADIUS * HU);
                    Vector3 endPos = vCenter + RandomVector(-1f, 1f).normalized * (AR2_DUST_RADIUS * HU);
                    Vector3 seg = endPos - startPos;
                    if (!Physics.Raycast(startPos, seg.normalized, out RaycastHit hit, seg.magnitude, collisionMask, QueryTriggerInteraction.Ignore))
                        continue;

                    Vector3 direction = hit.point - vCenter;
                    float dist = Mathf.Min(direction.magnitude / HU, AR2_DUST_RADIUS);
                    direction.Normalize();
                    float falloffMul = Mathf.Pow(1f - dist / AR2_DUST_RADIUS, 2f);
                    Vector3 reflection = (direction - 2f * Vector3.Dot(direction, hit.normal) * hit.normal).normalized;

                    var p = Add(Kind.Dust, "particle_noisesphere", hit.point);
                    if (p == null) return;
                    p.dist = 8f;
                    p.vel = reflection * AR2_DUST_SPEED * falloffMul;
                    p.life = -dist / 13031.5f - 0.1f;
                    p.roll = RF(0f, Mathf.PI * 2f);
                    p.rollDelta = RF(-1f, 1f) * 0.4f;
                    p.dwell = AR2_DUST_LIFETIME + RF(0f, AR2_DUST_LIFETIME_DELTA);
                    nParticles++;
                    break;
                }
            }

            for (int i = nParticles; i < NUM_AR2_EXPLOSION_PARTICLES; i++)
            {
                Vector3 randVec = RandomVector(-1f, 1f).normalized;
                Vector3 endPos = vCenter + randVec * (AR2_DUST_RADIUS / 4f * HU);
                float dist = Mathf.Min(AR2_DUST_RADIUS / 4f + RF(0f, AR2_DUST_RADIUS / 4f), AR2_DUST_RADIUS);
                float falloffMul = Mathf.Pow(1f - dist / (AR2_DUST_RADIUS / 2f), 2f);

                var p = Add(Kind.Dust, "particle_noisesphere", endPos);
                if (p == null) return;
                p.dist = 8f;
                p.vel = randVec * AR2_DUST_SPEED * falloffMul;
                p.life = -dist / 13031.5f - 0.1f;
                p.roll = RF(0f, Mathf.PI * 2f);
                p.rollDelta = RF(-1f, 1f) * 4f;
                p.dwell = 0.5f * (AR2_DUST_LIFETIME + RF(0f, AR2_DUST_LIFETIME_DELTA));
            }
        }

        public class SmokeTrail
        {
            public Transform follow;
            public float spawnRate = 48f, particleLifetime = 2.5f;
            public Color startColor = new Color(0.25f, 0.25f, 0.25f);
            public float startSize = 24f, endSize = 128f, spawnRadius = 4f;
            public float minSpeed = 8f, maxSpeed = 64f, opacity = 0.2f;
            public float minDirectedSpeed, maxDirectedSpeed;
            public bool emit = true;
            public float stopEmitTime;
            public bool Removed { get; internal set; }
            internal float timer;
            internal Vector3 lastPos;
            internal bool hasLast;

            public void SetLifetime(float lifetime) => stopEmitTime = lifetime < 0f ? 0f : Time.time + lifetime;

            public void Remove() => Removed = true;
        }

        readonly List<SmokeTrail> smokeTrails = new List<SmokeTrail>();

        public SmokeTrail CreateSmokeTrail(Transform follow = null)
        {
            var t = new SmokeTrail { follow = follow };
            smokeTrails.Add(t);
            return t;
        }

        void UpdateSmokeTrails(float dt)
        {
            for (int i = smokeTrails.Count - 1; i >= 0; i--)
            {
                var t = smokeTrails[i];
                if ((t.stopEmitTime != 0f && t.stopEmitTime <= Time.time) || Destroyed(t.follow))
                    t.Removed = true;
                if (t.Removed)
                {
                    smokeTrails.RemoveAt(i);
                    continue;
                }
                UpdateSmoke(t, dt);
            }
        }

        void UpdateSmoke(SmokeTrail s, float dt)
        {
            if (s.follow == null || dt <= 0f)
            {
                s.hasLast = false;
                return;
            }

            Vector3 origin = s.follow.position;
            Vector3 absVel = s.hasLast ? (origin - s.lastPos) / dt / HU : Vector3.zero;
            s.lastPos = origin;
            s.hasLast = true;

            if (!s.emit || s.spawnRate <= 0f)
                return;

            Vector3 vecOrigin = origin - absVel * (dt * HU);
            float interval = 1f / s.spawnRate;
            s.timer += dt;
            while (s.timer >= interval)
            {
                s.timer -= interval;
                float fldt = dt - s.timer;
                Vector3 offset = vecOrigin + RandomVector(-s.spawnRadius, s.spawnRadius) * HU + absVel * (fldt * HU);

                var p = Add(Kind.Smoke, RI(0, 1) == 0 ? "particle_smokegrenade" : "particle_noisesphere", offset);
                if (p == null) return;
                p.nearMin = 64f; p.nearMax = 128f;
                p.die = s.particleLifetime;
                p.vel = RandomVector(-1f, 1f) * RF(s.minSpeed, s.maxSpeed) + absVel;
                p.vel += s.follow.forward * RF(s.minDirectedSpeed, s.maxDirectedSpeed);

                float flMaxVal = Mathf.Max(s.startColor.r, s.startColor.g, s.startColor.b);
                float jitter = RF(-0.2f, 0.2f);
                Color oc = new Color(
                    Mathf.Clamp01(s.startColor.r + s.startColor.r / flMaxVal * jitter),
                    Mathf.Clamp01(s.startColor.g + s.startColor.g / flMaxVal * jitter),
                    Mathf.Clamp01(s.startColor.b + s.startColor.b / flMaxVal * jitter));
                p.color = new Color(UC(oc.r * 255f) / 255f, UC(oc.g * 255f) / 255f, UC(oc.b * 255f) / 255f);
                p.startSize = UC(s.startSize);
                p.endSize = UC(s.endSize);
                p.startAlpha = UC(Mathf.Clamp01(RF(s.opacity * 0.75f, s.opacity * 1.25f)) * 255f) / 255f;
                p.endAlpha = 0f;
                p.roll = RI(0, 360);
                p.rollDelta = RF(-1f, 1f);
            }
        }

        public class RocketTrail
        {
            public Transform follow;
            public float spawnRate = 10f, particleLifetime = 5f;
            public Color startColor = new Color(0.5f, 0.5f, 0.5f), endColor = new Color(0f, 0f, 0f);
            public float opacity = 0.5f;
            public float minSpeed = 2f, maxSpeed = 4f;
            public float startSize = 35f, endSize = 55f, spawnRadius = 2f;
            public float flareScale = 1.5f;
            public bool emit = true, bDamaged;
            public float stopEmitTime;
            public bool Removed { get; internal set; }
            internal Vector3 lastPos;
            internal bool hasLast;

            public void SetLifetime(float lifetime) => stopEmitTime = lifetime < 0f ? 0f : Time.time + lifetime;
            public void SetEmit(bool value) => emit = value;
            public void Remove() => Removed = true;
        }

        readonly List<RocketTrail> rocketTrails = new List<RocketTrail>();

        public RocketTrail CreateRocketTrail(Transform follow = null)
        {
            var t = new RocketTrail { follow = follow };
            if (follow != null) { t.lastPos = follow.position; t.hasLast = true; }
            rocketTrails.Add(t);
            return t;
        }

        void UpdateRocketTrails(float dt)
        {
            for (int i = rocketTrails.Count - 1; i >= 0; i--)
            {
                var t = rocketTrails[i];
                bool stopped = t.stopEmitTime != 0f && t.stopEmitTime <= Time.time;
                if (stopped || t.Removed || Destroyed(t.follow) || t.follow == null)
                {
                    rocketTrails.RemoveAt(i);
                    continue;
                }
                if (dt <= 0f) continue;

                Vector3 origin = t.follow.position;
                Vector3 forward = t.follow.forward;

                float flScale = RF(t.flareScale - 0.5f, t.flareScale + 0.5f);
                Vector3 back = -forward;
                for (int k = 1; k < 9; k++)
                {
                    Vector3 offset = origin + back * (k * 2f * t.flareScale * HU);
                    var p = Add(Kind.Simple, "muzzleflash" + RI(1, 4), offset);
                    if (p == null) break;
                    p.die = Mathf.Max(0.01f, Time.deltaTime * 1.5f);
                    p.vel = Vector3.zero;
                    p.color = Color.white;
                    p.startAlpha = 1f; p.endAlpha = 128f / 255f;
                    p.startSize = UC(RF(5f, 6f) * (12 - k) / 9f * flScale);
                    p.endSize = p.startSize;
                    p.roll = RI(0, 360);
                    p.rollDelta = 0f;
                }

                if (!t.hasLast) { t.lastPos = origin; t.hasLast = true; }
                Vector3 moveDiff = origin - t.lastPos;
                float moveLength = moveDiff.magnitude / HU;
                if (moveLength > 1e-4f) moveDiff /= moveDiff.magnitude;

                if (t.emit)
                {
                    int numPuffs = t.startSize > 0f ? Mathf.FloorToInt(moveLength / (t.startSize * 0.5f)) : 0;
                    if (numPuffs > 50) numPuffs = 50;
                    if (numPuffs > 0)
                    {
                        float step = moveLength / numPuffs;
                        for (int k = 1; k < numPuffs + 1; k++)
                        {
                            Vector3 offset = t.lastPos + moveDiff * (step * k * HU);
                            var p = Add(Kind.RocketSmoke, RI(0, 1) == 0 ? "particle_smokegrenade" : "particle_noisesphere", offset);
                            if (p == null) break;
                            p.nearMin = 64f; p.nearMax = 128f;
                            p.die = t.particleLifetime + RF(t.particleLifetime * 0.9f, t.particleLifetime * 1.1f);
                            p.vel = RandomVector(-1f, 1f) * RF(t.minSpeed, t.maxSpeed);
                            Color oc = t.startColor * RF(0.75f, 1.25f);
                            p.color = new Color(Mathf.Clamp01(UC(oc.r * 255f) / 255f), Mathf.Clamp01(UC(oc.g * 255f) / 255f), Mathf.Clamp01(UC(oc.b * 255f) / 255f));
                            p.startSize = UC(t.startSize * RF(0.75f, 1.25f));
                            p.endSize = UC(t.endSize * RF(1f, 1.25f));
                            p.startAlpha = UC(Mathf.Clamp(RF(t.opacity * 0.75f, t.opacity * 1.25f), 0f, 1f) * 255f) / 255f;
                            p.endAlpha = 0f;
                            p.roll = RI(0, 360);
                            p.rollDelta = RF(-8f, 8f);
                        }
                    }
                }

                if (t.bDamaged)
                {
                    for (int k = 0; k < 8; k++)
                    {
                        Vector3 offset = RandomVector(-8f, 8f) * HU + origin;
                        var p = Add(Kind.Simple, "flamelet" + RI(1, 4), offset);
                        if (p == null) break;
                        p.die = 0.25f;
                        p.vel = RandomVector(-1f, 1f) * RF(32f, 128f);
                        Color oc = t.startColor * RF(0.75f, 1.25f);
                        p.color = new Color(Mathf.Clamp01(UC(oc.r * 255f) / 255f), Mathf.Clamp01(UC(oc.g * 255f) / 255f), Mathf.Clamp01(UC(oc.b * 255f) / 255f));
                        p.startSize = 8f;
                        p.endSize = 32f;
                        p.startAlpha = 1f; p.endAlpha = 0f;
                        p.roll = RI(0, 360);
                        p.rollDelta = RF(-8f, 8f);
                    }
                }

                t.lastPos = origin;
            }
        }

        public class FireTrail
        {
            public Transform follow;
            public float lifetime;
            public bool Removed { get; internal set; }
            internal Vector3 lastPos;
            internal bool hasLast;

            public void SetLifetime(float seconds) => lifetime = seconds < 0f ? 0f : Time.time + seconds;
            public void Remove() => Removed = true;
        }

        readonly List<FireTrail> fireTrails = new List<FireTrail>();

        public FireTrail CreateFireTrail(Transform follow)
        {
            var t = new FireTrail { follow = follow };
            fireTrails.Add(t);
            return t;
        }

        static readonly string[] Flamelets = { "flamelet1", "flamelet2", "flamelet3", "flamelet4", "flamelet5" };

        void UpdateFireTrails()
        {
            for (int i = fireTrails.Count - 1; i >= 0; i--)
            {
                var t = fireTrails[i];
                if (Destroyed(t.follow)) t.Removed = true;
                if (t.Removed || t.follow == null) { if (t.Removed) fireTrails.RemoveAt(i); continue; }

                Vector3 origin = t.follow.position;
                if (!t.hasLast) { t.lastPos = origin; t.hasLast = true; }
                if (t.lifetime != 0f && t.lifetime <= Time.time) { t.lastPos = origin; continue; }

                const float STARTSIZE = 8f, PARTICLE_LIFETIME = 0.075f, MIN_SPEED = 32f, MAX_SPEED = 64f;
                Vector3 moveDiff = (origin - t.lastPos) / HU;
                float moveLength = moveDiff.magnitude;
                if (moveLength > 0f) moveDiff /= moveLength;
                int numPuffs = Mathf.Clamp((int)(moveLength / (STARTSIZE / 2f)), 1, 32);
                float step = moveLength / numPuffs;

                for (int n = 1; n < numPuffs + 1; n++)
                {
                    Vector3 offset = t.lastPos + (moveDiff * (step * n) + RandomVector(-4f, 4f)) * HU;
                    var p = Add(Kind.Smoke, Flamelets[RI(0, 4)], offset);
                    if (p == null) break;
                    p.nearMin = 64f; p.nearMax = 128f;
                    p.die = 0.5f;
                    p.vel = new Vector3(RF(0f, 1f), RF(0f, 1f), RF(0f, 1f)) * RF(MIN_SPEED, MAX_SPEED);
                    p.vel.y += 50f;
                    p.color = Color.white;
                    p.startSize = STARTSIZE * 2f; p.endSize = STARTSIZE * 0.5f;
                    p.startAlpha = 1f; p.endAlpha = 0f;
                    p.roll = 0f; p.rollDelta = RF(-16f, 16f);
                }

                var s = Add(Kind.Smoke, RI(0, 1) == 0 ? "particle_smokegrenade" : "particle_noisesphere",
                    origin + RandomVector(-STARTSIZE * 0.5f, STARTSIZE * 0.5f) * HU);
                if (s != null)
                {
                    s.nearMin = 64f; s.nearMax = 128f;
                    s.die = PARTICLE_LIFETIME * 10f + RF(PARTICLE_LIFETIME * 0.75f, PARTICLE_LIFETIME * 1.25f);
                    s.vel = new Vector3(RF(0f, 1f), RF(0f, 1f), RF(0f, 1f)) * RF(MIN_SPEED, MAX_SPEED);
                    s.vel.y += RF(50f, 100f);
                    s.color = new Color(UC(127.5f) / 255f, UC(122.5f) / 255f, UC(102.5f) / 255f);
                    s.startSize = UC(16f * RF(0.75f, 1.25f)); s.endSize = UC(s.startSize * 2.5f);
                    s.startAlpha = 64f / 255f; s.endAlpha = 0f;
                    s.roll = RI(0, 360); s.rollDelta = RF(-16f, 16f);
                }

                t.lastPos = origin;
            }
        }

        public enum PlayerMuzzle { SMG1, Pistol, Shotgun, Magnum357, Combine }

        const float OneFrame = 1f / 45f;

        public void PlayerMuzzleFlash(Transform aim, PlayerMuzzle type)
        {
            if (aim == null) return;
            switch (type)
            {
                case PlayerMuzzle.SMG1: LocalFlash(aim, "muzzleflash", 4, RF(1.25f, 1.5f), 8f, 6, 0.025f); break;
                case PlayerMuzzle.Combine: CombineFlashPlayer(aim); break;
                case PlayerMuzzle.Shotgun: WorldFlash(aim, RF(1.25f, 1.5f), 8f, 0.0001f); break;
                case PlayerMuzzle.Magnum357:
                    MuzzleSmoke(aim, RF(0.5f, 1f), RF(8f, 64f), 8f, RF(-0.5f, 0.5f));
                    WorldFlash(aim, RF(1.25f, 1.5f), 8f, 0.01f);
                    break;
                case PlayerMuzzle.Pistol:
                    if (RI(0, 3) != 0) MuzzleSmoke(aim, RF(0.25f, 0.5f), RF(48f, 64f), 4f, RF(-0.1f, 0.1f));
                    WorldFlash(aim, RF(1f, 1.25f), 4f, 0.01f);
                    break;
            }
            if (type == PlayerMuzzle.Combine) return;
            float radius = RI(32, 64);
            var l = AllocLight(aim.position, new Color(1f, 192f / 255f, 64f / 255f), radius, radius / 0.05f, Time.time + 0.05f, 4f);
            l.follow = aim;
        }

        void LocalFlash(Transform aim, string sprite, int variants, float flScale, float step, int sizeTop, float die)
        {
            for (int i = 1; i < 6; i++)
            {
                var p = Add(Kind.Simple, sprite + RI(1, variants), aim.InverseTransformPoint(aim.position + aim.forward * (i * step * flScale * HU)));
                if (p == null) return;
                p.space = aim;
                p.die = Mathf.Max(die, OneFrame);
                p.color = new Color(1f, 1f, (200 + RI(0, 55)) / 255f);
                p.startAlpha = 1f; p.endAlpha = 1f;
                p.startSize = UC(RF(6f, 8f) * (sizeTop + 2 - i) / 6f * flScale); p.endSize = p.startSize;
                p.roll = RI(0, 360); p.rollDelta = 0f;
            }
        }

        void CombineFlashPlayer(Transform aim)
        {
            float flScale = RF(2f, 2.25f);
            for (int i = 1; i < 6; i++)
            {
                var p = Add(Kind.Simple, RI(1, 2) == 1 ? "combinemuzzle1" : "combinemuzzle2",
                    aim.InverseTransformPoint(aim.position + aim.forward * (i * 8f * flScale * HU)));
                if (p == null) return;
                p.space = aim;
                p.die = Mathf.Max(0.025f, OneFrame);
                p.color = new Color(1f, 1f, (200 + RI(0, 55)) / 255f);
                p.startAlpha = 1f; p.endAlpha = 1f;
                p.startSize = UC(RF(6f, 8f) * (12 - i) / 12f * flScale); p.endSize = p.startSize;
                p.roll = RI(0, 360); p.rollDelta = 0f;
            }
            var c = Add(Kind.Simple, RI(1, 2) == 1 ? "combinemuzzle1" : "combinemuzzle2", Vector3.zero);
            if (c == null) return;
            c.space = aim;
            c.die = Mathf.Max(0.025f, OneFrame);
            c.startAlpha = RI(64, 128) / 255f; c.endAlpha = 32f / 255f;
            c.startSize = RF(10f, 16f); c.endSize = c.startSize;
            c.roll = RI(0, 360); c.rollDelta = 0f;
        }

        void WorldFlash(Transform aim, float flScale, float step, float die)
        {
            Vector3 origin = aim.position, forward = aim.forward;
            for (int i = 1; i < 6; i++)
            {
                var p = Add(Kind.Simple, "muzzleflash" + RI(1, 4), origin + forward * (i * step * flScale * HU));
                if (p == null) return;
                p.die = Mathf.Max(die, OneFrame);
                p.color = new Color(1f, 1f, (200 + RI(0, 55)) / 255f);
                p.startAlpha = 1f; p.endAlpha = 1f;
                p.startSize = UC(RF(6f, 8f) * (8 - i) / 6f * flScale); p.endSize = p.startSize;
                p.roll = RI(0, 360); p.rollDelta = 0f;
            }
        }

        void MuzzleSmoke(Transform aim, float die, float speed, float grow, float rollDelta)
        {
            var p = Add(Kind.Simple, "particle_smokegrenade", aim.position + aim.forward * (8f * HU));
            if (p == null) return;
            p.die = die;
            p.vel = aim.forward * speed + Vector3.up * RF(4f, 16f);
            float c = RI(200, 255) / 255f;
            p.color = new Color(c, c, c);
            p.startAlpha = RI(64, 128) / 255f; p.endAlpha = 0f;
            p.startSize = RI(2, 4); p.endSize = p.startSize * grow;
            p.roll = RI(0, 360); p.rollDelta = rollDelta;
        }

        // c_strider.cpp, MuzzleFlash_Strider. Keep the moving spokes in attachment space.
        public void StriderMuzzleFlash(Transform attachment, Vector3 dir)
        {
            if (!attachment || dir.sqrMagnitude < 1e-6f) return;
            dir.Normalize();
            VectorVectors(dir, out var right, out var up);
            float scale = RF(3f, 4f);
            Burst(dir, true);
            Burst(right - up, false);
            Burst(-right - up, false);
            Burst(up, false);

            var glow = Add(Kind.Simple, "strider_muzzle", Vector3.zero)
                ?? Add(Kind.Simple, "combinemuzzle1", Vector3.zero);
            if (glow != null)
            {
                glow.space = attachment;
                glow.die = RF(0.3f, 0.4f);
                glow.startAlpha = 1f;
                glow.startSize = UC(scale * RF(12f, 16f));
                glow.roll = RI(0, 360);
            }

            float radius = RI(100, 150);
            AllocLight(attachment.position, new Color(64f / 255f, 128f / 255f, 1f),
                radius, radius / 0.05f, Time.time + 0.1f, 5f).follow = attachment;

            void Burst(Vector3 axis, bool front)
            {
                Vector3 local = attachment.InverseTransformVector(axis);
                Vector3 velocity = local * RF(400f, 600f) * (front ? 1f : 0.25f);
                Vector3 step = local * (scale * HU * (front ? 2f : 1f));
                int length = front ? 12 : 8;
                for (int i = 1; i < length; i++)
                {
                    var p = Add(Kind.Simple, RI(1, 2) == 1 ? "combinemuzzle1" : "combinemuzzle2", step * i);
                    if (p == null) return;
                    p.space = attachment;
                    p.vel = velocity;
                    p.die = front ? 0.1f : 0.2f;
                    p.startAlpha = 1f;
                    float size = front ? RF(6f, 8f) / 9f : RF(2f, 4f) / 4f;
                    p.startSize = p.endSize = UC(size * (length - i) * scale);
                    p.roll = RI(0, 360);
                }
            }
        }

        public void ChopperMuzzleFlash(Transform attachment, Vector3 dir)
        {
            if (attachment == null) return;
            dir = dir.normalized;
            float flScale = RF(2.5f, 4.5f);
            for (int i = 1; i < 7; i++)
            {
                Vector3 world = attachment.position + dir * (i * 2f * flScale * HU);
                var p = Add(Kind.Simple, RI(1, 2) == 1 ? "combinemuzzle1" : "combinemuzzle2", attachment.InverseTransformPoint(world));
                if (p == null) return;
                p.space = attachment;
                p.die = RF(0.05f, 0.1f);
                p.color = Color.white;
                p.startAlpha = 1f; p.endAlpha = 128f / 255f;
                p.startSize = UC(RF(6f, 8f) * (10 - i) / 7f * flScale);
                p.endSize = p.startSize;
                p.roll = RI(0, 360); p.rollDelta = 0f;
            }
            float radius = RI(128, 256);
            var l = AllocLight(attachment.position, new Color(1f, 192f / 255f, 64f / 255f), radius, radius / 0.05f, Time.time + 0.1f, 4f);
            l.follow = attachment;
        }

        public void CombineMuzzleFlashNPC(Transform attachment)
        {
            if (attachment == null) return;
            float flScale = RF(1f, 1.5f), burstSpeed = RF(50f, 150f);
            Vector3 forward = attachment.forward, right = -attachment.right, up = attachment.up;

            for (int i = 1; i < 6; i++)
            {
                var p = Add(Kind.Simple, RI(1, 2) == 1 ? "combinemuzzle1" : "combinemuzzle2",
                    attachment.InverseTransformPoint(attachment.position + forward * (i * 2f * flScale * HU)));
                if (p == null) return;
                p.space = attachment;
                p.die = 0.1f;
                p.vel = attachment.InverseTransformDirection(forward) * burstSpeed;
                p.startAlpha = 1f; p.endAlpha = 0f;
                p.startSize = UC(RF(6f, 8f) * (7.5f - i) / 6f * flScale); p.endSize = p.startSize;
                p.roll = RI(0, 360);
            }

            Vector3[] fans = { (right + up).normalized, -(right + up).normalized, up };
            foreach (var dir in fans)
                for (int i = 1; i < 4; i++)
                {
                    var p = Add(Kind.Simple, RI(1, 2) == 1 ? "combinemuzzle1" : "combinemuzzle2",
                        attachment.InverseTransformPoint(attachment.position + dir * (i * flScale * HU)));
                    if (p == null) return;
                    p.space = attachment;
                    p.die = 0.2f;
                    p.vel = attachment.InverseTransformDirection(dir) * (burstSpeed * 0.25f);
                    p.startAlpha = 1f; p.endAlpha = 0f;
                    p.startSize = UC(RF(2f, 4f) * (6 - i) / 3f * flScale); p.endSize = p.startSize;
                    p.roll = RI(0, 360);
                }

            var c = Add(Kind.Simple, "combinemuzzle1", Vector3.zero);
            if (c == null) return;
            c.space = attachment;
            c.die = RF(0.3f, 0.4f);
            c.startAlpha = 1f; c.endAlpha = 0f;
            c.startSize = flScale * RF(12f, 16f); c.endSize = 0f;
            c.roll = RI(0, 360);

            float radius = RI(32, 128);
            var l = AllocLight(attachment.position, new Color(64f / 255f, 128f / 255f, 1f), radius, radius / 0.05f, Time.time + 0.05f, 4f);
            l.follow = attachment;
        }

        public void Smoke(Vector3 origin, float scale = 2.5f, int numParticles = 4)
        {
            for (int i = 0; i < numParticles; i++)
            {
                var p = Add(Kind.Simple, "particle_smokegrenade", origin);
                if (p == null) return;
                Vector3 v = new Vector3(RF(-.5f, .5f), RF(-.5f, .5f) + 1f, RF(-.5f, .5f)).normalized * RF(16f, 32f);
                v.y += RF(4f, 16f);
                p.vel = v;
                float c = RI(20, 35) / 255f;
                p.color = new Color(c, c, c);
                p.startAlpha = 1f; p.endAlpha = 0f;
                p.startSize = RI(4, 8) * scale; p.endSize = p.startSize * 2f;
                p.die = RF(.5f, 1f);
                p.roll = RI(0, 360); p.rollDelta = RF(-4f, 4f);
            }
        }

        // client/c_steamjet.cpp:269-299 and 397-426: steam puffs travel along the jet, grow and fade with a sine envelope.
        public void Steam(Vector3 origin, Vector3 direction, float speed, float spread, float startSize, float endSize,
            float life, float rollSpeed, Color color, float alpha)
        {
            if (life <= 0f) return;
            direction = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.up;
            Vector3 right, up;
            if (Mathf.Abs(direction.y) > 0.99f)
            {
                right = Vector3.right;
                up = Vector3.forward;
            }
            else
            {
                right = Vector3.Cross(direction, Vector3.up).normalized;
                up = Vector3.Cross(right, direction).normalized;
            }
            var p = Add(Kind.RocketSmoke, "particle_smokegrenade", origin);
            if (p == null) return;
            p.vel = direction * speed + right * RF(-spread, spread) + up * RF(-spread, spread);
            p.die = life;
            p.startSize = startSize;
            p.endSize = endSize;
            p.color = color;
            p.startAlpha = alpha;
            p.endAlpha = 0f;
            p.roll = RI(0, 360);
            p.rollDelta = RF(-rollSpeed, rollSpeed);
        }

        public enum TracerType { Gunship, AR2, Helicopter, Airboat }

        class Tracer
        {
            public Transform follow;
            public Vector3 head, dir;
            public float travelled, length, scale, speed, tail;
            public bool ended;
        }

        readonly List<Tracer> tracers = new List<Tracer>();

        public void FollowTracer(Transform projectile, TracerType type)
        {
            if (projectile == null) return;
            var t = new Tracer { follow = projectile, head = projectile.position, dir = projectile.forward };
            switch (type)
            {
                case TracerType.Gunship: t.length = RF(128f, 256f); t.scale = 5f; break;
                case TracerType.AR2: t.length = RF(128f, 256f); t.scale = RF(0.5f, 1.5f); break;
                case TracerType.Helicopter: t.length = RF(256f, 384f); t.scale = 5f; break;
                case TracerType.Airboat: t.length = RF(256f, 384f); t.scale = 2f; break;
            }
            tracers.Add(t);
        }

        void UpdateTracers(float dt)
        {
            for (int i = tracers.Count - 1; i >= 0; i--)
            {
                var t = tracers[i];
                if (!t.ended)
                {
                    if (t.follow == null || !t.follow.gameObject.activeInHierarchy)
                    {
                        t.ended = true;
                        t.tail = Mathf.Min(t.length, t.travelled);
                    }
                    else
                    {
                        Vector3 delta = t.follow.position - t.head;
                        float d = delta.magnitude / HU;
                        if (d > 1e-4f)
                        {
                            t.dir = delta.normalized;
                            if (dt > 0f) t.speed = d / dt;
                        }
                        t.travelled += d;
                        t.head = t.follow.position;
                    }
                }
                else
                {
                    t.tail -= t.speed * dt;
                    if (t.tail <= 0f) tracers.RemoveAt(i);
                }
            }
        }

        void DrawTracers(Camera cam, Vector3 camPos, Vector3 camFwd)
        {
            var b = B("gunshiptracer");
            if (b == null) return;
            float halfScreen = cam.pixelWidth * 0.5f;
            foreach (var t in tracers)
            {
                float behind = t.ended ? t.tail : Mathf.Min(t.length, t.travelled);
                if (behind <= 0f) continue;
                Vector3 vecEnd = t.head, vecStart = t.head - t.dir * (behind * HU);
                float fOffset = behind / (t.length != 0f ? t.length : 0.01f);

                Vector3 cross = Vector3.Cross(vecEnd - vecStart, vecEnd - camPos).normalized;
                float zCoord = Vector3.Dot(vecStart - camPos, camFwd) / HU;
                if (zCoord <= 0f) zCoord = 0.01f;
                float flScreenSpaceWidth = t.scale * halfScreen / zCoord;
                float flAlpha, flScale;
                if (flScreenSpaceWidth < 0.5f)
                {
                    flAlpha = Mathf.Clamp(Mathf.LerpUnclamped(0.3f, 1f, (flScreenSpaceWidth - 0.25f) / 1.75f), 0.25f, 1f);
                    flScale = 0.5f * zCoord / halfScreen;
                }
                else
                {
                    flAlpha = 1f;
                    flScale = t.scale;
                }

                float depth = Vector3.Dot((vecStart + vecEnd) * 0.5f - camPos, camFwd) / HU;
                for (int pass = 0; pass < 2; pass++)
                {
                    float w = (pass == 0 ? flScale : flScale * 2f) * HU;
                    float v = (int)((pass == 0 ? 255f : 64f) * flAlpha) / 255f;
                    Push(b, vecStart - cross * w, vecStart + cross * w, vecEnd + cross * w, vecEnd - cross * w,
                        UV(1f, 0f), UV(0f, 0f), UV(0f, fOffset), UV(1f, fOffset), new Color(v, v, v, 1f), depth);
                }
            }
        }

        public void GunshipMuzzleEffect(Vector3 origin)
        {
            var p = Add(Kind.Simple, "gunshipmuzzle", origin);
            if (p == null) return;
            p.die = 0.15f;
            p.color = Color.white;
            p.startSize = UC(RF(40f, 50f));
            p.endSize = p.startSize;
            p.roll = RI(0, 360);
            p.rollDelta = 0.15f;
            p.startAlpha = 1f; p.endAlpha = 1f;
        }

        public void Ricochet(Vector3 pos, Vector3 normal)
        {
            if (normal.sqrMagnitude < 1e-6f) normal = Vector3.up;
            normal.Normalize();
            if (Physics.CheckSphere(pos + normal * 0.06f, 0.03f, collisionMask, QueryTriggerInteraction.Ignore)
                && !Physics.CheckSphere(pos - normal * 0.06f, 0.03f, collisionMask, QueryTriggerInteraction.Ignore))
                normal = -normal;
            Sparks(pos + normal * 0.01f, 1, 1, normal);
        }

        // FX_MetalSpark
        public void MetalSparks(Vector3 pos, Vector3 direction, Vector3 normal, int scale = 1)
        {
            Vector3 offset = pos + normal * HU;
            int numSparks = RI(4, 8) * (scale * 2);
            for (int i = 0; i < numSparks; i++)
            {
                var p = Add(Kind.Trail, "spark", offset);
                if (p == null) return;
                p.die = scale > 1 && i % 3 == 0 ? RF(0.15f, 0.25f) : RF(0.05f, 0.1f);
                float spread = RF(0f, 2f);
                Vector3 dir = (direction + RandomVector(-0.5f * spread, 0.5f * spread)).normalized;
                p.width = RF(1f, 4f);
                p.length = RF(0.025f, 0.1f);
                p.vel = dir * RF(128f * (2f - spread), 512f * (2f - spread));
                p.gravity = 400f;
                p.velocityDampen = 8f;
            }

            var g = Add(Kind.Simple, "yellowflare_noz", offset);
            if (g == null) return;
            g.die = 0.1f; g.glowDeath = Time.time + 0.1f; g.visibility = Visible(offset) ? 1f : 0f;
            g.startAlpha = 1f; g.endAlpha = 0f;
            g.startSize = RI(24, 28); g.endSize = 0f;
            g.roll = RI(0, 360);
        }

        internal class VortChargeArc
        {
            public Transform hand;
            public Vector3 end;
            public float born, seed, life = 0.5f;
        }

        internal class VortBeamBlast
        {
            public Vector3 pos;
            public float born, duration = 0.45f, scale;
        }

        internal class VortDispelWave
        {
            public Vector3 pos;
            public float born, duration = 0.55f, radius;
        }

        public class VortigauntFX
        {
            internal HL2FXLibrary lib;
            internal Transform leftHand, rightHand;
            internal bool glow, beam, heal;
            internal float glowStart, glowNext, beamStart, healStart, healNext;
            internal Transform healHand, healTarget;
            internal Vector3 beamEnd;
            internal readonly List<VortChargeArc> arcs = new List<VortChargeArc>();
            internal readonly List<VortBeamBlast> blasts = new List<VortBeamBlast>();
            internal readonly List<VortDispelWave> waves = new List<VortDispelWave>();

            public void StartGlow(Transform left, Transform right)
            {
                leftHand = left;
                rightHand = right;
                if (glow) return;
                glow = true;
                glowStart = Time.time;
                glowNext = 0f;
            }

            public void StopGlow() => glow = false;

            public void AddArc(Transform hand, Vector3 end)
            {
                if (hand == null) return;
                arcs.Add(new VortChargeArc { hand = hand, end = end, born = Time.time, seed = Random.Range(0f, 50f) });
            }

            public void ClearArcs() => arcs.Clear();

            public void StartBeam(Transform left, Transform right, Vector3 end)
            {
                leftHand = left;
                rightHand = right;
                beamEnd = end;
                beam = true;
                beamStart = Time.time;
            }

            public void StopBeam() => beam = false;

            public void StartHeal(Transform hand, Transform target)
            {
                healHand = hand;
                healTarget = target;
                heal = hand != null && target != null;
                healStart = Time.time;
                healNext = Time.time;
            }

            public void StopHeal() => heal = false;

            public void Dispel(Vector3 origin, float radius)
            {
                if (lib != null) lib.SpawnVortDispel(this, origin, radius);
            }

            public void Blast(Vector3 origin)
            {
                if (lib != null) lib.SpawnVortBlast(this, origin);
            }

            public void Clear()
            {
                glow = false;
                beam = false;
                heal = false;
                healHand = null;
                healTarget = null;
                arcs.Clear();
                blasts.Clear();
                waves.Clear();
            }
        }

        readonly List<VortigauntFX> vortFX = new List<VortigauntFX>();

        public VortigauntFX CreateVortigauntFX()
        {
            var fx = new VortigauntFX { lib = this };
            vortFX.Add(fx);
            return fx;
        }

        public void ReleaseVortigauntFX(VortigauntFX fx)
        {
            if (fx != null) vortFX.Remove(fx);
        }

        void SpawnVortDispel(VortigauntFX fx, Vector3 origin, float radius)
        {
            fx.waves.Add(new VortDispelWave { pos = origin + Vector3.up * 0.05f, born = Time.time, radius = radius });
            AllocLight(origin + Vector3.up * 0.5f, new Color(.55f, 1f, .35f), 280f, 560f, Time.time + 0.5f, 4f);
            for (int i = 0; i < 16; i++)
            {
                Vector3 dir = Quaternion.Euler(0, i * 22.5f, 0) * Vector3.forward;
                var p = Add(Kind.Simple, RI(0, 1) == 0 ? "vortigaunt_swirl_03" : "vortigaunt_swirl_04", origin + dir * (40f * HU));
                if (p == null) break;
                p.die = RF(0.22f, 0.42f);
                p.vel = dir * RF(220f, 420f) + Vector3.up * RF(20f, 80f);
                p.startSize = UC(RF(12f, 24f));
                p.endSize = UC(p.startSize * 2f);
                p.startAlpha = 1f;
                p.endAlpha = 0f;
                p.roll = RI(0, 360);
                p.rollDelta = RF(-300f, 300f);
                p.color = new Color(.6f, 1f, .42f);
            }
        }

        void SpawnVortBlast(VortigauntFX fx, Vector3 origin)
        {
            float scale = RF(1f, 1.5f);
            fx.blasts.Add(new VortBeamBlast { pos = origin, born = Time.time, scale = scale });
            AllocLight(origin, new Color(.55f, 1f, .35f), 180f * scale, 380f, Time.time + 0.45f, 3.5f);
            for (int i = 0; i < 10; i++)
            {
                var p = Add(Kind.Simple, RI(0, 1) == 0 ? "vortigaunt_swirl_03" : "vortigaunt_swirl_04", origin);
                if (p == null) break;
                p.die = RF(0.12f, 0.3f);
                p.vel = RandomVector(-80f, 80f);
                p.startSize = UC(RF(12f, 28f) * scale);
                p.endSize = UC(p.startSize * 2f);
                p.startAlpha = 1f;
                p.endAlpha = 0f;
                p.roll = RI(0, 360);
                p.rollDelta = RF(-360f, 360f);
                p.color = new Color(.65f, 1f, .45f);
            }
            var glowP = Add(Kind.Simple, "vortigaunt_glow_08", origin);
            if (glowP != null)
            {
                glowP.die = 0.25f;
                glowP.startSize = UC(45f * scale);
                glowP.endSize = UC(90f * scale);
                glowP.startAlpha = 1f;
                glowP.endAlpha = 0f;
                glowP.roll = RI(0, 360);
                glowP.color = new Color(.65f, 1f, .45f);
            }
        }

        void EmitVortGlow(Transform hand)
        {
            if (hand == null) return;
            Vector3 local = new Vector3(RF(-8f, 8f), RF(-4f, 12f), RF(-8f, 8f)) * HU;
            string mat = RI(0, 2) switch { 0 => "vortigaunt_swirl_03", 1 => "vortigaunt_swirl_04", _ => "vortigaunt_glow_06" };
            var p = Add(Kind.Simple, mat, local);
            if (p == null) return;
            p.space = hand;
            p.die = RF(0.12f, 0.3f);
            p.vel = RandomVector(-30f, 30f);
            p.startSize = UC(RF(9f, 22f));
            p.endSize = UC(p.startSize * 2.2f);
            p.startAlpha = 1f;
            p.endAlpha = 0f;
            p.roll = RI(0, 360);
            p.rollDelta = RF(-240f, 240f);
            p.color = new Color(.55f, 1f, .35f);
        }

        void UpdateVortigauntFX(float dt)
        {
            float now = Time.time;
            for (int i = 0; i < vortFX.Count; i++)
            {
                var fx = vortFX[i];
                if (fx.glow && now >= fx.glowNext)
                {
                    fx.glowNext = now + 0.035f;
                    EmitVortGlow(fx.leftHand);
                    EmitVortGlow(fx.rightHand);
                }
                fx.arcs.RemoveAll(a => Destroyed(a.hand) || now - a.born >= a.life);
                fx.blasts.RemoveAll(b => now - b.born >= b.duration);
                fx.waves.RemoveAll(w => now - w.born >= w.duration);
                if (fx.heal)
                {
                    if (Destroyed(fx.healHand) || Destroyed(fx.healTarget))
                    {
                        fx.heal = false;
                    }
                    else if (now >= fx.healNext)
                    {
                        fx.healNext = now + 0.08f;
                        Vector3 from = fx.healHand.position;
                        Vector3 to = fx.healTarget.position + Vector3.up;
                        float dur = 0.25f;
                        Vector3 delta = to - from;
                        var p = Add(Kind.Simple, RI(0, 1) == 0 ? "vortigaunt_swirl_03" : "vortigaunt_swirl_04", from);
                        if (p != null)
                        {
                            p.die = dur;
                            p.vel = delta / (HU * dur);
                            p.startSize = UC(RF(8f, 14f));
                            p.endSize = UC(RF(14f, 22f));
                            p.startAlpha = 1f;
                            p.endAlpha = 0f;
                            p.roll = RI(0, 360);
                            p.rollDelta = RF(-240f, 240f);
                            p.color = new Color(.55f, 1f, .35f);
                        }
                    }
                }
            }
        }

        Vector3 VortRibbonPoint(Vector3 start, Vector3 dir, float len, float t, float phase, float bulge)
        {
            Vector3 p = start + dir * (len * t);
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
            Vector3 up = Vector3.Cross(dir, Vector3.up);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.Cross(dir, Vector3.right);
            up.Normalize();
            Vector3 right = Vector3.Cross(dir, up).normalized;
            float amp = Mathf.Min(0.03f, len * 0.12f) * env + bulge * env;
            p += up * (Mathf.Sin(t * 18f + phase + Time.time * 28f) * amp);
            p += right * (Mathf.Cos(t * 13f + phase * 1.7f + Time.time * 22f) * amp * 0.6f);
            return p;
        }

        void DrawVortRibbon(Vector3 start, Vector3 end, Vector3 camPos, Vector3 camFwd, float widthHU, Color color,
            float phase, float bulge, float fade)
        {
            var b = B("vortigaunt_bendibeam");
            if (b == null) return;
            Vector3 delta = end - start;
            float len = delta.magnitude;
            if (len < 0.005f) return;
            Vector3 dir = delta / len;
            const int Segments = 14;
            float scroll = Time.time * -2.2f;
            float repeat = Mathf.Max(1f, len / 0.45f);
            for (int i = 0; i < Segments; i++)
            {
                float t0 = (float)i / Segments;
                float t1 = (float)(i + 1) / Segments;
                Vector3 p0 = VortRibbonPoint(start, dir, len, t0, phase, bulge);
                Vector3 p1 = VortRibbonPoint(start, dir, len, t1, phase, bulge);
                Vector3 tangent = (p1 - p0).normalized;
                Vector3 side0 = Vector3.Cross(tangent, camPos - p0);
                Vector3 side1 = Vector3.Cross(tangent, camPos - p1);
                if (side0.sqrMagnitude < 1e-8f) side0 = Vector3.Cross(tangent, camFwd);
                if (side1.sqrMagnitude < 1e-8f) side1 = Vector3.Cross(tangent, camFwd);
                side0.Normalize();
                side1.Normalize();
                float wid0 = widthHU * HU * (0.35f + 0.65f * Mathf.Sin(Mathf.PI * t0));
                float wid1 = widthHU * HU * (0.35f + 0.65f * Mathf.Sin(Mathf.PI * t1));
                float a = color.a * fade * (0.45f + 0.55f * Mathf.Sin(Mathf.PI * (t0 + t1) * 0.5f));
                Color c = new Color(color.r, color.g, color.b, a);
                float v0 = scroll + t0 * repeat;
                float v1 = scroll + t1 * repeat;
                Vector3 mid = (p0 + p1) * 0.5f;
                Push(b, p0 - side0 * wid0, p0 + side0 * wid0, p1 + side1 * wid1, p1 - side1 * wid1,
                    UV(0f, v0), UV(1f, v0), UV(1f, v1), UV(0f, v1), c, Vector3.Dot(mid - camPos, camFwd) / HU);
            }
        }

        void DrawVortigauntFX(Vector3 camPos, Vector3 camFwd, Vector3 camRight, Vector3 camUp)
        {
            float now = Time.time;
            var beamBucket = B("vortigaunt_bendibeam");
            var ringBucket = B("vortigaunt_vortring1");
            var glow06 = B("vortigaunt_glow_06");
            var glow08 = B("vortigaunt_glow_08");
            var swirl03 = B("vortigaunt_swirl_03");
            if (beamBucket == null && ringBucket == null && glow06 == null && glow08 == null && swirl03 == null) return;
            foreach (var fx in vortFX)
            {
                if (fx.glow || fx.heal)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(now * 26f);
                    if (fx.leftHand != null) DrawVortHandGlow(fx.leftHand.position, camPos, camFwd, camRight, camUp, glow06, glow08, swirl03, pulse);
                    if (fx.rightHand != null) DrawVortHandGlow(fx.rightHand.position, camPos, camFwd, camRight, camUp, glow06, glow08, swirl03, pulse);
                    if (fx.healHand != null) DrawVortHandGlow(fx.healHand.position, camPos, camFwd, camRight, camUp, glow06, glow08, swirl03, pulse);
                }
                if (fx.beam)
                {
                    if (fx.leftHand != null) DrawVortHandBeam(fx.leftHand.position, fx.beamEnd, camPos, camFwd, 0f);
                    if (fx.rightHand != null) DrawVortHandBeam(fx.rightHand.position, fx.beamEnd, camPos, camFwd, 3.1f);
                }
                if (fx.heal && fx.healHand != null && fx.healTarget != null)
                {
                    Vector3 start = fx.healHand.position;
                    Vector3 end = fx.healTarget.position + Vector3.up;
                    DrawVortHandBeam(start, end, camPos, camFwd, now * 4.5f);
                    if (glow06 != null) DrawSpriteTangentSpace(glow06, end, 24f + 8f * Mathf.Sin(now * 22f), new Color(.55f, 1f, .35f, .75f), camPos, camRight, camUp, Vector3.Dot(end - camPos, camFwd) / HU);
                }
                for (int i = 0; i < fx.waves.Count; i++)
                {
                    var wave = fx.waves[i];
                    float t = Mathf.Clamp01((now - wave.born) / wave.duration);
                    float fade = (1f - t) * (1f - t);
                    float waveRadius = Mathf.Lerp(48f, wave.radius, Mathf.Sqrt(t)) * HU;
                    Color color = new Color(.55f, 1f, .35f, fade);
                    if (glow06 != null) DrawSpriteTangentSpace(glow06, wave.pos + Vector3.up * 0.6f, 110f * fade, new Color(.6f, 1f, .45f, fade * .9f), camPos, camRight, camUp, Vector3.Dot(wave.pos - camPos, camFwd) / HU);
                    if (ringBucket != null) DrawSpriteTangentSpace(ringBucket, wave.pos + Vector3.up * 0.08f, Mathf.Lerp(80f, wave.radius * .9f, Mathf.Sqrt(t)), color, camPos, camRight, camUp, Vector3.Dot(wave.pos - camPos, camFwd) / HU);
                    for (int j = 0; j < 10; j++)
                    {
                        Vector3 dir = Quaternion.Euler(0, j * 36f + t * 90f, 0) * Vector3.forward;
                        Vector3 p = wave.pos + dir * waveRadius + Vector3.up * 0.12f;
                        if (swirl03 != null) DrawSpriteTangentSpace(swirl03, p, 42f * (1f - t * .35f), color, camPos, camRight, camUp, Vector3.Dot(p - camPos, camFwd) / HU);
                    }
                }
                for (int i = 0; i < fx.arcs.Count; i++)
                {
                    var a = fx.arcs[i];
                    if (a.hand == null) continue;
                    float t = Mathf.Clamp01((now - a.born) / a.life);
                    float fade = 1f - t;
                    Vector3 start = a.hand.position;
                    DrawVortRibbon(start, a.end, camPos, camFwd, 4.5f, new Color(.55f, 1f, .35f, 1f), a.seed, 0.12f, fade);
                    DrawVortRibbon(start, a.end, camPos, camFwd, 2f, new Color(.85f, 1f, .7f, 1f), a.seed + 2.3f, 0.1f, fade);
                    if (glow06 != null) DrawSpriteTangentSpace(glow06, a.end, 26f * fade, new Color(.55f, 1f, .35f, fade), camPos, camRight, camUp, Vector3.Dot(a.end - camPos, camFwd) / HU);
                }
                for (int i = 0; i < fx.blasts.Count; i++)
                {
                    var b = fx.blasts[i];
                    float t = Mathf.Clamp01((now - b.born) / b.duration);
                    float alpha = (1f - t) * (1f - t);
                    float scale = b.scale * (0.65f + 0.85f * t);
                    float depth = Vector3.Dot(b.pos - camPos, camFwd) / HU;
                    Color c = new Color(.55f, 1f, .35f, alpha);
                    if (ringBucket != null) DrawSpriteTangentSpace(ringBucket, b.pos, 70f * scale, c, camPos, camRight, camUp, depth);
                    if (glow08 != null) DrawSpriteTangentSpace(glow08, b.pos, 58f * scale, new Color(.65f, 1f, .45f, alpha * 0.9f), camPos, camRight, camUp, depth);
                    if (swirl03 != null) DrawSpriteTangentSpace(swirl03, b.pos, 42f * scale, new Color(.85f, 1f, .7f, alpha * 0.8f), camPos, camRight, camUp, depth);
                }
            }
        }

        void DrawVortHandBeam(Vector3 start, Vector3 end, Vector3 camPos, Vector3 camFwd, float phase)
        {
            DrawVortRibbon(start, end, camPos, camFwd, 11f, new Color(.45f, 1f, .25f, 0.38f), phase, 0f, 1f);
            DrawVortRibbon(start, end, camPos, camFwd, 5f, new Color(.7f, 1f, .5f, 1f), phase + 1.3f, 0f, 1f);
            DrawVortRibbon(start, end, camPos, camFwd, 2f, new Color(1f, 1f, .9f, 1f), phase + 2.1f, 0f, 1f);
        }

        void DrawVortHandGlow(Vector3 pos, Vector3 camPos, Vector3 camFwd, Vector3 camRight, Vector3 camUp,
            Bucket glow06, Bucket glow08, Bucket swirl03, float pulse)
        {
            float depth = Vector3.Dot(pos - camPos, camFwd) / HU;
            if (glow06 != null) DrawSpriteTangentSpace(glow06, pos, 26f + 12f * pulse, new Color(.55f, 1f, .35f, 0.9f), camPos, camRight, camUp, depth);
            if (glow08 != null) DrawSpriteTangentSpace(glow08, pos, 16f + 8f * pulse, new Color(.65f, 1f, .45f, 0.7f), camPos, camRight, camUp, depth);
            if (swirl03 != null) DrawSpriteTangentSpace(swirl03, pos, 18f + 8f * pulse, new Color(.8f, 1f, .65f, 0.75f), camPos, camRight, camUp, depth);
        }

        bool Visible(Vector3 pos)
        {
            Camera cam = Camera.main;
            if (cam == null) return true;
            Vector3 from = cam.transform.position;
            Vector3 d = pos - from;
            float len = d.magnitude;
            if (len < 0.05f) return true;
            return !Physics.Raycast(from, d / len, len - 0.05f, collisionMask, QueryTriggerInteraction.Ignore);
        }

        void OnEnable() { RenderPipelineManager.beginCameraRendering += OnBeginCamera; Camera.onPreCull += OnPreCullCamera; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= OnBeginCamera; Camera.onPreCull -= OnPreCullCamera; }

        void OnDestroy()
        {
            foreach (var b in buckets.Values)
                if (b.mesh != null) Destroy(b.mesh);
        }

        void Update()
        {
            float dt = Time.deltaTime;

            UpdateSmokeTrails(dt);
            UpdateRocketTrails(dt);
            UpdateFireTrails();
            UpdateCannons(dt);
            UpdateTracers(dt);
            UpdateVortigauntFX(dt);
            Simulate(dt);

            for (int i = discreetLines.Count - 1; i >= 0; i--)
            {
                var l = discreetLines[i];
                l.age += dt;
                if (l.age >= l.die) discreetLines.RemoveAt(i);
            }

            for (int i = fxQuads.Count - 1; i >= 0; i--)
            {
                var q = fxQuads[i];
                q.life += dt;
                q.yaw = (q.yaw + q.deltaYaw * dt) % 360f;
                if (q.life >= q.die) fxQuads.RemoveAt(i);
            }
            for (int i = fxLines.Count - 1; i >= 0; i--)
            {
                var l = fxLines[i];
                l.life += dt;
                l.start += l.startVel * dt;
                l.end += l.endVel * dt;
                if (l.life >= l.die) fxLines.RemoveAt(i);
            }
            foreach (var ring in rings) ring.age += dt;
            rings.RemoveAll(ring => ring.age >= ring.life);
            foreach (var arc in arcs) arc.age += dt;
            arcs.RemoveAll(arc => arc.age >= arc.life || Destroyed(arc.from) || Destroyed(arc.to));
            UpdateBoltGlows();
            UpdateCores(dt);
            for (int i = overlays.Count - 1; i >= 0; i--)
            {
                var o = overlays[i];
                o.life += dt;
                if (o.life >= 0.1f) { overlays.RemoveAt(i); continue; }
                o.horz += 16f * dt;
                o.vert += 16f * dt;
            }
            UpdateLights(dt);
        }

        int builtFrame = -1;
        Camera builtCamera;

        void OnBeginCamera(ScriptableRenderContext ctx, Camera cam) => Build(cam);
        void OnPreCullCamera(Camera cam) { if (GraphicsSettings.currentRenderPipeline == null) Build(cam); }

        void Build(Camera cam)
        {
            if (cam == null || (builtFrame == Time.frameCount && builtCamera == cam)) return;
            builtFrame = Time.frameCount;
            builtCamera = cam;

            Vector3 camPos = cam.transform.position;
            Vector3 camFwd = cam.transform.forward, camRight = cam.transform.right, camUp = cam.transform.up;
            foreach (var b in buckets.Values) b.quads.Clear();

            float Depth(Vector3 p) => Vector3.Dot(p - camPos, camFwd) / HU;

            foreach (var p in particles)
            {
                Vector3 pos = p.space != null ? p.space.TransformPoint(p.pos) : p.pos;
                if (p.kind == Kind.Bubble)
                    pos += new Vector3(1f, 0f, 1f) * (Mathf.Sin(p.vel.y + Time.time) * 10f * p.width * HU);
                float depth = Depth(pos);
                float t = p.die > 0f ? p.life / p.die : 0f;

                switch (p.kind)
                {
                    case Kind.Trail:
                        DrawTrail(p, pos, camPos, depth);
                        continue;
                    case Kind.Fleck:
                        Billboard(p.bucket, pos, p.color, 1f - t, p.startSize, p.roll, camRight, camUp, depth);
                        continue;
                    case Kind.Dust:
                        if (p.life < 0f) continue;
                        float lp = (p.life - AR2_DUST_FADE_IN_TIME) / p.dwell;
                        Color dc = AR2DustColor1 * (1f - lp) + AR2DustColor2 * lp;
                        float da = p.life < AR2_DUST_FADE_IN_TIME ? AR2_DUST_ALPHA * (p.life / AR2_DUST_FADE_IN_TIME) : AR2_DUST_ALPHA * (1f - lp);
                        da *= DistanceFade(depth, 50f, 150f);
                        Billboard(p.bucket, pos, dc, da, p.dist, p.roll, camRight, camUp, depth);
                        continue;
                }

                float alpha, size = p.startSize + (p.endSize - p.startSize) * t;
                Color col = p.color;
                if (p.kind == Kind.Smoke)
                {
                    alpha = p.startAlpha * Mathf.Sin(Mathf.PI * t);
                    col *= 1f - t;
                }
                else if (p.kind == Kind.RocketSmoke)
                {
                    alpha = p.startAlpha * Mathf.Sin(Mathf.PI * t);
                }
                else if (p.kind == Kind.Splash)
                {
                    // it falls back in instead of fading.
                    alpha = p.startAlpha * (1f - Mathf.Clamp01((p.clipY - pos.y) / (Mathf.Max(size, 1f) * 0.5f * HU)));
                }
                else if (p.kind == Kind.Attractor)
                {
                    alpha = p.startAlpha * Mathf.Sin(Mathf.PI * t);
                    size = p.startSize * Mathf.Sin(Mathf.PI * t);
                }
                else if (p.kind == Kind.Explosion)
                {
                    float ramp = Bias(1f - t, 0.25f);
                    alpha = ramp;
                    col *= ramp;
                }
                else
                {
                    alpha = p.startAlpha + (p.endAlpha - p.startAlpha) * t;
                }
                col.a = 1f;
                alpha *= DistanceFade(depth, p.nearMin, p.nearMax) * p.visibility;
                Billboard(p.bucket, pos, col, alpha, size, p.roll, camRight, camUp, depth);
            }

            foreach (var q in fxQuads)
            {
                float st = Bias(q.life / q.die, q.scaleBias);
                float scale = q.startScale + (q.endScale - q.startScale) * st;
                float at = Bias(q.life / q.die, q.alphaBias);
                float alpha = Mathf.Clamp01(q.startAlpha + (q.endAlpha - q.startAlpha) * at);

                VectorVectors(q.normal, out Vector3 vRight, out Vector3 vUp);
                float yaw = q.yaw * Mathf.Deg2Rad, yaw90 = (q.yaw + 90f) * Mathf.Deg2Rad;
                Vector3 rRight = vRight * Mathf.Cos(yaw) - vUp * Mathf.Sin(yaw);
                Vector3 rUp = vRight * Mathf.Cos(yaw90) - vUp * Mathf.Sin(yaw90);
                vRight = rRight * (scale * 0.5f * HU);
                vUp = rUp * (scale * 0.5f * HU);

                Color c = q.color; c.a = alpha;
                Push(q.bucket, q.origin + vRight - vUp, q.origin - vRight - vUp, q.origin - vRight + vUp, q.origin + vRight + vUp,
                    UV(1, 1), UV(0, 1), UV(0, 0), UV(1, 0), c, Depth(q.origin));
            }

            foreach (var l in fxLines)
            {
                float t = l.life / l.die;
                float scale = (l.startScale + (l.endScale - l.startScale) * t) * HU;
                float alpha = Mathf.Clamp01(l.startAlpha + (l.endAlpha - l.startAlpha) * t);
                Vector3 cross = Vector3.Cross(l.start - l.end, l.end - camPos).normalized;
                Color c = Color.white; c.a = alpha;
                Push(l.bucket, l.start - cross * scale, l.start + cross * scale, l.end + cross * scale, l.end - cross * scale,
                    UV(1, 1), UV(0, 1), UV(0, 0), UV(1, 0), c, Depth((l.start + l.end) * 0.5f));
            }

            DrawRings(camPos);
            DrawArcs(camPos);
            DrawBoltGlows(camPos, camFwd, camRight, camUp);
            DrawTracers(cam, camPos, camFwd);
            DrawDiscreetLines(cam, camPos, camFwd);

            DrawVortigauntFX(camPos, camFwd, camRight, camUp);

            foreach (var cannon in cannons)
            {
                if (!cannon.active) continue;
                if (Envelope(NarrowBeamColor, cannon.t, out float beamBright) && Envelope(NarrowBeamSize, cannon.t, out float beamSize))
                {
                    var b = B("bluelaser1");
                    if (b != null)
                    {
                        float width = NARROW_BEAM_WIDTH * beamSize * HU;
                        Vector3 start = cannon.beamEnd, end = cannon.Target;
                        Vector3 cross = Vector3.Cross(end - start, end - camPos).normalized;
                        float bv = (int)(255f * beamBright) / 255f;
                        Color c = new Color(bv, bv, bv, bv);
                        Push(b, start - cross * width, start + cross * width, end + cross * width, end - cross * width,
                            UV(1, 1), UV(0, 1), UV(0, 0), UV(1, 0), c, Depth((start + end) * 0.5f));
                    }
                }
                if (Envelope(FlareColor, cannon.t, out float flareBright) && Envelope(FlareSize, cannon.t, out float flareSize))
                {
                    var b = B("blueblackflash");
                    if (b != null && Visible(cannon.worldPos))
                    {
                        float fb = (int)(255f * flareBright) / 255f;
                        DrawSpriteTangentSpace(b, cannon.worldPos, FLARE_SIZE * flareSize, new Color(fb, fb, fb, 0f), camPos, camRight, camUp, Depth(cannon.worldPos));
                    }
                }
            }

            var glowBucket = B("light_glow02_add_noz");
            if (glowBucket != null)
            {
                float overlayRange = Mathf.Cos(40f * Mathf.Deg2Rad);
                foreach (var o in overlays)
                {
                    Vector3 vToGlow = (o.pos - camPos).normalized;
                    float flDot = Vector3.Dot(vToGlow, camFwd);
                    if (!Visible(o.pos)) continue;
                    float u = Mathf.Clamp01((flDot - overlayRange) / (1f - overlayRange));
                    float horz = Mathf.Lerp(150f * o.horz, 70f * o.horz, u);
                    float vert = Mathf.Lerp(150f * o.vert, 70f * o.vert, u);
                    float scale = 1f - o.life / 0.1f;
                    Color c = new Color(1f * scale * u, 0.9f * scale * u, 0.7f * scale * u, 1f);
                    if (c.r * c.r + c.g * c.g + c.b * c.b < 0.00001f) continue;

                    Vector3 basePt = camPos + vToGlow * (100f * HU);
                    Vector3 r = Vector3.Cross(vToGlow, Vector3.up).normalized;
                    Vector3 up = Vector3.Cross(r, vToGlow).normalized;
                    r *= horz * HU;
                    up *= vert * HU;
                    Push(glowBucket, basePt - r + up, basePt + r + up, basePt + r - up, basePt - r - up,
                        UV(0, 1), UV(1, 1), UV(1, 0), UV(0, 0), c, -1e6f);
                }
            }

            foreach (var b in buckets.Values)
                Upload(b, camPos);
        }

        static Vector2 UV(float u, float v) => new Vector2(u, 1f - v);

        static float DistanceFade(float depth, float near, float far)
        {
            if (depth > far) return 1f;
            if (depth > near) return (depth - near) / (far - near);
            return 0f;
        }

        void Push(Bucket b, Vector3 a, Vector3 bb, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color color, float sortKey)
        {
            b.quads.Add(new QuadRec { a = a, b = bb, c = c, d = d, ua = ua, ub = ub, uc = uc, ud = ud, color = color, sortKey = sortKey });
        }

        void Billboard(Bucket b, Vector3 pos, Color color, float alpha, float size, float angle, Vector3 right, Vector3 up, float depth)
        {
            if (alpha < 0.001f) return;
            float sa = Mathf.Sin(angle), ca = Mathf.Cos(angle);
            float s = size * HU;
            Vector3 P(float x, float y) => pos + (right * x + up * y) * s;
            Color c = new Color(Q(color.r), Q(color.g), Q(color.b), Q(alpha));
            Push(b, P(-ca + sa, -sa - ca), P(-ca - sa, -sa + ca), P(ca - sa, sa + ca), P(ca + sa, sa - ca),
                new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), c, depth);
        }

        static float Q(float v) => Mathf.Round(Mathf.Clamp01(v) * 254.9f) / 255f;

        void DrawTrail(Particle p, Vector3 start, Vector3 camPos, float depth)
        {
            float lifePerc = 1f - p.life / p.die;
            float scale = Mathf.Max(p.length * lifePerc, 0.01f);
            Vector3 delta = p.vel * scale * HU;
            float flLength = delta.magnitude / HU;
            float flWidth = (flLength < p.width ? flLength : p.width) * HU;

            Vector3 normal = Vector3.Cross(delta, start - camPos);
            if (normal.sqrMagnitude < 1e-12f) return;
            normal = normal.normalized * (0.5f * flWidth);
            Vector3 v0 = start - normal, v1 = start + normal, v2 = v0 + delta, v3 = v1 + delta;
            Push(p.bucket, v0, v1, v3, v2, UV(0, 0), UV(1, 0), UV(1, 1), UV(0, 1), p.color, depth);
        }

        void DrawSpriteTangentSpace(Bucket b, Vector3 origin, float size, Color color, Vector3 camPos, Vector3 camRight, Vector3 camUp, float depth)
        {
            float w = size * 0.5f * HU, h = size * 0.5f * HU;
            Vector3 fwd = camPos - origin;
            Vector3 right = camRight, up = camUp;
            if (fwd.magnitude >= 1e-3f)
            {
                fwd.Normalize();
                Vector3 r = Vector3.Cross(fwd, camUp);
                if (r.magnitude >= 1e-3f)
                {
                    right = r.normalized;
                    up = Vector3.Cross(right, fwd);
                }
                else
                {
                    up = Vector3.Cross(camRight, fwd).normalized;
                    right = Vector3.Cross(fwd, up);
                }
            }
            Push(b, origin - up * h - right * w, origin + up * h - right * w, origin + up * h + right * w, origin - up * h + right * w,
                UV(0, 1), UV(0, 0), UV(1, 0), UV(1, 1), color, depth);
        }

        void Upload(Bucket b, Vector3 camPos)
        {
            b.quads.Sort((x, y) => y.sortKey.CompareTo(x.sortKey));
            b.verts.Clear(); b.colors.Clear(); b.uvs.Clear(); b.tris.Clear();
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            foreach (var q in b.quads)
            {
                int i = b.verts.Count;
                b.verts.Add(q.a); b.verts.Add(q.b); b.verts.Add(q.c); b.verts.Add(q.d);
                b.uvs.Add(q.ua); b.uvs.Add(q.ub); b.uvs.Add(q.uc); b.uvs.Add(q.ud);
                Color c = q.color;
                if (linear) c = new Color(Mathf.GammaToLinearSpace(c.r), Mathf.GammaToLinearSpace(c.g), Mathf.GammaToLinearSpace(c.b), c.a);
                b.colors.Add(c); b.colors.Add(c); b.colors.Add(c); b.colors.Add(c);
                b.tris.Add(i); b.tris.Add(i + 1); b.tris.Add(i + 2);
                b.tris.Add(i); b.tris.Add(i + 2); b.tris.Add(i + 3);
            }
            b.mesh.Clear();
            if (b.verts.Count == 0) return;
            b.mesh.SetVertices(b.verts);
            b.mesh.SetColors(b.colors);
            b.mesh.SetUVs(0, b.uvs);
            b.mesh.SetTriangles(b.tris, 0, false);
            b.mesh.bounds = new Bounds(camPos, Vector3.one * 100000f);
        }
    }
}
