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
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.SceneManagement;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.ShockFamily.Heavy
{
    internal sealed class VoltigoreChargedBolt : MonoBehaviour
    {
        internal const string EffectsPath = "assets/bundledassets/gphys/models/bettervoltigore/effects/";

        private const float Speed = 1000f * VoltigoreFamily.Unit;
        private const float BlastRadius = 128f * VoltigoreFamily.Unit;
        private const float ArcRange = 512f * VoltigoreFamily.Unit;
        private const int MaxArcs = 8;
        private const int ArcSamples = 6;
        private const float DownBias = 1.6f;
        private const float ArcReach = 4f;
        private const float ArcCrawlSpeed = 11f;
        private const float CoreScale = 0.75f;

        internal const float BeamUnit = VoltigoreFamily.Unit * .1f;
        internal const float GlowIntensity = 3.2f;

        private static Material coreMaterial, beamMaterial;
        private static bool precached;

        private Voltigore owner;
        private Transform avoid;
        private Vector3 velocity;
        private float expires;
        private bool spent;
        private readonly GoldSrcVisualEffects.RuntimeBeam[] arcs =
            new GoldSrcVisualEffects.RuntimeBeam[MaxArcs];

        private readonly Vector3[] arcAim = new Vector3[MaxArcs];
        private readonly float[] arcLength = new float[MaxArcs];

        private readonly Vector3[] arcEndpoints = new Vector3[MaxArcs];

        private const float MinArcSeparation = 32f * VoltigoreFamily.Unit;
        private const int TraceAttempts = 12;

        private int beamIndex;
        private float nextThink;
        private bool released;

        internal static void Precache()
        {
            if (precached) return;
            precached = true;
            var plugin = Plugin.Instance;
            coreMaterial = plugin.LoadAsset<Material>(EffectsPath + "voltigore bolt core.mat");
            beamMaterial = plugin.LoadAsset<Material>(EffectsPath + "voltigore beam.mat");
        }

        internal static Material BeamMaterial
        {
            get { Precache(); return beamMaterial; }
        }

        private static readonly Dictionary<string, Material> glowing = new();

        internal static Material GlowMaterial(Material basis = null)
        {
            Precache();
            basis = basis ? basis : beamMaterial;
            if (!basis) return null;
            if (glowing.TryGetValue(basis.name, out var material) && material) return material;
            material = new Material(basis) { name = basis.name + " Glow" };
            material.SetColor("_Tint", Color.white * GlowIntensity);
            glowing[basis.name] = material;
            return material;
        }

        internal static void Arc(Beam beam, Vector3 start, Vector3 end, float width, float noise,
            Color32 colour, Transform endEnt = null, Transform startEnt = null)
        {
            beam.Activate(new Beam.BeamInfo_t
            {
                m_nType = Beam.BeamInfo_t.BeamType.TE_BEAMTESLA,
                m_vecStart = start,
                m_vecEnd = end,
                m_pStartEnt = startEnt,
                m_pEndEnt = endEnt,
                m_nModel = GlowMaterial(),
                m_flWidth = width * BeamUnit,
                m_flEndWidth = width * BeamUnit,
                m_Color = colour,
                m_flAmplitude = noise * BeamUnit,
                m_flSpeed = 32f,
                m_flDamping = 1f,
            });
        }

        private static Mesh coreMesh;

        private static Mesh CoreMesh()
        {
            if (coreMesh) return coreMesh;
            coreMesh = new Mesh { name = "VoltigoreBoltCore" };
            coreMesh.SetVertices(new List<Vector3>
            {
                new(-.5f, -.5f, 0f), new(-.5f, .5f, 0f), new(.5f, .5f, 0f), new(.5f, -.5f, 0f)
            });
            coreMesh.SetUVs(0, new List<Vector2> { new(0f, 0f), new(0f, 1f), new(1f, 1f), new(1f, 0f) });
            coreMesh.SetColors(new List<Color> { Color.white, Color.white, Color.white, Color.white });
            coreMesh.SetNormals(new List<Vector3>
            {
                Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward
            });
            coreMesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            coreMesh.RecalculateBounds();
            return coreMesh;
        }

        internal static VoltigoreChargedBolt Launch(Voltigore owner, Vector3 origin, Vector3 direction,
            Transform avoid = null)
        {
            Precache();
            if (!owner) return null;

            var obj = new GameObject("VoltigoreChargedBolt");
            obj.transform.position = origin;
            obj.transform.rotation = Quaternion.LookRotation(direction);
            if (owner.gameObject.scene != obj.scene) SceneManager.MoveGameObjectToScene(obj, owner.gameObject.scene);

            if (coreMaterial)
            {
                var core = new GameObject("Core");
                core.transform.SetParent(obj.transform, false);
                core.AddComponent<MeshFilter>().sharedMesh = CoreMesh();
                core.AddComponent<MeshRenderer>();
                core.transform.localScale = Vector3.one * (64f * VoltigoreFamily.Unit * CoreScale);
                var renderer = core.GetComponent<Renderer>();
                renderer.sharedMaterial = GlowMaterial(coreMaterial);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                core.AddComponent<GPhys.Types.Billboard>();
            }

            var bolt = obj.AddComponent<VoltigoreChargedBolt>();
            bolt.owner = owner;
            bolt.avoid = avoid;
            bolt.expires = Time.time + 6f;
            return bolt;
        }

        internal void Release(Vector3 direction)
        {
            direction.Normalize();

            velocity = direction * Speed;
            transform.rotation = Quaternion.LookRotation(direction);

            expires = Time.time + 6f;
            nextThink = Time.time + .15f;

            released = true;
            enabled = true;
        }
        private int fixedTickCounter = 0;

        private void FixedUpdate()
        {
            if (spent || !released)
                return;

            if (Time.time >= expires || !owner)
            {
                Shutdown();
                return;
            }

            float distance = velocity.magnitude * Time.fixedDeltaTime;
            Vector3 direction = velocity.normalized;

            if (owner.Trace(
                transform.position,
                direction,
                distance,
                0f,
                out var hit))
            {
                ChargedBoltTouch(hit);
                return;
            }
            fixedTickCounter++;

            if (fixedTickCounter >= 14)
            {
                fixedTickCounter = 0;
                ApplyRadiusDamage(transform.position);
            }

            transform.position += velocity * Time.fixedDeltaTime;
        }

        private void ApplyRadiusDamage(Vector3 origin)
        {
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (!npc || npc == owner || npc.IsDead)
                    continue;

                float distance = Vector3.Distance(
                    npc.WorldSpaceCenter(), origin);

                float damage = 15 *
                    Mathf.Clamp01(1f - distance / (BlastRadius * 4));

                if (damage > 0f)
                    npc.TakeDamage(damage, DamageType.Shock, Voltigore.Attacker);
            }

            var player = GlobalPlayer();

            if (player && GTHealth.Instance)
            {
                float distance = Vector3.Distance(player.position, origin);

                float damage = 15 *
                    Mathf.Clamp01(1f - distance / (BlastRadius * 4));

                if (damage > 0f)
                    GTHealth.Instance.Damage(damage, DamageType.Shock, Voltigore.Attacker);
            }
            foreach (var head in RetroPlayerTargets.RemoteHeads())
            {
                float damage = 15f * Mathf.Clamp01(1f - Vector3.Distance(head.position, origin) / (BlastRadius * 4f));
                if (damage > 0f) RetroPlayerTargets.DamageRemote(head, damage, Voltigore.Attacker, owner, DamageType.Shock);
            }
        }

        private void SeedArc(int slot)
        {
            float closest = float.PositiveInfinity;
            var chosen = DownwardAim();
            for (int i = 0; i < ArcSamples; i++)
            {
                var aim = DownwardAim();
                if (i == 0) chosen = aim;
                if (!owner.Trace(transform.position, aim, ArcReach, 0f, out var hit)) continue;
                if (Excluded(hit.collider)) continue;
                if (hit.distance >= closest) continue;
                closest = hit.distance;
                chosen = aim;
            }
            arcAim[slot] = chosen;
            arcLength[slot] = ArcReach * Random.Range(.05f, .25f);
        }
        private void Update()
        {
            if (!released || spent || !owner)
                return;

            if (Time.time < nextThink)
                return;

            ArmBeam(-1);
            ArmBeam(1);

            nextThink = Time.time + .05f;
        }
        private void ArmBeam(int side)
        {
            Vector3 origin = transform.position;
            Vector3 forward = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;

            float unit = VoltigoreFamily.Unit;

            Vector3 source = origin +
                up * (36f * unit) +
                right * (side * 16f * unit) +
                forward * (32f * unit);

            RaycastHit closestHit = default;
            float closestFraction = 1f;
            bool found = false;

            for (int i = 0; i < TraceAttempts; i++)
            {
                Vector3 aim =
                    right * side * Random.Range(0f, 1f) +
                    up * Random.Range(-1f, 1f);

                float distance = aim.magnitude * ArcRange;

                if (distance <= .0001f)
                    continue;

                if (!owner.Trace(
                    source,
                    aim.normalized,
                    distance,
                    0f,
                    out var hit))
                    continue;

                if (!hit.collider)
                    continue;

                if (hit.collider.transform.IsChildOf(owner.transform))
                    continue;

                if (IsEndpointOccupied(hit.point))
                    continue;

                float fraction = hit.distance / distance;

                if (fraction >= closestFraction)
                    continue;

                closestFraction = fraction;
                closestHit = hit;
                found = true;
            }

            if (!found)
                return;

            var beam = arcs[beamIndex];

            if (!beam)
            {
                beam = arcs[beamIndex] =
                    GoldSrcVisualEffects.RuntimeBeam.Create(
                        transform,
                        BeamMaterial);
            }

            var collider = closestHit.collider;
            var npc = collider.GetComponentInParent<GNPC>();

            bool player = GameBindings.IsPlayer(
                collider.gameObject);

            bool damageable = npc || player;

            Transform attachment = damageable || collider.attachedRigidbody
                ? collider.transform
                : null;

            Vector3 endpoint = closestHit.point;

            beam.Configure(
                origin,
                endpoint,
                30f,
                damageable ? 20f : 80f,
                damageable
                    ? new Color32(255, 16, 255, 255)
                    : new Color32(180, 16, 255, 255),
                startEnt: transform,
                endEnt: attachment);

            arcEndpoints[beamIndex] = endpoint;

            beamIndex = (beamIndex + 1) % MaxArcs;
        }
        private bool IsEndpointOccupied(Vector3 point)
        {
            float separation = MinArcSeparation * MinArcSeparation;

            for (int i = 0; i < MaxArcs; i++)
            {
                if (i == beamIndex || !arcs[i])
                    continue;

                if ((arcEndpoints[i] - point).sqrMagnitude < separation)
                    return true;
            }

            return false;
        }
        private static Vector3 DownwardAim() =>
            (Random.onUnitSphere + Vector3.down * DownBias).normalized;

        private bool Excluded(Collider hit)
        {
            if (!hit) return true;
            if (owner && hit.transform.IsChildOf(owner.transform)) return true;
            if (avoid && hit.transform.IsChildOf(avoid.root)) return true;
            return false;
        }

        private void ChargedBoltTouch(RaycastHit hit)
        {
            spent = true;
            transform.position = hit.point;
            velocity = Vector3.zero;

            VoltigoreFamily.DamageTarget(
                hit.collider,
                Voltigore.BeamDamage,
                DamageType.Shock,
                Voltigore.Attacker,
                owner);

            if (!hit.collider.GetComponentInParent<GNPC>())
                DecalSystem.Project(
                    hit,
                    "scorch" + Random.Range(1, 3),
                    48f * VoltigoreFamily.Unit);

            Invoke(nameof(Shutdown), .5f);
        }

        private static Transform GlobalPlayer()
        {
            var player = GNPC.GlobalGorillaTransform;
            var local = GorillaLocomotion.GTPlayer.Instance;
            if (player && local && local.headCollider) player = local.headCollider.transform;
            return player;
        }

        private void Shutdown()
        {
            ClearBeams();
            Destroy(gameObject);
        }

        private void ClearBeams()
        {
            for (int i = 0; i < arcs.Length; i++)
            {
                if (arcs[i]) arcs[i].Stop();
                arcs[i] = null;
                arcAim[i] = Vector3.zero;
            }
        }

        private void OnDestroy() => ClearBeams();

    }
}
