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
using UnityEngine.SceneManagement;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.PitFamily
{
    internal sealed class PitDroneSpike : MonoBehaviour
    {
        internal const string EffectsPath = "assets/bundledassets/gphys/models/betterpitdrone/effects/";
        private const string SpikePrefab = "assets/bundledassets/gphys/prefabs/pitdronespike_p.prefab";

        private const float Speed = 900f * PitDrone.Unit;
        private const float StickDepth = 6f * PitDrone.Unit;
        private const float StickLifetime = 90f;
        private const float ModelScale = .5f;

        private static GameObject spikePrefab, sprayPrefab;
        private static Material trailMaterial;
        private static bool precached;

        private PitDrone owner;
        private Vector3 velocity;
        private float expires;
        private bool stuck;
        private TrailRenderer trail;

        internal static void Precache()
        {
            if (precached) return;
            precached = true;
            var plugin = Plugin.Instance;
            spikePrefab = plugin.LoadAsset<GameObject>(SpikePrefab);
            sprayPrefab = plugin.LoadAsset<GameObject>(EffectsPath + "pit drone spit spray.prefab");
            trailMaterial = plugin.LoadAsset<Material>(EffectsPath + "pit drone spike trail.mat");
        }

        internal static void Spray(PitDrone owner, Vector3 origin, Vector3 direction)
        {
            if (!sprayPrefab || !owner) return;
            var obj = Instantiate(sprayPrefab, origin, Quaternion.identity);
            if (owner.gameObject.scene != obj.scene) SceneManager.MoveGameObjectToScene(obj, owner.gameObject.scene);
            var particles = obj.GetComponent<ParticleSystem>();
            if (!particles) { Destroy(obj, .5f); return; }
            particles.Play();
            for (int i = 0; i < 10; i++)
            {
                particles.Emit(new ParticleSystem.EmitParams
                {
                    position = origin,
                    velocity = (direction + Random.insideUnitSphere * .25f) * (110f * PitDrone.Unit) * Random.Range(.6f, 1.2f),
                    startLifetime = Random.Range(.18f, .45f)
                }, 1);
            }
            Destroy(obj, .5f);
        }

        internal static void Shoot(PitDrone owner, Vector3 origin, Vector3 direction)
        {
            Precache();
            if (!spikePrefab || !owner) return;

            var obj = Instantiate(spikePrefab, origin, Quaternion.LookRotation(direction));
            if (owner.gameObject.scene != obj.scene) SceneManager.MoveGameObjectToScene(obj, owner.gameObject.scene);
            obj.transform.localScale = Vector3.one * ModelScale;

            var spike = obj.AddComponent<PitDroneSpike>();
            spike.owner = owner;
            spike.velocity = direction * Speed;
            spike.expires = Time.time + 8f;
            spike.StartTrail();
        }

        private void StartTrail()
        {
            if (!trailMaterial) return;
            trail = gameObject.AddComponent<TrailRenderer>();
            trail.material = trailMaterial;
            trail.time = .2f;
            trail.startWidth = 1f * PitDrone.Unit / ModelScale;
            trail.endWidth = 0f;
            trail.numCapVertices = 0;
            trail.textureMode = LineTextureMode.Tile;
            trail.alignment = LineAlignment.View;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.startColor = new Color32(197, 194, 11, 192);
            trail.endColor = new Color32(197, 194, 11, 0);
        }

        private void FixedUpdate()
        {
            if (stuck) return;
            if (Time.time >= expires || !owner) { Destroy(gameObject); return; }

            float distance = velocity.magnitude * Time.fixedDeltaTime;
            var direction = velocity.normalized;
            if (owner.Trace(transform.position, direction, distance, .02f, out var hit))
            {
                SpikeTouch(hit, direction);
                return;
            }
            transform.position += velocity * Time.fixedDeltaTime;
        }

        private void SpikeTouch(RaycastHit hit, Vector3 direction)
        {
            float pitch = Random.Range(1.20f, 1.40f);

            if (PitDrone.DamageTarget(hit.collider, PitDrone.SpitDamage, DamageType.Bullet, owner))
                PlayAt("xbow_hitbod1", hit.point, pitch);
            else
                PlayAt("xbow_hit1", hit.point, pitch);

            if (hit.rigidbody || !hit.collider || hit.collider.transform.root != hit.collider.transform)
            {
                Destroy(gameObject);
                return;
            }

            Stick(hit, direction);
        }

        private void Stick(RaycastHit hit, Vector3 direction)
        {
            stuck = true;
            transform.position = hit.point - direction * StickDepth;
            transform.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            if (trail) trail.emitting = false;
            Destroy(gameObject, StickLifetime);
        }

        private static void PlayAt(string clip, Vector3 position, float pitch)
        {
            var sound = PitDrone.WeaponSound(clip);
            if (!sound) return;
            var host = new GameObject("PitDroneSpikeImpact");
            host.transform.position = position;
            var source = host.AddComponent<AudioSource>();
            source.clip = sound;
            source.pitch = pitch;
            source.spatialBlend = 1f;
            source.maxDistance = 75f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.Play();
            Destroy(host, sound.length / Mathf.Max(.01f, pitch) + .1f);
        }
    }
}
