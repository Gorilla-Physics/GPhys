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

using System.Collections;
using System.Globalization;
using System.Linq;
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        // explode.h:11-25
        private const uint ExplosionNoDamage = 0x1, ExplosionRepeatable = 0x2, ExplosionNoFireball = 0x4,
            ExplosionNoDecal = 0x10, ExplosionNoSparks = 0x20, ExplosionNoSound = 0x40,
            ExplosionGenericDamage = 0x4000;
        // func_break.h:23
        private const uint BreakTriggerOnly = 0x1;
        // props.cpp:82 and props.cpp:157
        private const float BreakableExplosionScale = 1.25f;
        // shared/gamerules.cpp:454
        private const float AbsorbAllDamageMass = 350f;

        private readonly RaycastHit[] explosionHits = new RaycastHit[16];

        private bool ExplosionInput(Actor actor, string input, GameObject activator)
        {
            if (actor.Entity.Kind == "env_ar2explosion")
            {
                if (input != "explode") return false;
                // server/hl2/ar2_explosion.cpp:96-112 and client/hl2/c_ar2_explosion.cpp:186-365.
                if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.AR2DustCloud(actor.Object.transform.position);
                actor.Value++;
                return true;
            }
            if (actor.Entity.Kind != "env_explosion" || input != "explode") return false;
            Explode(actor, activator);
            return true;
        }

        // server/explode.cpp:234-380 CEnvExplosion::InputExplode
        private void Explode(Actor actor, GameObject activator)
        {
            SourceBsp.Entity entity = actor.Entity;
            var keys = entity.Keys;
            uint flags = entity.SpawnFlags;
            float unit = SourceBsp.Units;
            Vector3 origin = actor.Object.transform.position;

            // explode.cpp:245: trace 8 HU up to 40 HU down, MASK_SOLID_BRUSHONLY skips players, npcs and physics props.
            Vector3 traceStart = origin + Vector3.up * (8f * unit);
            bool hitGround = false;
            RaycastHit trace = default;
            int hits = Physics.RaycastNonAlloc(traceStart, Vector3.down, explosionHits, 40f * unit,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                var candidate = explosionHits[i];
                if (candidate.collider.attachedRigidbody || candidate.collider.GetComponentInParent<GNPC>() ||
                    currentPlayer && candidate.collider.transform.IsChildOf(currentPlayer.transform)) continue;
                if (hitGround && candidate.distance >= trace.distance) continue;
                trace = candidate;
                hitGround = true;
            }
            // explode.cpp:247-256: the blast moves 24 HU off the surface, but damage keeps the entity origin.
            Vector3 explodeOrigin = hitGround ? trace.point + trace.normal * (24f * unit) : origin;

            // explode.cpp:258-262: UTIL_DecalTrace( &tr, "Scorch" ) fires only when the trace hit a surface.
            if (hitGround && (flags & ExplosionNoDecal) == 0 && visualGeometry != null)
                visualGeometry.ProjectDecal("decals/scorch" + Random.Range(1, 4), trace.point, new SourceGeometry.DecalBatch());

            float magnitude = keys.Number("iMagnitude");
            float overrideRadius = keys.Number("iRadiusOverride");
            float radius = overrideRadius > 0f ? overrideRadius : magnitude * 2.5f; // explode.cpp:310

            // explode.cpp:312-327: temp ent explosion. HL2FXLibrary::Explosion matches C_BaseExplosionEffect::CreateCore.
            if ((flags & ExplosionNoFireball) == 0 && HL2FXLibrary.Ready)
                HL2FXLibrary.Instance.Explosion(explodeOrigin, magnitude);
            if ((flags & ExplosionNoSound) == 0) PlayExplosionSound(actor, explodeOrigin);

            // explode.cpp:329-350
            if ((flags & ExplosionNoDamage) == 0)
            {
                string ignoreName = keys.Get("ignoredEntity");
                ExplosionRadiusDamage(actor, origin, radius, magnitude, flags, activator,
                    ignoreName.Length > 0 ? Find(ignoreName) : null);
                // server/basecombatcharacter.cpp:3209-3225, even a tiny blast draws attention.
                if ((flags & ExplosionGenericDamage) == 0)
                    RecordNoise(origin, actor.Object.transform, CombatNoise | BlastNoise, Mathf.Max(128, radius * 1.5f), .25f);
            }

            // explode.cpp:359-375: a submerged blast throws a few spark showers from the blast origin.
            if ((flags & ExplosionNoSparks) == 0 && HL2FXLibrary.Ready && WaterPhysics != null && WaterPhysics.Contains(origin))
                for (int i = Random.Range(0, 4); i > 0; i--) HL2FXLibrary.Instance.Sparks(explodeOrigin, 1, 8, Vector3.up);

            // explode.cpp:352-356 and 377-382: the smoke think removes the entity 0.3 s later unless repeatable.
            if ((flags & ExplosionRepeatable) == 0 && !actor.Removed)
            {
                if (actor.Motion != null) StopCoroutine(actor.Motion);
                actor.Motion = StartCoroutine(RetireExplosion(actor, activator));
            }
        }

        private IEnumerator RetireExplosion(Actor actor, GameObject activator)
        {
            yield return new WaitForSeconds(.3f);
            if (actor != null && !actor.Removed) RemoveActor(actor, activator);
        }

        // fx_explosion.cpp:736-741: the temp ent plays BaseExplosionEffect.Sound at the blast origin.
        private void PlayExplosionSound(Actor actor, Vector3 position)
        {
            var clip = loadSound?.Invoke("BaseExplosionEffect.Sound");
            if (!clip) return;
            var obj = new GameObject("Source explosion sound");
            obj.transform.SetParent(transform, false);
            obj.transform.position = position;
            var source = obj.AddComponent<AudioSource>();
            source.clip = clip;
            source.spatialBlend = 1f;
            source.maxDistance = 4096f * SourceBsp.Units;
            source.mute = RouteSound(actor.Object, source, clip, 140);
            source.Play();
            Destroy(obj, clip.length + .1f);
        }

        // shared/gamerules.cpp:323-548 CGameRules::RadiusDamage
        private void ExplosionRadiusDamage(Actor explosion, Vector3 origin, float radius, float damage, uint flags,
            GameObject activator, Actor ignored, bool mapOnly = false)
        {
            float unit = SourceBsp.Units;
            float falloff = radius != 0f ? damage / radius : 1f; // gamerules.cpp:331-334
            bool inWater = WaterPhysics != null && WaterPhysics.Contains(origin);
            // gamerules.cpp:334-340: a blast must have its 24 HU upper probe underwater to count as submerged.
            if (inWater && !WaterPhysics.Contains(origin + Vector3.up * (24f * unit))) inWater = false;
            Vector3 source = origin + Vector3.up * unit; // gamerules.cpp:344
            var type = (flags & ExplosionGenericDamage) != 0 ? GTHealth.DamageType.Normal : GTHealth.DamageType.Blast;
            bool physicsForce = (flags & ExplosionGenericDamage) == 0; // baseentity.cpp:1806-1808

            foreach (var actor in mapNpcs.ToArray())
            {
                var npc = actor.Npc;
                if (mapOnly || npc == null || npc.IsDead || actor.Removed || actor == ignored) continue;
                Vector3 spot = npc.WorldSpaceCenter();
                if (!ExplosionBlast(source, inWater, spot, radius, damage, falloff, npc.transform, out float adjusted)) continue;
                npc.TakeDamage(adjusted, type, "Explosion");
            }

            var health = GTHealth.Instance;
            if (!mapOnly && currentPlayer && currentPlayer.transform && health)
            {
                // GPhys uses the collider centre instead of CBasePlayer::BodyTarget eye height (player.cpp:6943).
                Vector3 spot = currentPlayer.TryGetComponent<Collider>(out var playerHull) ? playerHull.bounds.center : currentPlayer.transform.position;
                if (ExplosionBlast(source, inWater, spot, radius, damage, falloff, currentPlayer.transform, out float adjusted))
                    health.Damage(adjusted, type, "Explosion");
            }

            foreach (var actor in actors.ToArray())
            {
                if (actor == explosion || actor == ignored || actor.Removed || actor.TemplateOnly || actor.Npc != null || !actor.Object) continue;
                string kind = actor.Entity.Kind;
                bool breakable = IsBreakableKind(kind);
                bool mortal = actor.Logic is { TakesHits: true };
                if (!breakable && !mortal && !actor.Object.TryGetComponent<Rigidbody>(out _)) continue;
                Vector3 spot = actor.Object.TryGetComponent<Collider>(out var hull) ? hull.bounds.center : actor.Object.transform.position;
                if (!ExplosionBlast(source, inWater, spot, radius, damage, falloff, actor.Object.transform, out float adjusted)) continue;
                if (breakable)
                {
                    var keys = actor.Entity.Keys;
                    float healthValue = keys.Number("health", 0f);
                    bool prop = kind.StartsWith("prop_", System.StringComparison.Ordinal);
                    bool triggerOnly = !prop && actor.Entity.HasFlag(BreakTriggerOnly); // func_break.cpp:265, physobj.cpp:434
                    bool damageable = healthValue > 0f && !triggerOnly; // func_break.cpp:265-279, props.cpp:880
                    if (kind == "func_breakable_surf")
                    {
                        // func_breakablesurf.cpp:336-343: glass shatters on any DMG_BLAST, tile ignores blasts.
                        if (damageable && keys.Number("surfacetype", 0f) == 0f && (flags & ExplosionGenericDamage) == 0)
                            Input(actor, "Break", adjusted.ToString(CultureInfo.InvariantCulture), activator);
                    }
                    else if (damageable && adjusted >= keys.Number("minhealthdmg", 0f) &&
                        adjusted * (prop ? 1f : BreakableExplosionScale) >= healthValue)
                    {
                        // func_break.cpp:823-860 and props.cpp:100-160, 1040-1165: one blast breaks when it reaches health.
                        Input(actor, "Break", adjusted.ToString(CultureInfo.InvariantCulture), activator);
                    }
                }
                if (mortal) actor.Logic.Hurt(adjusted, physicsForce ? Hit.Blast : Hit.Generic, origin, activator);
                if (actor.Removed || !actor.Object) continue;
                if (!mapOnly && physicsForce && adjusted > 0f && actor.Object.TryGetComponent<Rigidbody>(out var body) && !body.isKinematic)
                {
                    // baseentity.cpp:1804-1862 and shared/takedamageinfo.cpp:301-322: blast impulse at the body centre.
                    Vector3 direction = spot - source;
                    if (direction.sqrMagnitude < 1e-12f) continue;
                    float impulse = Mathf.Min(adjusted * 300f, 30000f) * Random.Range(.85f, 1.15f) * unit;
                    body.AddForce(direction.normalized * impulse, ForceMode.Impulse);
                }
            }
        }

        private bool ExplosionBlast(Vector3 source, bool inWater, Vector3 spot, float radius, float damage, float falloff,
            Transform owner, out float adjusted)
        {
            adjusted = 0f;
            if (Vector3.Distance(source, spot) / SourceBsp.Units > Mathf.Max(0f, radius)) return false; // CEntitySphereQuery in gamerules.cpp:356
            // gamerules.cpp:367-372: blasts do not pass between air and water.
            if (WaterPhysics != null && inWater != WaterPhysics.Contains(spot)) return false;
            // gamerules.cpp:377-505: line of sight. A hit on the target itself ends the falloff distance at its surface.
            Vector3 end = spot;
            float blocked = 0f;
            if (Physics.Linecast(source, spot, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (owner && hit.collider.transform.IsChildOf(owner))
                {
                    end = hit.distance <= 0f ? source : hit.point; // gamerules.cpp:486-491 (startsolid uses vecSrc)
                }
                else
                {
                    var body = hit.collider.attachedRigidbody;
                    if (body)
                    {
                        // gamerules.cpp:449-465: a physics blocker absorbs mass / 350 and blocks all at 350 kg.
                        blocked = Mathf.Clamp01(body.mass / AbsorbAllDamageMass);
                        if (blocked >= 1f) return false;
                    }
                    else if (hit.collider.GetComponentInParent<GNPC>() ||
                        currentPlayer && hit.collider.transform.IsChildOf(currentPlayer.transform))
                        blocked = .25f; // gamerules.cpp:467-472: other non-world blockers absorb a quarter
                    else return false;
                }
            }
            adjusted = damage - Vector3.Distance(source, end) / SourceBsp.Units * falloff; // gamerules.cpp:477-482
            if (adjusted <= 0f) return false;
            adjusted *= 1f - blocked; // gamerules.cpp:495
            return adjusted > 0f;
        }

        // Kinds that take the break input and blast damage (SourceEntityIO "break" case).
        private static bool IsBreakableKind(string kind) => kind is "func_breakable" or "func_breakable_surf" or
            "func_physbox" or "func_physbox_multiplayer" or "prop_physics" or "prop_physics_multiplayer" or
            "prop_physics_override" or "prop_physics_respawnable" or "prop_dynamic" or "prop_dynamic_override";
    }
}
