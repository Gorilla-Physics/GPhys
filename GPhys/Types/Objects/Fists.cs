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

using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.XR;

namespace GPhys.Types.Objects
{
    // garrysmod/lua/weapons/weapon_fists.lua by Kilburn, robotboy655, MaxOfS2D & Tenrys. same names so the two can be read side by side.
    // no model and nothing in the bundle: the fists are yours.
    public sealed class Fists : MonoBehaviour
    {
        private const float HU = .019f;
        private const float HitDistance = 48f * HU;
        private const float HitDelay = .2f;
        private const float HitForceScale = 80f * HU;
        private const float SwingCooldown = .9f;
        private const int ComboCount = 2;
        private const float ComboResetTime = .1f;
        // fists_draw is 41 frames at 30, played at sv_defaultdeployspeed 4.
        private const float DeployTime = 40f / 30f / 4f;
        private const float RagdollMass = 85f;
        // half of HitSize, source's z is our y.
        private static readonly Vector3 HitSize = new Vector3(10f, 8f, 10f) * HU;

        private enum Punch { Left, Right, Uppercut }

        private readonly RaycastHit[] hits = new RaycastHit[32];
        private GPhysHoldable holdable;
        private AudioSource source;
        private float nextPrimaryFire, nextMeleeAttack;
        private int combo;
        private Punch anim;

        // for the player animations: goes up once a swing.
        internal int Swings { get; private set; }
        internal bool RightHand => anim != Punch.Left;
        internal int Combo => combo;
        internal string ViewAnim => anim switch { Punch.Left => "fists_left", Punch.Right => "fists_right", _ => "fists_uppercut" };

        private void Awake()
        {
            holdable = GetComponent<GPhysHoldable>();
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 1.5f;
            source.maxDistance = 25f;
        }

        // Deploy
        private void OnEnable()
        {
            nextPrimaryFire = Time.time + DeployTime;
            combo = 0;
            foreach (var hand in vrHands) hand.primed = false;
        }

        // Holster
        private void OnDisable() => nextMeleeAttack = 0f;

        private void Update()
        {
            if (!holdable || !holdable.isMine || !holdable.isHeld) return;
            if (HEVSuit.IsDesktop)
            {
                if (Time.time >= nextPrimaryFire)
                {
                    if (DesktopMouse.Attack) PrimaryAttack(false);
                    else if (DesktopMouse.Attack2) PrimaryAttack(true);
                }
            }
            else VrPunches();
            Think();
        }

        internal void PrimaryAttack(bool right)
        {
            Swing(right);
            nextMeleeAttack = Time.time + HitDelay;
            nextPrimaryFire = Time.time + SwingCooldown;
        }

        private void Swing(bool right)
        {
            anim = combo >= ComboCount ? Punch.Uppercut : right ? Punch.Right : Punch.Left;
            Swings++;
            PlaySwing();
            PhysNetworking.SendWeaponAction(holdable, "punch");
        }

        private void Think()
        {
            if (nextMeleeAttack > 0f && Time.time > nextMeleeAttack)
            {
                nextMeleeAttack = 0f;
                var view = GorillaTagger.Instance && GorillaTagger.Instance.mainCamera ? GorillaTagger.Instance.mainCamera.transform : null;
                if (view) DealDamage(view.position, view.forward, view.right, HitDistance);
            }
            if (Time.time > nextPrimaryFire + ComboResetTime) combo = 0;
        }

        internal void DealDamage(Vector3 from, Vector3 aim, Vector3 right, float reach)
        {
            // the world isn't a valid entity in lua, so a line into a wall still gets a go with the hull.
            bool landed = Trace(from, aim, reach, false, out var tr);
            if ((!landed || !IsEntity(tr.collider)) && Trace(from, aim, reach, true, out var hull))
            {
                tr = hull;
                landed = true;
            }
            if (!landed)
            {
                combo = 0;
                return;
            }
            PlayHit();
            PhysNetworking.SendWeaponAction(holdable, "punchhit");

            float scale = Crowbar.phys_pushscale.GetFloat();
            Vector3 up = Vector3.Cross(aim, right);
            Vector3 force = anim switch
            {
                Punch.Left => right * 4912f + aim * 9998f,   // yes we need those specific numbers
                Punch.Right => right * -4912f + aim * 9989f,
                _ => up * 5158f + aim * 10012f,
            } * scale;
            // math.random with two numbers includes both ends.
            float damage = anim == Punch.Uppercut ? Random.Range(12, 25) : Random.Range(8, 13);
            bool hit = Hurt(tr, damage, force);

            var body = tr.rigidbody;
            if (body && !body.isKinematic)
                body.AddForceAtPosition(aim * (HitForceScale * body.mass * scale), tr.point, ForceMode.Impulse);

            combo = hit && anim != Punch.Uppercut ? combo + 1 : 0;
        }

