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
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Crossbow : HLVRWeaponBase
    {
        private bool loaded = true;
        private bool triggerWasDown;
        private bool secondaryWasDown;
        private bool zoomed;

        public override HLVRAmmoKind PocketKind => HLVRAmmoKind.Bolt;
        protected override HandRest SupportRest => new HandRest(GripStyle.Under, "foregrip", new Vector3(0f, .01f, 0f), FingerCurl.Cradle);
        protected override int ClipSize => 1;
        protected override int LoadedRounds => loaded ? 1 : 0;
        protected override int StartingReserve => 5;
        protected override string PocketPartName => "Rebar";
        protected override string[] PocketGrabSounds => new[] { "RPG_AmmoGrab_DAv01a" };
        protected override float SocketRadius => .09f;
        protected override Vector3 ModelForward => Vector3.left;

        private void Start()
        {
            CacheParts();
            Transform rebar = FindDeep(transform, "rebar");
            if (rebar != null) shootPoint = MakeAim(rebar, "hlvr_aim");
            fireCooldown = 0.3f;
            damage = 75f;
            if (shootSounds == null || shootSounds.Length == 0)
                shootSounds = new[] { GSounds.Get("xbow_fire1") };
            if (emptyClickSounds == null || emptyClickSounds.Length == 0)
                emptyClickSounds = new[] { GSounds.Get("dryfire_pistol") };
            // hl2 zooms it to 20.
            Scope = WeaponScope.OnGlass(this, "vr_crossbow_lens", 20f, .35f);
            PlayState("idle");
        }

        protected override bool WantsZoom => (zoomed || DesktopMouse.Attack2) && !IsReloading();

        private void Update()
        {
            if (!HeldByMe())
            {
                triggerWasDown = false;
                secondaryWasDown = false;
                return;
            }
            if (!canShoot && Time.time - lastShotTime >= fireCooldown) canShoot = true;
            HandleReloadInput();

            bool secondary = SecondaryPressed(false);
            if (secondary && !secondaryWasDown) zoomed = !zoomed;
            secondaryWasDown = secondary;

            bool trigger = TriggerHeld(false);
            if (trigger && !triggerWasDown && canShoot)
            {
                if (loaded) Shoot(false);
                else PlayRandomClip(emptyClickSounds);
            }
            triggerWasDown = trigger;
        }

        public override void Shoot(bool leftHand)
        {
            if (!loaded || !canShoot) return;
            loaded = false;
            GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "shoot");
            VibrationManager.GunshotVibration(leftHand);
            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("crossbow", "recoil");
            canShoot = false;
            lastShotTime = Time.time;
            PlayNetworkShotEffects();
            FireScent();
        }

        internal override void PlayNetworkShotEffects()
        {
            shootEffect?.Play();
            PlayRandomClip(shootSounds);
            PlayState("fire");
            var visual = PocketVisual;
            if (visual != null && visual.mesh != null && shootPoint != null)
            {
                bool mine = devHoldable == null || devHoldable.isMine;
                Vector3 origin = transform.TransformPoint(visual.localPosition);
                Vector3 aim = mine ? DesktopMouse.AimFrom(origin, AimForward) : AimForward;
                CrossbowBolt.Fire(visual, origin, Quaternion.FromToRotation(AimForward, aim) * transform.rotation * visual.localRotation, aim, mine,
                    mine && GorillaTagger.Instance ? GorillaTagger.Instance.transform : transform, transform);
            }
            SetPartVisible("Rebar", false);
        }

        protected override bool CanAccept() => !loaded;

        protected override bool WantsQuickReload => !loaded && Reserve > 0;

        protected override IEnumerator QuickReload()
        {
            TakeInHand(1);
            yield return new WaitForSeconds(.7f);
            LoadFromHand();
            yield return new WaitForSeconds(.2f);
        }

        protected override bool Accept(ref int rounds)
        {
            if (loaded || rounds <= 0) return false;
            rounds--;
            loaded = true;
            Step("load");
            return true;
        }

        protected override void ApplyStep(string step)
        {
            if (step != "load") return;
            SetPartVisible("Rebar", true);
            PlayState("idle");
            PlaySound("xbow_reload1");
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Sparks(transform.TransformPoint(PocketVisual.localPosition), 1, 1, Vector3.zero);
            PlayRandomSound("bolt_load1", "bolt_load2");
        }
    }

    internal sealed class CrossbowBolt : MonoBehaviour
    {
        const float HU = .019f;
        const float AirSpeed = 2500f * HU;
        const float Damage = 100f;
        const float SkewerHealth = 200f;
        const float LethalDamage = 500f;
        private Vector3 velocity;
        private HL2FXLibrary.BoltGlow glow;
        private float gravityScale = .05f;
        private bool flying = true, damages;
        private Transform shooter, gun;
        private Quaternion meshFromFlight;
        private float removeAt;
        private readonly RaycastHit[] hits = new RaycastHit[16];

        private readonly List<Transform> ignoreRoots = new List<Transform>();
        private GPhys.Abstracts.GNPC waitingNpc;
        private float waitUntil;
        private GameObject ragdoll;
        private bool bound;
        private Rigidbody carried;
        private Vector3 carriedLocalPos;
        private Quaternion carriedLocalRot;
        private CollisionDetectionMode carriedMode;

        internal static void Fire(HLVRWeaponBase.PartVisual visual, Vector3 origin, Quaternion meshRotation, Vector3 direction,
            bool damages, Transform shooter, Transform gun)
        {
            var go = new GameObject("CrossbowBolt");
            go.AddComponent<MeshFilter>().sharedMesh = visual.mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = visual.materials;
            var bolt = go.AddComponent<CrossbowBolt>();
            direction.Normalize();
            bolt.velocity = direction * AirSpeed;
            bolt.damages = damages;
            bolt.shooter = shooter;
            bolt.gun = gun;
            bolt.meshFromFlight = Quaternion.Inverse(Quaternion.LookRotation(direction, Vector3.up)) * meshRotation;
            bolt.removeAt = Time.time + 10f;
            go.transform.SetPositionAndRotation(origin, meshRotation);
            if (HL2FXLibrary.Ready) bolt.glow = HL2FXLibrary.Instance.CreateBoltGlow(go.transform, direction);
        }

        private bool Ignored(Collider c)
        {
            if (c.isTrigger) return true;
            Transform t = c.transform;
            if (gun && t.IsChildOf(gun)) return true;
            if (GorillaLocomotion.GTPlayer.Instance && t.IsChildOf(GorillaLocomotion.GTPlayer.Instance.transform)) return true;
            if (GorillaTagger.Instance && GorillaTagger.Instance.offlineVRRig && t.IsChildOf(GorillaTagger.Instance.offlineVRRig.transform)) return true;
            for (int i = 0; i < ignoreRoots.Count; i++)
                if (ignoreRoots[i] && t.IsChildOf(ignoreRoots[i])) return true;
            return false;
        }

        private void Update()
        {
            if (Time.time > removeAt) { Destroy(gameObject); return; }
            if (waitingNpc != null || (ragdoll == null && bound == false && waitUntil > 0f))
            {
                if (Time.time > waitUntil || waitingNpc == null) Destroy(gameObject);
                return;
            }
            if (ragdoll != null && !bound) Bind();
            if (bound && carried == null && ragdoll == null && transform.parent == null && !flying) { Destroy(gameObject); return; }
            if (!flying) return;
            float dt = Time.deltaTime;
            velocity += Physics.gravity * (gravityScale * dt);
            Vector3 start = transform.position;
            float dist = velocity.magnitude * dt;
            Vector3 dir = velocity.normalized;
            int n = Physics.RaycastNonAlloc(start, dir, hits, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit best = default;
            float bestDist = float.MaxValue;
            for (int i = 0; i < n; i++)
                if (hits[i].distance < bestDist && !Ignored(hits[i].collider)) { best = hits[i]; bestDist = hits[i].distance; }
            var rig = damages ? GPhys.PhysNetwork.PhysNetworking.FindPossessionPlayer(start, dir, Mathf.Min(bestDist, dist), 0f) : null;
            if (rig && ShootLibrary.Instance != null)
            {
                ShootLibrary.Instance.FireShot(BulletType.Rifle, start, start + dir, shooter, null,
                    ShootLibrary.Instance.ShotDamageMultiplier(BulletType.Rifle, Damage), new List<Transform> { gun }, true, 0f);
                Play(Random.value < .5f ? "xbow_hitbod1" : "xbow_hitbod2", rig.headMesh.transform.position);
                Destroy(gameObject);
                return;
            }
            WaterEffects.Bullet(start, start + dir * Mathf.Min(bestDist, dist));
            if (bestDist < float.MaxValue) Touch(best, dir);
            else transform.SetPositionAndRotation(start + dir * dist, Quaternion.LookRotation(dir, Vector3.up) * meshFromFlight);
        }

        private void FixedUpdate()
        {
            if (!carried) return;
            carried.MovePosition(transform.position + transform.rotation * carriedLocalPos);
            carried.MoveRotation(transform.rotation * carriedLocalRot);
        }

        private void Touch(RaycastHit hit, Vector3 dir)
        {
            var npc = hit.collider.GetComponentInParent<GPhys.Abstracts.GNPC>();
            if (npc != null && !bound && waitUntil <= 0f && !npc.IsDead && npc.RagdollCounterpart != null &&
                npc.deathCreatesRagdoll && npc.CurrentHealth < SkewerHealth)
            {
                Skewer(npc, hit, dir);
                return;
            }
            bool creature = npc != null || hit.collider.GetComponentInParent<VRRig>() != null;
            if (damages && ShootLibrary.Instance != null)
                ShootLibrary.Instance.FireShot(BulletType.Rifle, hit.point - dir * .05f, hit.point + dir * .05f, shooter, null,
                    ShootLibrary.Instance.ShotDamageMultiplier(BulletType.Rifle, Damage), new List<Transform> { gun }, true, 0f);
            if (creature)
            {
                Play(Random.value < .5f ? "xbow_hitbod1" : "xbow_hitbod2", hit.point);
                Destroy(gameObject);
                return;
            }
            Play(Random.value < .5f ? "xbow_hit1" : "xbow_hit2", hit.point);
            bool dry = !WaterEffects.Inside(hit.point, out _);
            float speed = velocity.magnitude;
            float hitDot = Vector3.Dot(hit.normal, -dir);
            if (!carried && hitDot < .5f && speed > 100f * HU)
            {
                Vector3 reflection = 2f * hit.normal * hitDot + dir;
                velocity = reflection.normalized * speed * .75f;
                if (dry && HL2FXLibrary.Ready) HL2FXLibrary.Instance.Sparks(hit.point, 1, 1, Vector3.zero);
                gravityScale = 1f;
                transform.SetPositionAndRotation(hit.point + hit.normal * .01f, Quaternion.LookRotation(velocity, Vector3.up) * meshFromFlight);
                return;
            }
            flying = false;
            glow?.Remove();
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.BoltStuck(hit.point - dir * .03f, dry);
            transform.SetPositionAndRotation(hit.point - dir * .03f, Quaternion.LookRotation(dir, Vector3.up) * meshFromFlight);
            if (hit.rigidbody && !hit.rigidbody.isKinematic && carried)
            {
                var joint = carried.gameObject.AddComponent<FixedJoint>();
                joint.connectedBody = hit.rigidbody;
                joint.enableCollision = false;
                StopCarrying(Vector3.zero);
                bound = true;
            }
            if (hit.rigidbody) transform.SetParent(hit.rigidbody.transform, true);
        }

        // HL2-style: a bolt that kills a light NPC carries its ragdoll and pins it where it lands.
        private void Skewer(GPhys.Abstracts.GNPC npc, RaycastHit hit, Vector3 dir)
        {
            Play(Random.value < .5f ? "xbow_hitbod1" : "xbow_hitbod2", hit.point);
            ignoreRoots.Add(npc.transform);
            transform.SetPositionAndRotation(hit.point, Quaternion.LookRotation(dir, Vector3.up) * meshFromFlight);
            waitingNpc = npc;
            waitUntil = Time.time + 1f;
            npc.RagdollClaim += Claim;
            // The kill goes through the normal shot path so it replicates like any other damage;
            // remote copies of this bolt wait at the hit point until the death arrives.
            if (damages && ShootLibrary.Instance != null)
                ShootLibrary.Instance.FireShot(BulletType.Rifle, hit.point - dir * .05f, hit.point + dir * .05f, shooter, null,
                    ShootLibrary.Instance.ShotDamageMultiplier(BulletType.Rifle, LethalDamage), new List<Transform> { gun }, true, 0f);
            if (waitingNpc != null) transform.SetParent(npc.transform, true);
        }

        private void Claim(GameObject body)
        {
            if (this == null || !body) return;
            waitingNpc = null;
            ragdoll = body;
            ignoreRoots.Add(body.transform);
            transform.SetParent(null, true);
        }

        private void Bind()
        {
            bound = true;
            removeAt = Time.time + 20f;
            Vector3 tip = transform.position;
            Rigidbody best = null;
            float bestDist = float.MaxValue;
            foreach (var rb in ragdoll.GetComponentsInChildren<Rigidbody>())
            {
                if (!rb || GPhys.Types.Objects.Ragdoll.IsHelperBody(ragdoll.transform, rb)) continue;
                float d = (rb.worldCenterOfMass - tip).sqrMagnitude;
                foreach (var col in rb.GetComponents<Collider>())
                    if (col && col.enabled && !col.isTrigger) d = Mathf.Min(d, (col.ClosestPoint(tip) - tip).sqrMagnitude);
                if (d < bestDist) { bestDist = d; best = rb; }
            }
            if (!best) { Destroy(gameObject); return; }

            var pose = ragdoll.GetComponent<GPhys.PhysNetwork.NpcBodyPose>();
            if (pose && pose.Owner != null)
            {
                flying = false;
                transform.SetParent(best.transform, true);
                return;
            }

            foreach (var joint in ragdoll.GetComponentsInChildren<CharacterJoint>())
                joint.enableProjection = true;
            carried = best;
            Quaternion inv = Quaternion.Inverse(transform.rotation);
            carriedLocalPos = inv * (best.position - tip);
            carriedLocalRot = inv * best.rotation;
            carriedMode = carried.collisionDetectionMode;
            carried.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            carried.isKinematic = true;
            velocity *= .7f;
        }

        private void StopCarrying(Vector3 releaseVelocity)
        {
            if (!carried) { carried = null; return; }
            carried.isKinematic = false;
            carried.collisionDetectionMode = carriedMode;
            carried.velocity = releaseVelocity;
            carried.angularVelocity = Vector3.zero;
            carried = null;
        }

        private void OnDestroy()
        {
            if (waitingNpc != null) waitingNpc.RagdollClaim -= Claim;
            StopCarrying(flying ? velocity : Vector3.zero);
        }

        private static void Play(string name, Vector3 at)
        {
            var clip = GSounds.Get(name);
            if (clip) AudioSource.PlayClipAtPoint(clip, at);
        }
    }
}
