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

namespace GPhys.Types.Objects
{
    internal sealed class RetroBullsquidSpit : MonoBehaviour
    {
        internal const string EffectsPath = "assets/bundledassets/gphys/models/retrosquid/effects/";
        private static GameObject projectilePrefab, sprayPrefab;
        private static Material splatMaterial;

        private RetroBullsquid owner;
        private Vector3 velocity;
        private float expires;
        private bool authoritative;

        internal static void Precache()
        {
            if (projectilePrefab && sprayPrefab && splatMaterial) return;
            var plugin = Plugin.Instance;
            projectilePrefab = plugin.LoadAsset<GameObject>(EffectsPath + "retro bullsquid projectile.prefab");
            sprayPrefab = plugin.LoadAsset<GameObject>(EffectsPath + "retro bullsquid spray.prefab");
            splatMaterial = plugin.LoadAsset<Material>(EffectsPath + "retro bullsquid splat.mat");
        }

        internal static void Launch(RetroBullsquid owner, Vector3 origin, Vector3 direction, bool authoritative = true)
        {
            if (!projectilePrefab) return;
            var obj = InstantiateEffect(projectilePrefab, owner, origin);
            var particles = obj.GetComponent<ParticleSystem>();
            particles.Play();
            particles.Emit(1);
            var spit = obj.AddComponent<RetroBullsquidSpit>();
            spit.owner = owner;
            spit.authoritative = authoritative;
            spit.velocity = direction * (900f * RetroBullsquid.Unit);
            spit.expires = Time.time + 4f;
            Spray(owner, origin, direction, 15, 3.99f);
        }

        private static GameObject InstantiateEffect(GameObject prefab, RetroBullsquid owner, Vector3 position)
        {
            var obj = Instantiate(prefab, position, Quaternion.identity);
            if (owner.gameObject.scene != obj.scene) SceneManager.MoveGameObjectToScene(obj, owner.gameObject.scene);
            return obj;
        }

        private static void Spray(RetroBullsquid owner, Vector3 origin, Vector3 direction, int count, float speed)
        {
            if (!sprayPrefab) return;
            var obj = InstantiateEffect(sprayPrefab, owner, origin);
            var particles = obj.GetComponent<ParticleSystem>();
            particles.Play();
            for (int i = 0; i < count; i++)
            {
                particles.Emit(new ParticleSystem.EmitParams
                {
                    position = origin,
                    velocity = (direction + Random.insideUnitSphere * .25f) * speed * Random.Range(.6f, 1.2f),
                    startLifetime = Random.Range(.18f, .45f)
                }, 1);
            }
            Destroy(obj, .5f);
        }

        private void FixedUpdate()
        {
            if (Time.time >= expires || !owner) { Destroy(gameObject); return; }
            float distance = velocity.magnitude * Time.fixedDeltaTime;
            if (owner.Trace(transform.position, velocity.normalized, distance, .025f, out var hit))
            {
                var clip = RetroBullsquid.Sound("acid1");
                if (clip) AudioSource.PlayClipAtPoint(clip, hit.point);
                clip = RetroBullsquid.Sound(Random.value < .5f ? "spithit1" : "spithit2");
                if (clip) AudioSource.PlayClipAtPoint(clip, hit.point);
                if (!authoritative || !RetroBullsquid.DamageTarget(hit.collider, 10f, DamageType.Acid, owner))
                {
                    if (splatMaterial) DecalSystem.Project(hit, splatMaterial, "Acid", .38f, 12f);
                    Spray(owner, hit.point + hit.normal * .025f, hit.normal, 5, .57f);
                }
                Destroy(gameObject);
                return;
            }
            transform.position += velocity * Time.fixedDeltaTime;
        }
    }
}

