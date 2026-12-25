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
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.SceneManagement;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.ShockFamily
{
    internal sealed class Spore : MonoBehaviour
    {
        internal enum SporeType { Grenade, Rocket }

        internal const string EffectsPath = "assets/bundledassets/gphys/models/betterstrooper/effects/";
        private const string WeaponPath = "assets/bundledassets/gphys/audio/weapons/";
        private const string SporePrefab = "assets/bundledassets/gphys/prefabs/sporegrenade_p.prefab";

        private const float Unit = ShockTrooper.Unit;

        internal const float Damage = 50f;
        private const float BlastRadius = 200f * Unit;
        private const float AiFuse = 4f;
        private const float PlayerFuse = 2f;
        private const float AiGravity = .5f;
        private const float AiFriction = .7f;
        private const float RocketSpeed = 1200f * Unit;
        private const float SplatTrace = 64f * Unit;
        private const string Attacker = "Spore";

        private static GameObject bodyPrefab;
        private static Material glowMaterial, burstMaterial, burstSmallMaterial, spitMaterial;
        private static bool precached;

        private GNPC owner;
        private SporeType kind;
        private bool isAi;
        private float igniteTime, soundDelay, nextTrail;
        private bool spent;
        private Rigidbody body;
        private GameObject glow;

        internal static void Precache()
        {
            if (precached) return;
            precached = true;
            var plugin = Plugin.Instance;
            bodyPrefab = plugin.LoadAsset<GameObject>(SporePrefab);
            glowMaterial = plugin.LoadAsset<Material>(EffectsPath + "shock glow.mat");
            burstMaterial = plugin.LoadAsset<Material>(EffectsPath + "spore burst.mat");
            burstSmallMaterial = plugin.LoadAsset<Material>(EffectsPath + "spore burst small.mat");
            spitMaterial = plugin.LoadAsset<Material>(EffectsPath + "spore spit.mat");
        }

        internal static Spore CreateSpore(Vector3 origin, Vector3 aim, GNPC owner,
            SporeType kind, bool isAi, bool puked)
        {
            Precache();
            if (!owner) return null;

            var obj = bodyPrefab
                ? Instantiate(bodyPrefab, origin, Quaternion.identity)
                : new GameObject("Spore");
            obj.name = "Spore";
            obj.transform.position = origin;
            if (owner.gameObject.scene != obj.scene) SceneManager.MoveGameObjectToScene(obj, owner.gameObject.scene);

            var spore = obj.AddComponent<Spore>();
            spore.owner = owner;
            spore.kind = kind;
            spore.isAi = isAi;

            var velocity = isAi ? aim : obj.transform.forward * RocketSpeed;
            obj.transform.rotation = velocity.sqrMagnitude > .0001f
                ? Quaternion.LookRotation(velocity.normalized) : Quaternion.identity;
            if (kind == SporeType.Grenade && !puked)
                obj.transform.rotation *= Quaternion.Euler(-(Random.Range(-5f, 5f) + 30f), 0f, 0f);

            spore.Launch(velocity);
            return spore;
        }

        private void Launch(Vector3 velocity)
        {
            body = GetComponent<Rigidbody>();
            if (!body) body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = false;
            body.useGravity = true;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.useGravity = kind == SporeType.Grenade || isAi;
            body.linearVelocity = velocity;
            if (isAi)
            {
                body.linearDamping = 1f - AiFriction;
                gravityScale = AiGravity;
            }

            if (!GetComponent<Collider>())
            {
                var hull = gameObject.AddComponent<SphereCollider>();
                hull.radius = 4f * Unit;
            }

            igniteTime = Time.time;
            soundDelay = Time.time;

            if (glowMaterial)
            {
                glow = ShockTrooperEffects.Sprite("SporeGlow", glowMaterial, 26f * Unit, transform,
                    new Color32(180, 180, 40, 255));
                glow.transform.localPosition = Vector3.zero;
            }
        }

        private float gravityScale = 1f;

        private void FixedUpdate()
        {
            if (spent) return;
            if (!owner) { Destroy(gameObject); return; }
            if (body && gravityScale != 1f)
                body.AddForce(Physics.gravity * (gravityScale - 1f), ForceMode.Acceleration);
        }

        private void Update()
        {
            if (spent) return;
            float fuse = isAi ? AiFuse : PlayerFuse;
            bool burning = kind != SporeType.Grenade || Time.time <= igniteTime + fuse;

            if (!burning) { Ignite(); return; }

            if (Time.time < nextTrail) return;
            nextTrail = Time.time + .03f;
            var direction = body && body.linearVelocity.sqrMagnitude > .01f
                ? body.linearVelocity.normalized : transform.forward;
            ShockTrooperEffects.Spray(owner, transform.position, direction, spitMaterial, 2, 20f * Unit);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (spent) return;
            var hit = collision.collider;
            if (!hit || hit.transform.IsChildOf(transform)) return;
            if (owner && hit.transform.IsChildOf(owner.transform)) return;

            bool damageable = hit.GetComponentInParent<GNPC>() ||
                RetroPlayerTargets.IsPlayer(hit.transform) || GameBindings.IsPlayer(hit.gameObject);

            if (kind == SporeType.Rocket || damageable)
            {
                if (damageable) ShockTrooper.DamageTarget(hit, Damage, DamageType.Blast);
                Ignite();
                return;
            }

            bool grounded = false;
            for (int i = 0; i < collision.contactCount; i++)
                if (collision.GetContact(i).normal.y > .55f) grounded = true;

            if (grounded && body) body.linearVelocity *= .5f;
            else if (Time.time > soundDelay)
            {
                soundDelay = Time.time + 1f;
                PlayAt("splauncher_bounce", transform.position, .25f);
            }
        }

        private void Ignite()
        {
            if (spent) return;
            spent = true;

            if (glow) Destroy(glow);
            PlayAt("splauncher_impact", transform.position, 1f);

            var direction = body && body.linearVelocity.sqrMagnitude > .01f
                ? body.linearVelocity.normalized : Vector3.down;
            var normal = Vector3.up;
            if (owner && owner.TryGetComponent<GNPC>(out _) &&
                Physics.Raycast(transform.position, direction, out var surface, SplatTrace,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                normal = surface.normal;
                DecalSystem.Project(surface, "spr_splt" + Random.Range(1, 4), 40f * Unit);
            }

            ShockTrooperEffects.Spray(owner, transform.position, normal, spitMaterial, 24, 40f * Unit);
            var burst = Random.value < .5f ? burstMaterial : burstSmallMaterial;
            if (burst)
            {
                var flash = ShockTrooperEffects.Sprite("SporeBurst", burst, 80f * Unit, null, Color.white);
                flash.transform.position = transform.position;
                if (owner && owner.gameObject.scene != flash.scene)
                    SceneManager.MoveGameObjectToScene(flash, owner.gameObject.scene);
                var sheet = flash.AddComponent<ShockTrooperEffects.SpriteSheet>();
                sheet.Play(4, 3, 20f);
                Destroy(flash, .6f);
            }
            var light = new GameObject("SporeFlash").AddComponent<Light>();
            light.transform.position = transform.position;
            light.type = LightType.Point;
            light.color = new Color32(15, 220, 40, 255);
            light.range = 100f * Unit;
            light.intensity = 4f;
            Destroy(light.gameObject, .5f);

            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (!npc || npc.IsDead) continue;
                if ((npc.WorldSpaceCenter() - transform.position).sqrMagnitude > BlastRadius * BlastRadius) continue;
                npc.TakeDamage(Damage, DamageType.Blast, Attacker);
            }
            var player = GNPC.GlobalGorillaTransform;
            var local = GorillaLocomotion.GTPlayer.Instance;
            if (player && local && local.headCollider) player = local.headCollider.transform;
            if (player && GTHealth.Instance &&
                (player.position - transform.position).sqrMagnitude <= BlastRadius * BlastRadius)
                GTHealth.Instance.Damage(Damage, DamageType.Blast, Attacker);

            Destroy(gameObject, .02f);
        }

        private static void PlayAt(string clip, Vector3 position, float volume)
        {
            var sound = Plugin.Instance.LoadAsset<AudioClip>(WeaponPath + clip + ".wav");
            if (sound) AudioSource.PlayClipAtPoint(sound, position, volume);
        }
    }
}
