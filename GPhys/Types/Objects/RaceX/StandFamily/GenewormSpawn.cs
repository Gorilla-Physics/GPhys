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

namespace GPhys.Types.Objects.RaceX.StandFamily
{
    internal sealed class GenewormSpawn : MonoBehaviour
    {
        private const int MaxBeams = 8;
        private const float Tick = .1f;
        private const float GrowPerTick = .1f;
        private const float ShrinkPerTick = .075f;
        private const float WarpDuration = 3f;
        private const float BlastDamage = 1000f;
        private const float BlastRadius = 128f;
        private const float BeamTrace = 512f;

        private static readonly Color32 FlyingLight = new(207, 214, 0, 255);
        private static readonly Color32 WaitingLight = new(207, 0, 214, 255);
        private static readonly Color32 BeamColour = new(255, 255, 0, 255);

        private Geneworm owner;
        private GameObject sprite;
        private Light halo;
        private AudioSource voice;

        private Vector3 velocity;
        private float scale = .95f;
        private float spriteWidth = GenewormEffects.BossGlowWidth;

        private bool launched, warping, trooperDropped;
        private float birthTime, warpTime, nextTick;
        private int beams;

        internal bool Launched => launched;

        internal static GenewormSpawn Create(Geneworm owner, Transform anchor)
        {
            GenewormEffects.Precache();
            if (!GenewormEffects.Orifice) return null;

            var obj = new GameObject("GeneWormOrifice");
            obj.transform.SetParent(anchor, false);
            obj.transform.localPosition = Vector3.zero;
            if (owner.gameObject.scene != obj.scene)
                SceneManager.MoveGameObjectToScene(obj, owner.gameObject.scene);

            var spawn = obj.AddComponent<GenewormSpawn>();
            spawn.owner = owner;
            spawn.sprite = GenewormEffects.Sprite("Glow", GenewormEffects.Orifice,
                GenewormEffects.BossGlowWidth * spawn.scale, obj.transform);
            spawn.halo = GenewormEffects.ELight(obj, 96f, WaitingLight);
            spawn.voice = obj.AddEmitter();
            spawn.voice.spatialBlend = 1f;
            spawn.voice.minDistance = 4f;
            spawn.voice.maxDistance = 90f;
            spawn.nextTick = Time.time;
            return spawn;
        }

        internal void Launch(Vector3 origin, Vector3 aim, float speed, float birthDelay)
        {
            transform.SetParent(null, true);
            transform.position = origin;
            velocity = aim.normalized * speed;
            launched = true;
            birthTime = Time.time + birthDelay;

            if (sprite) Destroy(sprite);
            spriteWidth = GenewormEffects.Tele1Width;
            sprite = GenewormEffects.Sprite("Teleport", GenewormEffects.Teleport,
                spriteWidth * scale, transform);
            if (halo) halo.color = FlyingLight;
        }

        private void FixedUpdate()
        {
            if (!owner) { Destroy(gameObject); return; }
            if (launched) transform.position += velocity * Time.fixedDeltaTime;
            if (Time.time < nextTick) return;
            nextTick = Time.time + Tick;
            RunSpawn();
        }

        private void RunSpawn()
        {
            if (!launched) return;

            if (Time.time <= birthTime)
            {
                Rescale(scale + GrowPerTick);
                return;
            }

            if (!warping)
            {
                velocity = Vector3.zero;
                warping = true;
                warpTime = Time.time + WarpDuration;
                var clip = GenewormEffects.Debris("beamstart2");
                if (clip && voice) voice.PlayOneShot(clip);
                return;
            }

            if (!trooperDropped)
            {
                if (warpTime - 1f < Time.time)
                {
                    DropTrooper();
                    return;
                }
                Blast();
                CreateWarpBeams(1);
                CreateWarpBeams(-1);
                return;
            }

            Rescale(scale - ShrinkPerTick);
            if (scale < .1f) Destroy(gameObject);
        }

        private void Rescale(float next)
        {
            scale = next;
            if (sprite) GenewormEffects.SetUnitScale(sprite.transform, spriteWidth * scale);
        }

        private void Blast()
        {
            var caught = Physics.OverlapSphere(transform.position, BlastRadius * Geneworm.Unit,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var collider in caught)
                owner.DamageAttackHit(collider, BlastDamage, DamageType.Shock);
        }

        private void DropTrooper()
        {
            trooperDropped = true;
            var start = transform.position + Vector3.up * (1000f * Geneworm.Unit);
            var place = transform.position;
            if (owner.Trace(start, Vector3.down, 2000f * Geneworm.Unit, 0f, out var floor))
                place = floor.point;
            place += Vector3.up * (48f * Geneworm.Unit);

            var rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            Plugin.Instance.SpawnShockTrooper(place, rotation);
        }

        private void CreateWarpBeams(int side)
        {
            GenewormEffects.Precache();
            if (beams >= MaxBeams || !GenewormEffects.Beam) return;

            var origin = transform.position +
                Vector3.up * (36f * Geneworm.Unit) +
                transform.right * (side * 16f * Geneworm.Unit) +
                transform.forward * (32f * Geneworm.Unit);

            float nearest = 1f;
            RaycastHit best = default;
            bool found = false;
            for (int i = 0; i < 3; i++)
            {
                var aim = transform.right * (side * Random.value) + Vector3.up * Random.Range(-1f, 1f);
                if (aim.sqrMagnitude < .0001f) continue;
                if (!owner.Trace(origin, aim.normalized, BeamTrace * Geneworm.Unit, 0f, out var hit))
                    continue;
                float fraction = hit.distance / (BeamTrace * Geneworm.Unit);
                if (fraction >= nearest) continue;
                nearest = fraction;
                best = hit;
                found = true;
            }

            if (!found) return;

            bool damageable = best.collider && best.collider.GetComponentInParent<GNPC>();

            var beam = GoldSrcVisualEffects.RuntimeBeam.Create(transform, GenewormEffects.Beam);
            beam.Configure(origin, best.point, 30f, damageable ? 20f : 80f, BeamColour,
                startEnt: transform);
            Destroy(beam.gameObject, 1f);
            beams++;
        }

        private void OnDestroy()
        {
            if (owner) owner.ForgetOrifice(this);
        }
    }
}
