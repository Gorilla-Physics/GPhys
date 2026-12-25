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
using System.Globalization;
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private readonly List<Actor> fireActors = new();
        private readonly RaycastHit[] fireHits = new RaycastHit[32];

        private void BindFire(Actor actor)
        {
            var fire = actor.Object.AddComponent<SourceFire>();
            fire.IO = this;
            fire.Actor = actor;
            fire.SpawnFire(actor.Entity);
            actor.Fire = fire;
            fireActors.Add(actor);
        }

        private void ActivateFire(Actor actor) => actor.Fire.ActivateFire();

        // server/fire.cpp:644-690 CFire inputs
        private bool FireInput(Actor actor, string input, string parameter, GameObject activator)
        {
            if (actor.Entity.Kind != "env_fire" || actor.Fire == null) return false;
            var fire = actor.Fire;
            switch (input)
            {
                case "startfire":
                    if (fire.Enabled) fire.StartFire();
                    return true;
                case "enable":
                    fire.Enabled = true;
                    return true;
                case "disable":
                    fire.Disable();
                    return true;
                case "extinguish":
                    fire.Flags &= ~SourceFire.Infinite;
                    fire.GoOutInSeconds(TryNumber(parameter, out float extinguish) ? extinguish : 0f);
                    return true;
                case "extinguishtemporary":
                    fire.GoOutInSeconds(TryNumber(parameter, out float temporary) ? temporary : 0f);
                    return true;
            }
            return false;
        }

        // fire.h:41 MASK_FIRE_SOLID skips monsters and grates; the player is not in MASK_SOLID either.
        private static bool FireTraceBlocked(Collider collider, GameObject player)
        {
            if (collider.GetComponentInParent<GNPC>()) return true;
            if (player && collider.transform.IsChildOf(player.transform)) return true;
            return false;
        }

        // fire.cpp:707 StartFire drop trace: 1024 HU down unless SF_FIRE_DONT_DROP is set.
        internal Vector3 FireDropPoint(Vector3 from, float unit)
        {
            int hits = Physics.RaycastNonAlloc(from, Vector3.down, fireHits, 1024f * unit,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit best = default;
            bool found = false;
            for (int i = 0; i < hits; i++)
            {
                var hit = fireHits[i];
                if (FireTraceBlocked(hit.collider, currentPlayer)) continue;
                if (found && hit.distance >= best.distance) continue;
                best = hit;
                found = true;
            }
            if (found) return best.point;
            // A trace that starts inside a solid brush returns the start point, not the far end.
            foreach (var overlap in Physics.OverlapSphere(from, unit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (!FireTraceBlocked(overlap, currentPlayer)) return from;
            return from + Vector3.down * (1024f * unit);
        }

        internal void RemoveFireActor(Actor actor, GameObject activator) => RemoveActor(actor, activator);

        internal AudioClip LoadMapSound(string name) => loadSound?.Invoke(name);

        private static bool FireBoxOverlaps(Vector3 aMin, Vector3 aMax, Vector3 bMin, Vector3 bMax) =>
            aMin.x <= bMax.x && aMax.x >= bMin.x && aMin.y <= bMax.y && aMax.y >= bMin.y &&
            aMin.z <= bMax.z && aMax.z >= bMin.z;

        private static Bounds FireBounds(Transform root, Vector3 fallbackCenter)
        {
            bool any = false;
            Bounds bounds = default;
            foreach (var collider in root.GetComponentsInChildren<Collider>())
            {
                if (!collider.enabled) continue;
                if (!any) { bounds = collider.bounds; any = true; }
                else bounds.Encapsulate(collider.bounds);
            }
            if (any) return bounds;
            return new Bounds(fallbackCenter, new Vector3(32f, 72f, 32f) * SourceBsp.Units);
        }

        // fire.cpp:1030 UTIL_TraceLine WorldSpaceCenter -> target WorldSpaceCenter with MASK_FIRE_SOLID, ignoring the target.
        private bool FireLineBlocked(Vector3 from, Vector3 to, Transform owner)
        {
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < 1e-4f) return false;
            int hits = Physics.RaycastNonAlloc(from, delta / length, fireHits, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                var collider = fireHits[i].collider;
                if (owner && collider.transform.IsChildOf(owner)) continue;
                if (FireTraceBlocked(collider, currentPlayer)) continue;
                return true;
            }
            return false;
        }

        // fire.cpp:919-1048 CFire::Update entity box: nearby fires, burn damage and breakables.
        internal List<SourceFire> FireAreaDamage(SourceFire fire, Vector3 origin, float radius, float height,
            int outputDamage, bool damage)
        {
            var nearby = new List<SourceFire>(4);
            float unit = SourceBsp.Units;
            Vector3 mins = origin - new Vector3(radius, 0f, radius) * unit;
            Vector3 maxs = origin + new Vector3(radius, height, radius) * unit;
            // fire.cpp:957-958: non-players must also overlap the half-size entity damage box.
            Vector3 hitMins = origin - new Vector3(radius * .5f, 0f, radius * .5f) * unit;
            Vector3 hitMaxs = origin + new Vector3(radius * .5f, height * .5f, radius * .5f) * unit;

            // fire.cpp:946-1010: every env_fire in the box, enabled or not, takes a share of the output heat.
            foreach (var actor in fireActors)
            {
                if (actor == fire.Actor || actor.Removed || actor.TemplateOnly || actor.Fire == null || !actor.Object) continue;
                var other = actor.Fire;
                float half = other.Burning ? other.FireSize * .25f : 8f; // fire.cpp:863 box width, fire.cpp:116 out size
                float tall = other.Burning ? other.FireSize : 8f;
                Vector3 at = actor.Object.transform.position;
                if (FireBoxOverlaps(at - new Vector3(half, 0f, half) * unit, at + new Vector3(half, tall, half) * unit, mins, maxs))
                    nearby.Add(other);
            }

            if (!damage) return nearby;
            var type = fire.FireType == 1 ? GTHealth.DamageType.EnergyBeam : GTHealth.DamageType.Burn;
            // fire.cpp:863 and 1030: the entity box is always 0..firesize tall, so WorldSpaceCenter is origin + firesize/2.
            Vector3 center = origin + Vector3.up * (fire.FireSize * unit * .5f);

            foreach (var actor in mapNpcs.ToArray())
            {
                var npc = actor.Npc;
                if (npc == null || npc.IsDead || actor.Removed || actor.TemplateOnly || !actor.Object) continue;
                Bounds bounds = FireBounds(npc.transform, npc.WorldSpaceCenter());
                if (!FireBoxOverlaps(bounds.min, bounds.max, mins, maxs) ||
                    !FireBoxOverlaps(bounds.min, bounds.max, hitMins, hitMaxs)) continue;
                if (FireLineBlocked(center, npc.WorldSpaceCenter(), npc.transform)) continue;
                npc.TakeDamage(outputDamage, type, "Fire");
            }

            if (currentPlayer && currentPlayer.transform)
            {
                var playerHull = currentPlayer.GetComponent<Collider>();
                Bounds bounds = playerHull ? playerHull.bounds :
                    new Bounds(currentPlayer.transform.position, Vector3.one * (32f * unit));
                if (FireBoxOverlaps(bounds.min, bounds.max, mins, maxs))
                {
                    var health = GTHealth.Instance;
                    if (health && !FireLineBlocked(center, bounds.center, currentPlayer.transform))
                        health.Damage(outputDamage, type, "Fire");
                }
            }

            foreach (var actor in actors.ToArray())
            {
                if (actor == fire.Actor || actor.Removed || actor.TemplateOnly || actor.Npc != null || !actor.Object) continue;
                if (actor.Logic is { TakesHits: true } mob)
                {
                    Vector3 spot = CenterOf(actor);
                    Bounds box = FireBounds(actor.Object.transform, spot);
                    if (FireBoxOverlaps(box.min, box.max, mins, maxs) && !FireLineBlocked(center, spot, actor.Object.transform))
                        mob.Hurt(outputDamage, Hit.Burn, origin, fire.Actor.Object);
                    continue;
                }
                string kind = actor.Entity.Kind;
                if (!IsBreakableKind(kind) || kind == "func_breakable_surf") continue; // func_breakablesurf.cpp:327-354: no burn case
                var keys = actor.Entity.Keys;
                float healthValue = keys.Number("health", 0f);
                bool prop = kind.StartsWith("prop_", StringComparison.Ordinal);
                bool triggerOnly = !prop && actor.Entity.HasFlag(BreakTriggerOnly); // func_break.cpp:265
                if (healthValue <= 0f || triggerOnly) continue; // takedamage NO
                if (outputDamage < keys.Number("minhealthdmg", 0f)) continue; // func_break.cpp:829
                Transform root = actor.Object.transform;
                var hull = actor.Object.GetComponent<Collider>();
                Bounds bounds = hull ? hull.bounds : new Bounds(root.position, new Vector3(32f, 72f, 32f) * unit);
                if (!FireBoxOverlaps(bounds.min, bounds.max, mins, maxs) ||
                    !FireBoxOverlaps(bounds.min, bounds.max, hitMins, hitMaxs)) continue;
                if (FireLineBlocked(center, bounds.center, root)) continue;
                // func_break.cpp:846-850 and props.cpp:100-180: GetBreakableDamage leaves DMG_BURN unchanged.
                if (actor.BreakHealth < 0f) actor.BreakHealth = healthValue;
                actor.BreakHealth -= outputDamage;
                if (actor.BreakHealth <= 0f)
                    Input(actor, "Break", outputDamage.ToString(CultureInfo.InvariantCulture), fire.Actor.Object);
            }
            return nearby;
        }
    }

    // server/fire.cpp:339-1210 CFire
    internal sealed class SourceFire : MonoBehaviour
    {
        // fire.h:11-19
        internal const uint Infinite = 0x1, Smokeless = 0x2, StartOn = 0x4, StartFull = 0x8, DontDrop = 0x10,
            NoGlow = 0x20, DiePermanent = 0x80;
        // fire.cpp:47-74 and 65-74 convars at their defaults
        private const float HeightHU = 256f, WidthHU = 128f, MaxHeatLevel = 64f, ThinkInterval = .1f,
            SpreadDamageMultiplier = 2f, AbsorbRate = 3f, IncomingHeatScale = .1f, DamageScaleRate = .1f,
            DamageBase = 1f, GrowthRate = 1f, HeatScale = 1f, DamageInterval = 1f;

        internal SourceEntityIO IO;
        internal SourceEntityIO.Actor Actor;
        internal uint Flags;
        internal bool Enabled, Burning;
        private SourceParticleEffect flames;
        private bool flamesTried;
        internal float Heat, HeatAbsorb, MaxHeat, AttackTime, Fuel, FireSize, DamageScale;
        internal int FireType;
        private bool didActivate, goOutThink;
        private float lastHeat, nextThink, damageTime;
        private float visualScale, visualFrom, visualTarget, visualStart, visualTime, emitTimer;
        private AudioSource plasmaSound;

        // fire.cpp:721-753 CFire::Spawn
        internal void SpawnFire(SourceBsp.Entity entity)
        {
            var keys = entity.Keys;
            Flags = entity.SpawnFlags;
            FireSize = keys.Number("firesize");
            AttackTime = keys.Number("fireattack");
            DamageScale = keys.Number("damagescale");
            FireType = (int)keys.Number("firetype");
            HeatAbsorb = keys.Number("ignitionpoint") * .05f; // fire.cpp:730-734
            Heat = 0f;
            Fuel = 0f;
            MaxHeat = MaxHeatLevel * (FireSize / HeightHU);
            if ((Flags & StartFull) != 0) Heat = MaxHeat;
            Enabled = keys.Number("startdisabled") == 0f;
            if (!Enabled) Disable(); // fire.cpp:739-747
        }

        // fire.cpp:757-771 CFire::Activate
        internal void ActivateFire()
        {
            if (!didActivate && (Flags & StartOn) != 0)
            {
                Heat = MaxHeat;
                StartFire();
            }
            didActivate = true;
        }

        // fire.cpp:693-717 CFire::StartFire
        internal void StartFire()
        {
            if (Burning) return;
            Vector3 position = transform.position;
            if ((Flags & DontDrop) == 0)
                position = IO.FireDropPoint(position, SourceBsp.Units);
            uint saved = Flags;
            Flags |= StartOn;
            Init(position, FireSize, AttackTime, Actor.Entity.Keys.Number("health", 0f), Flags, FireType);
            StartBurn();
            Flags = saved;
        }

        // fire.cpp:823-858 CFire::Init
        private void Init(Vector3 position, float size, float attackTime, float fuel, uint flags, int fireType)
        {
            AttackTime = attackTime;
            Flags = flags;
            FireType = fireType;
            if ((flags & Infinite) != 0) fuel = 0f;
            Fuel = fuel;
            if (Fuel != 0f) Flags |= DiePermanent;
            transform.position = position;
            FireSize = size;
            MaxHeat = MaxHeatLevel * (FireSize / HeightHU);
            if ((Flags & StartFull) != 0) Heat = MaxHeat;
            lastHeat = 0f;
        }

        // fire.cpp:861-876 CFire::Start
        private void StartBurn()
        {
            Burning = true;
            visualScale = visualFrom = visualTarget = 1f;
            visualTime = 0f;
            emitTimer = 0f;
            if (FireType == 1 && !plasmaSound)
            {
                var clip = IO.LoadMapSound("Fire.Plasma"); // fire.cpp:808 EmitSound
                if (clip)
                {
                    plasmaSound = gameObject.AddEmitter();
                    plasmaSound.clip = clip;
                    plasmaSound.loop = true;
                    plasmaSound.spatialBlend = 1f;
                    plasmaSound.maxDistance = 4096f * SourceBsp.Units;
                    plasmaSound.mute = IO.RouteSound(Actor.Object, plasmaSound, clip, 75);
                    plasmaSound.Play();
                }
            }
            IO.Fire(Actor, "OnIgnited", Actor.Object);
            damageTime = 0f;
            goOutThink = false;
            nextThink = Time.time + ThinkInterval;
            UpdateFire(ThinkInterval); // BurnThink: think right now (fire.cpp:873)
        }

        // fire.cpp:1096-1131 CFire::AddHeat
        internal void AddHeat(float heat, bool selfHeat)
        {
            if (!Enabled || Actor == null || Actor.Removed || !Actor.Object) return;
            if (!selfHeat && Heat > 0f) heat *= IncomingHeatScale;
            bool start = Heat <= 0f;
            if (HeatAbsorb > 0f)
            {
                float absorbDamage = heat * AbsorbRate;
                if (absorbDamage > HeatAbsorb)
                {
                    heat -= HeatAbsorb / AbsorbRate;
                    HeatAbsorb = 0f;
                }
                else
                {
                    HeatAbsorb -= absorbDamage;
                    heat = 0f;
                }
            }
            Heat += heat;
            if (start && Heat > 0f && !Burning) StartFire();
            if (Heat > MaxHeat) Heat = MaxHeat;
        }

        // fire.cpp:662-669 CFire::Disable
        internal void Disable()
        {
            Enabled = false;
            if (Heat > 0f) GoOut();
        }

        // fire.cpp:1078-1085 CFire::GoOutInSeconds
        internal void GoOutInSeconds(float seconds)
        {
            ScaleEffect(0f, seconds);
            goOutThink = true;
            nextThink = Time.time + seconds;
        }

        // fire.cpp:1188-1208 CFire::GoOut
        private void GoOut()
        {
            IO.Fire(Actor, "OnExtinguished", Actor.Object);
            DestroyEffect();
            Heat = Mathf.Min(0f, Heat - 20f);
            lastHeat = Heat;
            goOutThink = false;
            nextThink = float.MaxValue;
            if ((Flags & DiePermanent) != 0)
            {
                IO.RemoveFireActor(Actor, Actor.Object);
                return;
            }
            // SetToOutSize: the hit box shrinks to +-8 HU; GPhys has no per-entity hit box to resize.
        }

        private void DestroyEffect()
        {
            Burning = false;
            goOutThink = false;
            visualScale = visualFrom = visualTarget = 0f;
            visualTime = 0f;
            if (plasmaSound)
            {
                plasmaSound.Stop();
                Destroy(plasmaSound);
                plasmaSound = null;
            }
        }

        private void ScaleEffect(float target, float time)
        {
            if (time <= 0f)
            {
                visualFrom = visualTarget = visualScale = target;
                visualTime = 0f;
                return;
            }
            visualFrom = visualScale;
            visualTarget = target;
            visualStart = Time.time;
            visualTime = time;
        }

        // fire.cpp:919-1048 CFire::Update, called with FIRE_THINK_INTERVAL by BurnThink (fire.cpp:1066-1071)
        private void UpdateFire(float simTime)
        {
            if (Fuel != 0f)
            {
                Fuel -= simTime;
                if (Fuel <= 0f)
                {
                    GoOutInSeconds(1f);
                    return;
                }
            }
            float strength = Heat / MaxHeatLevel;
            if (Heat != lastHeat)
            {
                lastHeat = Heat;
                ScaleEffect(MaxHeat > 0f ? Mathf.Clamp01(Heat / MaxHeat) : 0f, .5f);
            }
            float addedHeat = (AttackTime > 0f ? MaxHeat / AttackTime : MaxHeat) * simTime * GrowthRate;
            AddHeat(addedHeat, true);
            if (Actor == null || Actor.Removed) return;
            float outputHeat = strength * Heat;
            bool hasDims = Heat > 0f && MaxHeat > 0f;
            float damageRadius = 0f, boxHeight = 0f;
            if (hasDims)
            {
                // fire.cpp:891-916 GetFireDimensions
                float scale = Heat / MaxHeat;
                damageRadius = Mathf.Max(16f, scale * FireSize * (WidthHU / HeightHU) * .5f * SpreadDamageMultiplier);
                boxHeight = FireSize * scale;
            }
            int outputDamage = 0;
            bool damage = false;
            if (damageTime <= Time.time)
            {
                damageTime = Time.time + DamageInterval;
                // fire.cpp:983 assigns the float expression to an int.
                outputDamage = (int)((DamageBase + outputHeat * DamageScaleRate * DamageScale) * DamageInterval);
                if (outputDamage != 0) damage = true;
            }
            Vector3 origin = transform.position;
            var nearby = IO.FireAreaDamage(this, origin, damageRadius, boxHeight, outputDamage, damage);
            outputHeat *= HeatScale * simTime;
            if (nearby.Count > 0)
            {
                outputHeat /= nearby.Count;
                foreach (var other in nearby) other.AddHeat(outputHeat, false);
            }
        }

        private void Update()
        {
            if ((Burning || goOutThink) && Time.time >= nextThink)
            {
                if (goOutThink)
                {
                    goOutThink = false;
                    nextThink = float.MaxValue;
                    GoOut();
                }
                else
                {
                    nextThink = Time.time + ThinkInterval; // fire.cpp:1068 SetNextThink before Update
                    UpdateFire(ThinkInterval);
                }
            }
            UpdateVisual(Time.deltaTime);
        }

        // client/c_fire_smoke.cpp: fire particles scale with heat; HL2FXLibrary::Fire is one emission step.
        private void UpdateVisual(float dt)
        {
            if (visualTime > 0f)
            {
                float t = Mathf.Clamp01((Time.time - visualStart) / visualTime);
                visualScale = Mathf.Lerp(visualFrom, visualTarget, t);
                if (t >= 1f) visualTime = 0f;
            }
            if (!Burning || visualScale <= .02f || FireSize <= 0f)
            {
                flames?.Stop();
                flames = null;
                flamesTried = false;
                return;
            }
            // C_FireSmoke::Start picks one by size and leaves it be. plasma never got a particle file.
            if (flames == null && !flamesTried && FireType != 1)
            {
                flamesTried = true;
                string size = Mathf.FloorToInt(FireSize / 36f) switch { 0 => "tiny", 1 => "small", 2 => "medium", _ => "large" };
                flames = IO.Effect("env_fire_" + size + ((Flags & Smokeless) == 0 ? "_smoke" : ""), transform.position, Quaternion.identity);
            }
            if (flames != null || !HL2FXLibrary.Ready) return;
            emitTimer -= dt;
            if (emitTimer > 0f) return;
            emitTimer = .075f;
            HL2FXLibrary.Instance.Fire(transform.position, FireSize, visualScale,
                (Flags & Smokeless) == 0, (Flags & NoGlow) == 0, FireType == 1);
        }
    }
}