        private bool Hurt(in RaycastHit tr, float damage, Vector3 force)
        {
            var target = tr.collider;
            if (GoldSrcActor.ApplyHit(target, damage, gameObject)) return true;
            var npc = target.GetComponentInParent<GNPC>();
            if (npc)
            {
                if (npc.IsDead) return false;
                // SetDamageForce only matters to the ragdoll, so wait and see if there is one.
                Vector3 point = tr.point, velocity = force * (HU / RagdollMass);
                System.Action<GameObject> fling = body => Ragdoll.ApplyHitImpulse(body, velocity, point);
                npc.RagdollClaim += fling;
                npc.TakeDamage(damage, GTHealth.DamageType.Normal, tr.point, tr.normal);
                if (npc && !npc.IsDead) npc.RagdollClaim -= fling;
                return true;
            }
            var explosive = target.GetComponentInParent<ExplosiveObject>();
            if (explosive)
            {
                explosive.TryExplode();
                return true;
            }
            return RetroPlayerTargets.DamageRemote(target.transform, damage, "fists");
        }

        private static bool IsEntity(Collider c) => c && (c.attachedRigidbody || c.GetComponentInParent<GNPC>() || c.GetComponentInParent<VRRig>() ||
            c.GetComponentInParent<ExplosiveObject>() || c.GetComponent<GoldSrcActor>());

        private bool Trace(Vector3 from, Vector3 aim, float reach, bool hull, out RaycastHit best)
        {
            // other players are triggers in this game.
            int n = hull ? Physics.BoxCastNonAlloc(from, HitSize, aim, hits, Quaternion.identity, reach, ~0, QueryTriggerInteraction.Collide) :
                Physics.RaycastNonAlloc(from, aim, hits, reach, ~0, QueryTriggerInteraction.Collide);
            best = default;
            float nearest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].distance >= nearest || IsMe(hits[i].collider) || !RetroPlayerTargets.IsAttackCollider(hits[i].collider)) continue;
                best = hits[i];
                nearest = best.distance;
            }
            if (!best.collider) return false;
            if (best.distance <= 0f)
            {
                // started inside it, and unity says that happened at the middle of the map.
                best.point = best.collider is MeshCollider { convex: false } or TerrainCollider ? from + aim * HitSize.z : best.collider.ClosestPoint(from);
                best.normal = -aim;
            }
            return true;
        }

        private static bool IsMe(Collider c)
        {
            var t = c.transform;
            var tagger = GorillaTagger.Instance;
            return GTPlayer.Instance && t.IsChildOf(GTPlayer.Instance.transform) ||
                tagger && (t.IsChildOf(tagger.transform) || tagger.offlineVRRig && t.IsChildOf(tagger.offlineVRRig.transform));
        }

        private void PlaySwing() => Play("throw", .7f);
        private void PlayHit() => Play("body_medium_impact_hard" + Random.Range(1, 7), .8f);

        private void Play(string name, float volume)
        {
            var clip = WeaponSelectPack.Clip(name);
            if (clip && source) source.PlayOneShot(clip, volume);
        }

        internal void ReplaySwing() => PlaySwing();
        internal void ReplayHit() => PlayHit();

        // real hands do their own swinging. grip makes a fist, otherwise every step you take would be a punch at the floor.
        private const float VrSwingSpeed = 2.5f, VrCooldown = .35f, VrReach = .15f;

        private sealed class VrHand
        {
            internal bool primed;
            internal Vector3 last, velocity;
            internal float next;
        }

        private readonly VrHand[] vrHands = { new(), new() };

        private void VrPunches()
        {
            var player = GTPlayer.Instance;
            if (!player || Time.deltaTime <= 0f) return;
            for (int i = 0; i < 2; i++)
            {
                var state = vrHands[i];
                var hand = i == 0 ? player.LeftHand.controllerTransform : player.RightHand.controllerTransform;
                if (!hand) continue;
                Vector3 local = player.transform.InverseTransformPoint(hand.position);
                if (state.primed) state.velocity = Vector3.Lerp(state.velocity, player.transform.TransformVector(local - state.last) / Time.deltaTime, .5f);
                else state.velocity = Vector3.zero;
                state.last = local;
                state.primed = true;
                if (Time.time < state.next || state.velocity.magnitude < VrSwingSpeed ||
                    ControllerInputPoller.GripFloat(i == 0 ? XRNode.LeftHand : XRNode.RightHand) < .5f) continue;
                state.next = Time.time + VrCooldown;
                nextPrimaryFire = Mathf.Max(nextPrimaryFire, Time.time + SwingCooldown);
                Vector3 aim = state.velocity.normalized;
                Vector3 side = Vector3.Cross(Vector3.up, aim);
                Swing(i == 1);
                DealDamage(hand.position, aim, side.sqrMagnitude > .01f ? side.normalized : hand.right, VrReach);
            }
        }
    }
}
