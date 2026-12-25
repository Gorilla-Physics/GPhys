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

using GPhys.Abstracts;
using GPhys.PhysNetwork;
using System.Collections.Generic;
using UnityEngine;
using static GPhys.Abstracts.GNPC;
using static GPhys.Types.Usings;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    internal static class CombineTurrets
    {
        public const float HU = HL2Props.HU;

        public static GConsole.ConVar sk_npc_dmg_pistol = new("sk_npc_dmg_pistol", "3", "npc pistol bullet damage (floor turret)");
        public static GConsole.ConVar sk_npc_dmg_ar2 = new("sk_npc_dmg_ar2", "3", "npc ar2 bullet damage (ceiling turret)");
        public static GConsole.ConVar g_debug_turret = new("g_debug_turret", "0", "draw turret aim lines");

        public const float VECTOR_CONE_5DEGREES = 0.04362f;
        public const float VECTOR_CONE_10DEGREES = 0.08716f;
        public static readonly float[] ProficiencySpread = { 2.5f, 2f, 1.5f, 1.25f, 1f };
        public const int WEAPON_PROFICIENCY_AVERAGE = 2, WEAPON_PROFICIENCY_VERY_GOOD = 3, WEAPON_PROFICIENCY_PERFECT = 4;

        public const float DOT_10DEGREE = 0.9848077530f;

        public enum Chan { Voice, Weapon, Body, Static, Item }

        sealed class Snd
        {
            public string[] waves;
            public float volMin = 1f, volMax = 1f, level = 75f;
            public int pitchMin = 100, pitchMax = 100;
            public Chan chan = Chan.Voice;
        }

        static readonly string[] Shots = { "turr_shoot1", "turr_shoot2", "turr_shoot3" };
        static readonly string[] Sparks =
            { "newspark01", "newspark02", "newspark03", "newspark04", "newspark05", "newspark06", "newspark07", "newspark08", "newspark09", "newspark10", "newspark11" };

        static readonly Dictionary<string, Snd> sounds = new()
        {
            ["NPC_FloorTurret.Retire"] = new Snd { waves = new[] { "turr_retract" }, level = 70 },
            ["NPC_FloorTurret.Deploy"] = new Snd { waves = new[] { "turr_deploy" }, level = 70 },
            ["NPC_FloorTurret.Move"] = new Snd { waves = new[] { "turret_loop1" }, volMin = .1f, volMax = .1f, level = 70, chan = Chan.Static },
            ["NPC_FloorTurret.Activate"] = new Snd { waves = new[] { "turr_active" }, level = 60 },
            ["NPC_FloorTurret.Alert"] = new Snd { waves = new[] { "turr_alert" }, level = 80 },
            ["NPC_FloorTurret.ShotSounds"] = new Snd { waves = Shots, level = 140, chan = Chan.Weapon },
            ["NPC_FloorTurret.Die"] = new Snd { waves = new[] { "turr_die" }, volMin = .75f, volMax = .75f, level = 70 },
            ["NPC_FloorTurret.Retract"] = new Snd { waves = new[] { "turr_retract" }, level = 70, chan = Chan.Item },
            ["NPC_FloorTurret.Alarm"] = new Snd { waves = new[] { "turr_alarm" }, level = 80 },
            ["NPC_FloorTurret.Ping"] = new Snd { waves = new[] { "turr_ping" }, volMin = .75f, volMax = .75f, level = 60 },
            ["NPC_FloorTurret.DryFire"] = new Snd { waves = new[] { "shotgun_empty" }, volMin = .7f, volMax = .7f, pitchMin = 95, pitchMax = 100, level = 70, chan = Chan.Weapon },
            ["NPC_FloorTurret.AlarmPing"] = new Snd { waves = new[] { "code2" }, pitchMin = 180, pitchMax = 180, level = 85 },
            ["NPC_FloorTurret.Destruct"] = new Snd { waves = new[] { "detonate" }, level = 95, chan = Chan.Body },
            ["NPC_Combine.WeaponBash"] = new Snd { waves = new[] { "body_medium_impact_hard6" }, volMin = .8f, volMax = .8f, level = 75, chan = Chan.Body },

            ["NPC_CeilingTurret.Retire"] = new Snd { waves = new[] { "turr_retract" } },
            ["NPC_CeilingTurret.Deploy"] = new Snd { waves = new[] { "turr_deploy" } },
            ["NPC_CeilingTurret.Move"] = new Snd { waves = new[] { "turret_loop1" }, volMin = .1f, volMax = .1f, chan = Chan.Static },
            ["NPC_CeilingTurret.Active"] = new Snd { waves = new[] { "turr_active" } },
            ["NPC_CeilingTurret.Alert"] = new Snd { waves = new[] { "turr_alert" } },
            ["NPC_CeilingTurret.Ping"] = new Snd { waves = new[] { "turr_ping" }, volMin = .75f, volMax = .75f },
            ["NPC_CeilingTurret.Die"] = new Snd { waves = new[] { "turr_die" } },
            ["NPC_CeilingTurret.ShotSounds"] = new Snd { waves = Shots, level = 140, chan = Chan.Weapon },
            ["NPC_CeilingTurret.Activate"] = new Snd { waves = new[] { "turr_active" }, level = 60 },

            ["NPC_CombineCamera.Retire"] = new Snd { waves = new[] { "turr_retract" } },
            ["NPC_CombineCamera.Deploy"] = new Snd { waves = new[] { "turr_deploy" } },
            ["NPC_CombineCamera.Move"] = new Snd { waves = new[] { "turr_deploy" }, volMin = .1f, volMax = .1f, chan = Chan.Static },
            ["NPC_CombineCamera.Active"] = new Snd { waves = new[] { "remote_yes" } },
            ["NPC_CombineCamera.BecomeIdle"] = new Snd { waves = new[] { "code2" } },
            ["NPC_CombineCamera.Alert"] = new Snd { waves = new[] { "cbot_servoscared" } },
            ["NPC_CombineCamera.Angry"] = new Snd { waves = new[] { "klaxon1" }, chan = Chan.Body },
            ["NPC_CombineCamera.Ping"] = new Snd { waves = new[] { "turr_ping" }, volMin = .75f, volMax = .75f },
            ["NPC_CombineCamera.Click"] = new Snd { waves = new[] { "turr_click1" }, volMin = .4f, volMax = .4f, chan = Chan.Item },
            ["NPC_CombineCamera.Die"] = new Snd { waves = new[] { "turr_die" } },

            ["NPC_GroundTurret.Die"] = new Snd { waves = new[] { "turr_die" }, level = 70 },
            ["DoSpark"] = new Snd { waves = Sparks, volMin = .4f, volMax = .6f, pitchMin = 100, pitchMax = 120, level = 70 },
        };

        public static float SoundLevelRadius(float db) => 1000f / (db > 50f ? 20f / (db - 50f) : 4f);

        static UnityEngine.Audio.AudioMixerGroup s_SoundsMixerGroup;
        static UnityEngine.Audio.AudioMixerGroup SoundsMixerGroup
        {
            get
            {
                if (s_SoundsMixerGroup) return s_SoundsMixerGroup;
                try { s_SoundsMixerGroup = Plugin.Instance.mainMixer.FindMatchingGroups("Sounds")[0]; }
                catch (System.Exception e) { Log.Chatty($"CombineTurrets.SoundsMixerGroup shrugged off {e.GetType().Name}: {e.Message}"); }
                return s_SoundsMixerGroup;
            }
        }

        public static AudioSource[] MakeChannels(Transform owner)
        {
            var mixer = owner.GetComponent<AudioSource>() is AudioSource template ? template.outputAudioMixerGroup : null;
            var chans = new AudioSource[5];
            for (int i = 0; i < chans.Length; i++)
            {
                var go = new GameObject("TurretChan_" + (Chan)i);
                go.transform.SetParent(owner, false);
                var s = go.AddComponent<AudioSource>();
                s.spatialBlend = 1f;
                s.playOnAwake = false;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.dopplerLevel = 0f;
                s.outputAudioMixerGroup = mixer ? mixer : SoundsMixerGroup;
                chans[i] = s;
            }
            return chans;
        }

        public static void EmitSound(AudioSource[] chans, string name, int pitchOverride = -1)
        {
            if (chans == null || !sounds.TryGetValue(name, out var s)) return;
            var clip = GSounds.Get(s.waves[Random.Range(0, s.waves.Length)]);
            var src = chans[(int)s.chan];
            if (!clip || !src) return;
            float r = SoundLevelRadius(s.level) * HU;
            src.minDistance = r * 0.1f;
            src.maxDistance = r * 2f;
            src.pitch = (pitchOverride > 0 ? pitchOverride : Random.Range(s.pitchMin, s.pitchMax + 1)) / 100f;
            src.volume = Random.Range(s.volMin, s.volMax);
            src.clip = clip;
            src.Play();
        }

        public static void StopSound(AudioSource[] chans, string name)
        {
            if (chans != null && sounds.TryGetValue(name, out var s) && chans[(int)s.chan]) chans[(int)s.chan].Stop();
        }

        public static void DoSpark(Vector3 pos, Vector3 dir)
        {
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Sparks(pos, 1, 1, dir);
            var s = sounds["DoSpark"];
            var clip = GSounds.Get(s.waves[Random.Range(0, s.waves.Length)]);
            if (clip) ComponentExtensions.PlayClipAtPoint(clip, pos, Random.Range(s.volMin, s.volMax), Random.Range(s.pitchMin, s.pitchMax + 1) / 100f);
        }

        public static Vector3 ToSource(Vector3 u) => new Vector3(u.z, -u.x, u.y);

        public static Vector2 VectorAngles(Vector3 s)
        {
            float yaw = 0f, pitch;
            if (s.y == 0f && s.x == 0f)
                pitch = s.z > 0f ? 270f : 90f;
            else
            {
                yaw = Mathf.Atan2(s.y, s.x) * Mathf.Rad2Deg;
                if (yaw < 0f) yaw += 360f;
                pitch = Mathf.Atan2(-s.z, Mathf.Sqrt(s.x * s.x + s.y * s.y)) * Mathf.Rad2Deg;
                if (pitch < 0f) pitch += 360f;
            }
            return new Vector2(pitch, yaw);
        }

        public static Vector3 AngleVectors(Vector2 angles)
        {
            float sp = Mathf.Sin(angles.x * Mathf.Deg2Rad), cp = Mathf.Cos(angles.x * Mathf.Deg2Rad);
            float sy = Mathf.Sin(angles.y * Mathf.Deg2Rad), cy = Mathf.Cos(angles.y * Mathf.Deg2Rad);
            var s = new Vector3(cp * cy, cp * sy, -sp);
            return new Vector3(-s.y, s.z, s.x);
        }

        public static Vector2 AbsAngles(Transform t) => VectorAngles(ToSource(t.forward));

        public static float AngleNormalize(float angle)
        {
            angle %= 360f;
            if (angle > 180f) angle -= 360f;
            if (angle < -180f) angle += 360f;
            return angle;
        }

        public static float ApproachAngle(float target, float value, float speed)
        {
            float delta = AngleDiff(target, value);
            if (speed < 0f) speed = -speed;
            if (delta < -180f) delta += 360f;
            else if (delta > 180f) delta -= 360f;
            if (delta > speed) value += speed;
            else if (delta < -speed) value -= speed;
            else value = target;
            return value;
        }

        public static float AngleDiff(float destAngle, float srcAngle)
        {
            float delta = destAngle - srcAngle;
            if (destAngle > srcAngle)
            {
                if (delta >= 180f) delta -= 360f;
            }
            else if (delta <= -180f) delta += 360f;
            return delta;
        }

        public static bool UpdateFacing(Transform muzzle, Vector2 goalAngles, float speed, TurretAimPose pitch, TurretAimPose yaw)
        {
            if (!muzzle) return false;
            Vector3 goal = AngleVectors(goalAngles);
            Vector2 local = VectorAngles(ToSource(muzzle.InverseTransformDirection(goal)));
            local.x = AngleNormalize(local.x) - (pitch?.Lag ?? 0f);
            local.y = AngleNormalize(local.y) - (yaw?.Lag ?? 0f);
            bool moved = false;
            float diff = AngleNormalize(ApproachAngle(local.x, 0f, speed));
            pitch?.Set(pitch.Value + diff / 1.5f);
            if (Mathf.Abs(diff) > 0.1f) moved = true;
            diff = AngleNormalize(ApproachAngle(local.y, 0f, speed));
            yaw?.Set(yaw.Value + diff / 1.5f);
            if (Mathf.Abs(diff) > 0.1f) moved = true;
            return moved;
        }

        public static bool IsAlive(Transform t) => AGrunt.IsAlive(t);
        public static Vector3 BodyTarget(Transform t) => AGrunt.AimPoint(t);

        public static bool IsPlayer(Transform t) => RetroPlayerTargets.IsPlayer(t);

        public static string Classify(Transform t)
        {
            if (IsPlayer(t)) return "player";
            var npc = t ? t.GetComponentInParent<GNPC>() : null;
            if (!npc) return "";
            return npc.NpcClass switch
            {
                "Combine" => "combine",
                "Xen-AntlionSpecies" => "antlion",
                "Zombie" or "Xen-Headcrab" => "zombie",
                _ => npc.NpcClass,
            };
        }

        public static bool Hostile(GNPC self, Transform target)
        {
            if (!target || !IsAlive(target) || target.IsChildOf(self.transform)) return false;
            if (self.SourceMapCanTarget?.Invoke(target) is bool hostile) return hostile;
            if (target == GlobalGorillaTransform) return true;
            var npc = target.GetComponentInParent<GNPC>();
            if (npc) return npc != self && !npc.IsDead && npc.NpcClass != self.NpcClass;
            var rig = target.GetComponentInParent<VRRig>();
            return rig != null && !rig.isLocal;
        }

        static readonly List<Transform> candidates = new(64);

        public static List<Transform> Candidates(GNPC self)
        {
            candidates.Clear();
            if (GlobalGorillaTransform) candidates.Add(GlobalGorillaTransform);
            foreach (var head in RetroPlayerTargets.RemoteHeads()) candidates.Add(head);
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc && npc != self && !npc.IsDead) candidates.Add(npc.transform);
            return candidates;
        }

        static readonly RaycastHit[] sightHits = new RaycastHit[16];
        static readonly int sightMask = ~0;

        public static bool FVisible(GNPC self, Vector3 from, Transform target)
        {
            Vector3 to = BodyTarget(target);
            Vector3 delta = to - from;
            float len = delta.magnitude;
            if (len < 1e-4f) return true;
            int mask = sightMask & ~LayerMask.GetMask("Ignore Raycast", "Gorilla Trigger");
            int count = Physics.RaycastNonAlloc(from, delta / len, sightHits, len, mask, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            Collider block = null;
            for (int i = 0; i < count; i++)
            {
                var h = sightHits[i];
                if (!h.collider || h.collider.transform.IsChildOf(self.transform) || h.distance >= nearest) continue;
                nearest = h.distance;
                block = h.collider;
            }
            return block == null || block.transform.IsChildOf(target) || AGrunt.HitTarget(block) == target ||
                   block.transform.root == target.root;
        }

        public static Vector3 ApplySpread(Vector3 dir, float spread)
        {
            if (spread <= 0f) return dir.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(dir, right).normalized;
            float x, y, z;
            do
            {
                x = Random.Range(-0.5f, 0.5f) + Random.Range(-0.5f, 0.5f);
                y = Random.Range(-0.5f, 0.5f) + Random.Range(-0.5f, 0.5f);
                z = x * x + y * y;
            } while (z > 1f);
            return (dir.normalized + x * spread * right + y * spread * up).normalized;
        }

        public static void FireBullet(GNPC self, BulletType type, Vector3 src, Vector3 dir, float damage, string attacker)
        {
            var shooting = ShootLibrary.Instance;
            var config = shooting ? shooting.GetBulletConfig(type) : null;
            if (config == null) return;
            var ignored = new List<Transform> { self.transform };
            shooting.FireShot(type, src, src + dir * 4f, self.transform,
                (hit, amount, _) => RetroPlayerTargets.DamageRemote(hit, amount, attacker, self, DamageType.Bullet),
                damage / config.damage, ignored);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, src, 1f, .25f, true);
        }

        public static void RadiusDamage(GNPC self, Vector3 origin, float damage, float radiusHU, DamageType type, string attacker)
        {
            float radius = radiusHU * HU;
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (!npc || npc == self || npc.IsDead) continue;
                float d = damage * Mathf.Clamp01(1f - Vector3.Distance(npc.WorldSpaceCenter(), origin) / radius);
                if (d > 0f) npc.TakeDamage(d, type, attacker);
            }
            if (GlobalGorillaTransform && GTHealth.Instance)
            {
                float d = damage * Mathf.Clamp01(1f - Vector3.Distance(GlobalGorillaTransform.position, origin) / radius);
                if (d > 0f) GTHealth.Instance.Damage(d, type, attacker);
            }
            foreach (var head in RetroPlayerTargets.RemoteHeads())
            {
                float d = damage * Mathf.Clamp01(1f - Vector3.Distance(head.position, origin) / radius);
                if (d > 0f) RetroPlayerTargets.DamageRemote(head, d, attacker, self, type);
            }
        }

        static readonly Dictionary<string, Material> spriteMats = new();

        public static Material SpriteMaterial(string texture, string bucket = "light_glow02_add_noz")
        {
            string key = bucket + "|" + texture;
            if (spriteMats.TryGetValue(key, out var cached) && cached) return cached;
            if (!HL2FXLibrary.Ready) return null;
            var t = HL2FXLibrary.Instance.transform.Find("HL2FX " + bucket);
            if (!t || !t.TryGetComponent<MeshRenderer>(out var r) || !r.sharedMaterial) return null;
            var m = new Material(r.sharedMaterial) { name = "Turret " + texture };
            var tex = PrecacheAsset<Texture2D>("Assets/BundledAssets/GPhys/" + texture + ".png");
            if (tex) { tex.wrapMode = TextureWrapMode.Clamp; m.SetTexture("_MainTex", tex); }
            m.SetFloat("_Mode", 1f);
            m.SetFloat("_AlphaScale", 1f);
            m.SetColor("_Tint", Color.white);
            spriteMats[key] = m;
            return m;
        }

        public static void IgnoreOwnCollisions(Transform root)
        {
            var cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
                for (int j = i + 1; j < cols.Length; j++)
                    if (cols[i].attachedRigidbody != cols[j].attachedRigidbody) Physics.IgnoreCollision(cols[i], cols[j]);
        }

        public static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        static readonly Dictionary<Animator, (string state, int frame)> pendingPlay = new();

        public static void SetActivity(Animator animator, string state, bool restart = false)
        {
            if (!animator || !animator.isActiveAndEnabled) return;
            var info = animator.GetCurrentAnimatorStateInfo(0);
            if (!restart && (info.IsName(state) || pendingPlay.TryGetValue(animator, out var p) && p.state == state && p.frame == Time.frameCount)) return;
            animator.Play(state, 0, 0f);
            pendingPlay[animator] = (state, Time.frameCount);
        }

        public static bool IsActivityFinished(Animator animator, string state)
        {
            if (!animator) return true;
            if (pendingPlay.TryGetValue(animator, out var p) && p.state == state && p.frame == Time.frameCount) return false;
            var info = animator.GetCurrentAnimatorStateInfo(0);
            return !info.IsName(state) || info.normalizedTime >= 1f;
        }
    }

    internal sealed class TurretAimPose
    {
        readonly Transform bone;
        readonly Quaternion[] grid;
        readonly float start, end, min, max, loop;
        public float Value { get; private set; }

        float shown, interpFrom, interpStart = -1f;
        const float cl_interp = 0.1f;

        public TurretAimPose(Transform bone, float start, float end, float min, float max, float loop, params Quaternion[] grid)
        {
            this.bone = bone; this.start = start; this.end = end; this.min = min; this.max = max; this.loop = loop; this.grid = grid;
        }

        public float Lag
        {
            get
            {
                float d = Value - shown;
                if (loop > 0f) d -= loop * Mathf.Round(d / loop);
                return d;
            }
        }

        public void Snap() { shown = interpFrom = Value; interpStart = -1f; }

        public void Set(float value)
        {
            if (loop > 0f)
            {
                float wrap = (min + max) / 2f + loop / 2f;
                float shift = loop - wrap;
                value -= loop * Mathf.Floor((value + shift) / loop);
            }
            value = Mathf.Clamp(value, min, max);
            if (value != Value) { interpFrom = shown; interpStart = Time.time; }
            Value = value;
        }

        public void Apply()
        {
            if (!bone || grid.Length == 0) return;
            float span = Value - interpFrom;
            if (loop > 0f) span -= loop * Mathf.Round(span / loop);
            float k = interpStart < 0f ? 1f : Mathf.Clamp01((Time.time - interpStart) / cl_interp);
            shown = interpFrom + span * k;
            if (loop > 0f) shown -= loop * Mathf.Floor((shown - start) / loop);
            float t = Mathf.Clamp01((shown - start) / (end - start)) * (grid.Length - 1);
            int i = Mathf.Min(Mathf.FloorToInt(t), grid.Length - 2);
            var delta = Quaternion.Slerp(grid[i], grid[i + 1], t - i);
            bone.localRotation = bone.localRotation * delta;
        }
    }

    internal sealed class TurretGlow : MonoBehaviour
    {
        MeshRenderer mr;
        Mesh mesh;
        Color color = Color.white;
        float texSizeHU = 64f;
        float brightness, brightFrom, brightTo, brightStart, brightDur;
        float scale = 1f, scaleFrom, scaleTo, scaleStart, scaleDur;

        public float Brightness => brightness;

        public static TurretGlow Create(string name, Transform parent, string texture, float texSizeHU, string bucket = "light_glow02_add_noz")
        {
            var mat = CombineTurrets.SpriteMaterial(texture, bucket);
            if (!mat || !parent) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var g = go.AddComponent<TurretGlow>();
            g.texSizeHU = texSizeHU;
            g.mesh = new Mesh { name = name };
            g.mesh.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) };
            g.mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            g.mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            g.mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = g.mesh;
            g.mr = go.AddComponent<MeshRenderer>();
            g.mr.sharedMaterial = mat;
            g.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.mr.receiveShadows = false;
            g.Apply();
            return g;
        }

        public void SetColor(int r, int g, int b) { color = new Color(r / 255f, g / 255f, b / 255f); Apply(); }

        public void SetBrightness(float b, float duration = 0f)
        {
            brightFrom = brightness; brightTo = b; brightStart = Time.time; brightDur = duration;
            if (duration <= 0f) brightness = b;
            Apply();
        }

        public void SetScale(float s, float duration = 0f)
        {
            scaleFrom = scale; scaleTo = s; scaleStart = Time.time; scaleDur = duration;
            if (duration <= 0f) scale = s;
            Apply();
        }

        void Apply()
        {
            if (!mesh) return;
            var c = color;
            c.a = Mathf.Clamp01(brightness / 255f);
            c.r *= c.a; c.g *= c.a; c.b *= c.a;
            mesh.colors = new[] { c, c, c, c };
            mr.enabled = brightness > 0.5f;
            float parentScale = transform.parent ? transform.parent.lossyScale.x : 1f;
            transform.localScale = Vector3.one * (texSizeHU * scale * HL2Props.HU / Mathf.Max(1e-4f, parentScale));
        }

        void LateUpdate()
        {
            bool dirty = false;
            if (brightDur > 0f)
            {
                float t = Mathf.Clamp01((Time.time - brightStart) / brightDur);
                brightness = Mathf.Lerp(brightFrom, brightTo, t);
                if (t >= 1f) brightDur = 0f;
                dirty = true;
            }
            if (scaleDur > 0f)
            {
                float t = Mathf.Clamp01((Time.time - scaleStart) / scaleDur);
                scale = Mathf.Lerp(scaleFrom, scaleTo, t);
                if (t >= 1f) scaleDur = 0f;
                dirty = true;
            }
            if (dirty) Apply();
            var cam = Camera.main;
            if (cam && mr && mr.enabled) transform.rotation = cam.transform.rotation;
        }

        void OnDestroy() { if (mesh) Destroy(mesh); }
    }

    internal interface ITurretAnimEvents
    {
        void HandleAnimEvent(int id, string options);
    }

    internal sealed class TurretAnimEvents : MonoBehaviour
    {
        public ITurretAnimEvents owner;
        public void HandleAnimEvent(AnimationEvent e) => owner?.HandleAnimEvent(e.intParameter, e.stringParameter);
    }
}
