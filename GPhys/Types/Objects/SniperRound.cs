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
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    // sniperbullet from hl2/proto_sniper.cpp. it actually flies, so you can hear it, and it goes through thin walls.
    internal sealed class SniperRound : MonoBehaviour
    {
        internal const float Speed = 6000f, Range = 8192f;
        private const float HU = HL2Props.HU;
        private const int Penetrations = 3;

        internal Action Missed;
        private Transform shooter;
        private List<Transform> ignored;
        private string attacker;
        private Vector3 direction;
        private float damage, playerDamage, boom, travelled;
        private int impacts;
        private bool boomed, cosmetic, silentImpact, networked;

        internal static SniperRound Fire(Vector3 from, Vector3 direction, Transform shooter, string attacker, float damage,
            float playerDamage, List<Transform> ignored = null, bool cosmetic = false, bool silentImpact = false, bool networked = false)
        {
            var round = new GameObject("SniperRound").AddComponent<SniperRound>();
            direction.Normalize();
            round.transform.SetPositionAndRotation(from, Quaternion.LookRotation(direction));
            round.shooter = shooter;
            round.attacker = attacker;
            round.direction = direction;
            round.damage = damage;
            round.playerDamage = playerDamage;
            round.cosmetic = cosmetic;
            round.silentImpact = silentImpact;
            round.networked = networked;
            round.ignored = ignored ?? new List<Transform>();
            if (shooter && !round.ignored.Contains(shooter)) round.ignored.Add(shooter);
            float length = round.Trace(from, Range * HU, out var wall) ? wall.distance : Range * HU;
            round.boom = Time.time + length / (Speed * HU) * .5f;
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.FollowTracer(round.transform, HL2FXLibrary.TracerType.Gunship);
            return round;
        }

        private bool Trace(Vector3 from, float distance, out RaycastHit nearest)
        {
            nearest = default;
            float best = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(from, direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= best || Ignores(hit.transform)) continue;
                best = hit.distance;
                nearest = hit;
            }
            return nearest.collider;
        }

        private bool Ignores(Transform hit)
        {
            foreach (var skip in ignored)
                if (skip && hit.IsChildOf(skip)) return true;
            return false;
        }

        private void FixedUpdate()
        {
            Vector3 at = transform.position;
            if (!boomed && Time.time >= boom)
            {
                boomed = true;
                Play("npc_sniper_sonicboom", at, .65f, Random.Range(.95f, 1.06f), 6f, 150f);
            }
            float step = Speed * HU * Time.fixedDeltaTime;
            if (!Trace(at, step, out var hit))
            {
                transform.position = at + direction * step;
                travelled += step;
                if (travelled > Range * 2f * HU) Destroy(gameObject);
                return;
            }
            Strike(at);
            impacts++;
            bool flesh = hit.collider.GetComponentInParent<Abstracts.GNPC>() || AGrunt.HitTarget(hit.collider);
            // six steps of 2 units looking for air on the other side.
            Vector3 past = hit.point + direction * (12f * HU);
            if (!flesh && impacts < Penetrations && hit.collider.Raycast(new Ray(past, -direction), out var exit, 12f * HU))
            {
                transform.position = exit.point + direction * (.5f * HU);
                return;
            }
            transform.position = hit.point;
            if (!flesh) Missed?.Invoke();
            Destroy(gameObject);
        }

        private void Strike(Vector3 from)
        {
            var shots = ShootLibrary.Instance;
            if (!shots) return;
            float scale = shots.ShotDamageMultiplier(BulletType.Rifle, playerDamage);
            if (cosmetic)
            {
                if (!silentImpact) shots.ReplayNetworkShot(BulletType.Rifle, from, direction, shooter, scale);
                return;
            }
            shots.FireShot(BulletType.Rifle, from, from + direction, shooter, (target, _, point) =>
            {
                var npc = target.GetComponentInParent<Abstracts.GNPC>();
                if (npc) npc.TakeDamage(damage, GTHealth.DamageType.Bullet, point, -direction, attacker);
                else if (GameBindings.IsPlayer(target.gameObject) && GTHealth.Instance)
                    GTHealth.Instance.Damage(playerDamage, GTHealth.DamageType.Bullet, attacker);
            }, scale, new List<Transform>(ignored), networked, 0f);
        }

        internal static void Play(string clip, Vector3 at, float volume, float pitch = 1f, float near = 2f, float far = 80f)
        {
            var sound = GSounds.Get(clip);
            if (!sound) return;
            var source = new GameObject("Sniper " + clip).AddComponent<AudioSource>();
            source.transform.position = at;
            source.clip = sound;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.volume = volume;
            source.pitch = pitch;
            source.minDistance = near;
            source.maxDistance = far;
            source.Play();
            Object.Destroy(source.gameObject, sound.length / pitch + .1f);
        }
    }

    internal sealed class SniperLaser
    {
        private static readonly Color Blue = new(0f, 100f / 255f, 1f);
        private LineRenderer beam;

        internal bool Lit => beam && beam.enabled;

        internal void Points(Vector3 from, Vector3 to)
        {
            if (!beam)
            {
                var material = CombineTurrets.SpriteMaterial("Icons/effects/bluelaser1", "bluelaser1");
                if (!material) return;
                beam = new GameObject("SniperLaser").AddComponent<LineRenderer>();
                beam.sharedMaterial = material;
                beam.useWorldSpace = true;
                beam.positionCount = 2;
                beam.textureMode = LineTextureMode.Stretch;
                beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                beam.receiveShadows = false;
                beam.startColor = beam.endColor = Blue;
            }
            beam.enabled = true;
            beam.SetPosition(0, from);
            beam.SetPosition(1, to);
            beam.startWidth = Width(from);
            beam.endWidth = Width(to);
        }

        // one unit wide, but never thinner than a pixel.
        private static float Width(Vector3 at) =>
            Mathf.Max(HL2Props.HU, Camera.main ? Vector3.Distance(Camera.main.transform.position, at) * .0015f : 0f);

        internal void Hide() { if (beam) beam.enabled = false; }
        internal void Remove() { if (beam) Object.Destroy(beam.gameObject); }
    }
}
