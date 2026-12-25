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
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        // guns, bangs and shiny lines for anything a mapper can put a trigger on.
        private readonly RaycastHit[] combatHits = new RaycastHit[48];

        internal AudioSource MapSound(string name, Vector3 position, GameObject owner, float volume = 1f, bool everywhere = false)
        {
            var clip = string.IsNullOrEmpty(name) ? null : loadSound?.Invoke(name);
            if (!clip) return null;
            var obj = new GameObject("map sound " + name);
            obj.transform.SetParent(transform, false);
            obj.transform.position = position;
            var source = obj.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = volume;
            source.spatialBlend = everywhere ? 0f : 1f;
            source.maxDistance = 4096f * SourceBsp.Units;
            source.mute = RouteSound(owner, source, clip, everywhere ? 0 : 85);
            source.Play();
            Destroy(obj, clip.length + .1f);
            return source;
        }

        internal AudioSource LoopSound(string name, Transform parent, float volume = 1f)
        {
            var clip = string.IsNullOrEmpty(name) ? null : loadSound?.Invoke(name);
            if (!clip) return null;
            var obj = new GameObject("map loop " + name);
            obj.transform.SetParent(parent, false);
            var source = obj.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.volume = volume;
            source.spatialBlend = 1f;
            source.maxDistance = 2048f * SourceBsp.Units;
            source.Play();
            return source;
        }

        // CBeam for code that owns its own beam. widths are source units, same as the sdk calls.
        internal sealed class MapBeam
        {
            private LineRenderer line;
            private Material material;
            private Color color;
            private float noise;
            internal bool Visible => line && line.enabled;
            internal Vector3 End => line ? line.GetPosition(line.positionCount - 1) : Vector3.zero;

            internal MapBeam(SourceEntityIO map, string texture, Color color, float width, float endWidth)
            {
                this.color = color;
                var obj = new GameObject("map beam");
                obj.transform.SetParent(map.transform, false);
                line = obj.AddComponent<LineRenderer>();
                line.positionCount = 2;
                line.useWorldSpace = true;
                line.shadowCastingMode = ShadowCastingMode.Off;
                line.receiveShadows = false;
                material = map.visualGeometry?.BeamVisual(texture);
                if (material)
                {
                    material.SetFloat("_SourceUnlit", 1);
                    material.SetFloat("_Cull", (float)CullMode.Off);
                    material.SetFloat("_Opacity", 1f);
                    material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    material.SetFloat("_DstBlend", (float)BlendMode.One);
                    material.SetFloat("_ZWrite", 0);
                    material.renderQueue = (int)RenderQueue.Transparent;
                    line.sharedMaterial = material;
                }
                Width(width, endWidth);
                Bright(1f);
            }

            internal void Width(float start, float end)
            {
                if (!line) return;
                line.startWidth = start * SourceBsp.Units;
                line.endWidth = end * SourceBsp.Units;
            }

            internal void Bright(float alpha, float endAlpha = -1f)
            {
                if (!line) return;
                line.startColor = new Color(color.r, color.g, color.b, alpha);
                line.endColor = new Color(color.r, color.g, color.b, endAlpha < 0f ? alpha : endAlpha);
            }

            internal void Points(Vector3 from, Vector3 to)
            {
                if (!line) return;
                if (noise <= 0f)
                {
                    line.positionCount = 2;
                    line.SetPosition(0, from);
                    line.SetPosition(1, to);
                    return;
                }
                const int parts = 16;
                line.positionCount = parts + 1;
                for (int i = 0; i <= parts; i++)
                    line.SetPosition(i, Vector3.Lerp(from, to, i / (float)parts) +
                        (i is 0 or parts ? Vector3.zero : Random.insideUnitSphere * (noise * SourceBsp.Units)));
            }

            internal void Show(bool on) { if (line) line.enabled = on; }

            // SetNoise. the line gets a wobble that changes every frame, like the renderer does it.
            internal void Noise(float amplitude) => noise = amplitude;

            internal void Remove()
            {
                if (line) Destroy(line.gameObject);
                line = null;
            }
        }

        // a CSprite that plays itself out and leaves.
        internal void FlashSprite(string texture, Vector3 position, float scale, float seconds, bool additive, float rise = 0f)
        {
            var material = visualGeometry?.MapVisual(texture, ".vmt");
            if (!material) return;
            var obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
            obj.name = "map flash " + texture;
            Destroy(obj.GetComponent<Collider>());
            obj.transform.SetParent(transform, false);
            obj.transform.position = position;
            var image = material.mainTexture;
            obj.transform.localScale = new Vector3(image ? image.width : 32, image ? image.height : 32, 1f) *
                ((scale > 0f ? scale : 1f) * SourceBsp.Units);
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            material.SetFloat("_SourceUnlit", 1);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            material.SetFloat("_ZWrite", 0);
            material.renderQueue = (int)RenderQueue.Transparent;
            obj.AddComponent<Billboard>().flipLookat = true;
            if (rise > 0f) StartCoroutine(Rise());
            Destroy(obj, seconds);

            System.Collections.IEnumerator Rise()
            {
                while (obj)
                {
                    obj.transform.position += Vector3.up * (rise * SourceBsp.Units * Time.deltaTime);
                    yield return null;
                }
            }
        }

        // nearest solid thing on the line that isn't the shooter's own stuff.
        internal bool MapTrace(Vector3 from, Vector3 to, out RaycastHit nearest, params Transform[] ignored)
        {
            nearest = default;
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < 1e-5f) return false;
            int count = Physics.RaycastNonAlloc(from, delta / length, combatHits, length, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = combatHits[i];
                if (found && hit.distance >= nearest.distance) continue;
                bool skip = false;
                foreach (var part in ignored) if (part && hit.collider.transform.IsChildOf(part)) { skip = true; break; }
                if (skip) continue;
                nearest = hit;
                found = true;
            }
            return found;
        }

        // MASK_SOLID_BRUSHONLY. bodies, npcs and players don't stop it.
        internal bool WorldTrace(Vector3 from, Vector3 to, out RaycastHit nearest)
        {
            nearest = default;
            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length < 1e-5f) return false;
            int count = Physics.RaycastNonAlloc(from, delta / length, combatHits, length, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = combatHits[i];
                if (found && hit.distance >= nearest.distance || hit.rigidbody && !hit.rigidbody.isKinematic ||
                    hit.collider.GetComponentInParent<GNPC>() || IsLocalPlayer(hit.collider.gameObject)) continue;
                nearest = hit;
                found = true;
            }
            return found;
        }

        internal bool TraceReaches(RaycastHit hit, Transform target) =>
            target && hit.collider && (hit.collider.transform.IsChildOf(target) ||
                IsLocalPlayer(target.gameObject) && IsLocalPlayer(hit.collider.gameObject) ||
                hit.collider.GetComponentInParent<GNPC>() is { } npc && npc.transform == target);

        internal bool SeesTarget(Vector3 from, Vector3 to, Transform target, params Transform[] ignored) =>
            !MapTrace(from, to, out var hit, ignored) || TraceReaches(hit, target);

        internal static Vector3 BodyTarget(Transform target)
        {
            if (!target) return Vector3.zero;
            if (target.GetComponentInParent<GNPC>() is { } npc) return npc.WorldSpaceCenter();
            var collider = target.GetComponentInChildren<Collider>();
            return collider && collider.enabled ? collider.bounds.center : target.position;
        }

        internal Vector3 EyesOf(Transform target)
        {
            if (!target) return Vector3.zero;
            if (target.GetComponentInParent<GNPC>() is { } npc) return npc.EyePosition();
            if (IsLocalPlayer(target.gameObject) && PlayerEye) return PlayerEye.position;
            return BodyTarget(target);
        }

        internal Vector3 VelocityOf(Transform target)
        {
            if (!target) return Vector3.zero;
            if (IsLocalPlayer(target.gameObject)) return SourceGameHooks.PlayerVelocity;
            if (target.GetComponentInParent<UnityEngine.AI.NavMeshAgent>() is { enabled: true } agent) return agent.velocity;
            var body = target.GetComponentInParent<Rigidbody>();
            return body ? body.linearVelocity : Vector3.zero;
        }

        internal bool TargetAlive(Transform target)
        {
            if (!target) return false;
            if (target.GetComponentInParent<GNPC>() is { } npc) return !npc.IsDead;
            return !IsLocalPlayer(target.gameObject) || !SourceGameHooks.PlayerDead;
        }

        // one bullet out of FireBullets. spread is the sine of the cone like the VECTOR_CONE defines.
        internal Vector3 FireMapBullet(Vector3 from, Vector3 direction, float spread, float damage, float playerDamage,
            Transform shooter, float range, params Transform[] ignored)
        {
            direction.Normalize();
            if (spread > 0f)
            {
                float x, y;
                do
                {
                    x = Random.Range(-.5f, .5f) + Random.Range(-.5f, .5f);
                    y = Random.Range(-.5f, .5f) + Random.Range(-.5f, .5f);
                } while (x * x + y * y > 1f);
                Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
                if (right.sqrMagnitude < .5f) right = Vector3.right;
                direction = (direction + right * (x * spread) + Vector3.Cross(direction, right) * (y * spread)).normalized;
            }
            mapShot = true;
            try { SourceGameHooks.FireBullet(from, direction, range * SourceBsp.Units, shooter, damage, playerDamage, new List<Transform>(ignored)); }
            finally { mapShot = false; }
            Vector3 end = from + direction * (range * SourceBsp.Units);
            if (!MapTrace(from, end, out var hit, ignored)) return end;
            HurtMapActor(hit.collider, damage, shooter ? shooter.gameObject : null);
            return hit.point;
        }

        // props and glass, the people get hurt somewhere else.
        internal bool HurtMapActor(Collider struck, float damage, GameObject activator)
        {
            if (!struck || damage <= 0f || struck.GetComponentInParent<GNPC>() || IsLocalPlayer(struck.gameObject)) return false;
            for (var pose = struck.transform; pose && pose != transform; pose = pose.parent)
            {
                if (ActorOf(pose.gameObject) is not { } actor || actor.Removed || actor.TemplateOnly) continue;
                if (actor.Logic is { TakesHits: true } mortal) return mortal.Hurt(damage, Hit.Bullet, struck.bounds.center, activator);
                string kind = actor.Entity.Kind;
                var frozen = pose.GetComponent<SourceFrozenProp>();
                if (!IsBreakableKind(kind))
                {
                    if (frozen) frozen.Hurt(0f);
                    return false;
                }
                var keys = actor.Entity.Keys;
                float health = keys.Number("health");
                bool prop = kind.StartsWith("prop_", StringComparison.Ordinal);
                if (health <= 0f || !prop && actor.Entity.HasFlag(BreakTriggerOnly) || damage < keys.Number("minhealthdmg"))
                {
                    if (frozen && health <= 0f) frozen.Hurt(0f);
                    return false;
                }
                if (actor.BreakHealth < 0f) actor.BreakHealth = health;
                actor.BreakHealth -= damage;
                if (frozen) frozen.Hurt(actor.BreakHealth);
                if (actor.BreakHealth <= 0f) Input(actor, "Break", damage.ToString(CultureInfo.InvariantCulture), activator);
                return true;
            }
            return false;
        }

        // m_takedamage == DAMAGE_YES
        internal bool CanHurt(Collider struck)
        {
            for (var pose = struck.transform; pose && pose != transform; pose = pose.parent)
                if (ActorOf(pose.gameObject) is { Removed: false } actor)
                    return actor.Logic is { TakesHits: true } || IsBreakableKind(actor.Entity.Kind) && actor.Entity.Keys.Number("health") > 0f &&
                        (actor.Entity.Kind.StartsWith("prop_", StringComparison.Ordinal) || !actor.Entity.HasFlag(BreakTriggerOnly));
            return struck.GetComponentInParent<GNPC>() || IsLocalPlayer(struck.gameObject);
        }

        // RadiusDamage without an env_explosion in the room.
        internal void MapBlast(Vector3 origin, float radius, float damage, GameObject activator, Actor ignored = null)
        {
            ExplosionRadiusDamage(null, origin, radius, damage, 0, activator, ignored);
            RecordNoise(origin, transform, CombatNoise | BlastNoise, Mathf.Max(128, radius * 1.5f), .25f);
        }

        internal static bool TryVector(string text, out Vector3 vector)
        {
            vector = default;
            var parts = (text ?? "").Split(new[] { ' ', '[', ']' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3 || !TryNumber(parts[0], out float x) || !TryNumber(parts[1], out float y) || !TryNumber(parts[2], out float z)) return false;
            vector = new Vector3(x, y, z);
            return true;
        }

        // CSoundEnt::InsertSound for whoever has ears.
        internal void InsertAiSound(Vector3 origin, int mask, float volume, float duration, Transform owner = null)
        {
            if (duration <= 0f) return;
            aiSounds.Add(new AiSoundEvent { Origin = origin, Volume = volume, Expires = Time.time + duration, Mask = mask });
            RecordNoise(origin, owner ? owner : transform, mask, volume, duration);
        }

        internal bool TouchingVolume(Actor volume) => volume != null && !volume.Removed && volume.Enabled && touching.Contains(volume);
    }
}
