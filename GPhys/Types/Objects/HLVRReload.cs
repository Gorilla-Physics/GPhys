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
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace GPhys.Types.Objects
{
    public enum HLVRAmmoKind
    {
        Pistol,
        SMG1,
        SMG1Grenade,
        AR2,
        AR2AltFire,
        Buckshot,
        Magnum,
        Rocket,
        Bolt,
        Grenade,
        Sniper,
    }

    public static class HLVRAmmo
    {
        private static readonly int[] reserve = new int[11];

        public static int Max(HLVRAmmoKind kind) => kind switch
        {
            HLVRAmmoKind.Pistol => 150,
            HLVRAmmoKind.SMG1 => 225,
            HLVRAmmoKind.SMG1Grenade => 3,
            HLVRAmmoKind.AR2 => 60,
            HLVRAmmoKind.AR2AltFire => 3,
            HLVRAmmoKind.Buckshot => 30,
            HLVRAmmoKind.Magnum => 12,
            HLVRAmmoKind.Rocket => 3,
            HLVRAmmoKind.Bolt => 10,
            HLVRAmmoKind.Grenade => 5,
            HLVRAmmoKind.Sniper => 25,
            _ => 0,
        };

        public static int Count(HLVRAmmoKind kind) => reserve[(int)kind];

        public static int Give(HLVRAmmoKind kind, int amount)
        {
            int before = reserve[(int)kind];
            reserve[(int)kind] = Mathf.Clamp(before + amount, 0, Max(kind));
            return reserve[(int)kind] - before;
        }

        public static int Take(HLVRAmmoKind kind, int wanted)
        {
            int got = Mathf.Min(wanted, reserve[(int)kind]);
            reserve[(int)kind] -= got;
            return got;
        }

        public static void FillAll()
        {
            for (int i = 0; i < reserve.Length; i++) reserve[i] = Max((HLVRAmmoKind)i);
        }
    }

    public sealed class HLVRAmmoItem : MonoBehaviour
    {
        internal static readonly List<HLVRAmmoItem> Loose = new List<HLVRAmmoItem>();

        public HLVRAmmoKind kind;
        public int rounds;
        internal Rigidbody body;
        internal bool held;
        internal HL2Grenade grenade;
        internal bool pinPulled;
        internal string dropSound;
        private float looseSince;
        private float lastImpactSound;

        internal static HLVRAmmoItem Create(HLVRAmmoKind kind, int rounds, HLVRWeaponBase.PartVisual visual)
        {
            var go = new GameObject("HLVR_" + kind);
            var item = go.AddComponent<HLVRAmmoItem>();
            item.kind = kind;
            item.rounds = rounds;
            if (visual != null && visual.mesh != null)
            {
                var view = new GameObject("Visual");
                view.transform.SetParent(go.transform, false);
                view.AddComponent<MeshFilter>().sharedMesh = visual.mesh;
                view.AddComponent<MeshRenderer>().sharedMaterials = visual.materials;
                var box = go.AddComponent<BoxCollider>();
                box.center = visual.mesh.bounds.center;
                box.size = Vector3.Max(visual.mesh.bounds.size, Vector3.one * .01f);
            }
            else
            {
                go.AddComponent<SphereCollider>().radius = .03f;
            }
            item.body = go.AddComponent<Rigidbody>();
            item.body.mass = .3f;
            item.body.interpolation = RigidbodyInterpolation.Interpolate;
            item.body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            item.dropSound = kind is HLVRAmmoKind.Pistol or HLVRAmmoKind.SMG1 or HLVRAmmoKind.AR2 or HLVRAmmoKind.Sniper
                ? (Random.value < .5f ? "Pistol_MagDrop_DAv01r01a" : "Pistol_MagDrop_DAv01r01b") : null;
            return item;
        }

        internal static HLVRAmmoItem CreateGrenade()
        {
            var prefab = Plugin.Instance ? Plugin.Instance.GrenadePrefab : null;
            if (!prefab) return null;
            var go = Instantiate(prefab);
            foreach (var old in go.GetComponentsInChildren<ExplosiveObject>(true)) Destroy(old);
            var item = go.AddComponent<HLVRAmmoItem>();
            item.kind = HLVRAmmoKind.Grenade;
            item.rounds = 1;
            item.grenade = HL2Grenade.Apply(go);
            if (item.grenade) item.grenade.armed = false;
            item.body = go.GetComponent<Rigidbody>() ?? go.AddComponent<Rigidbody>();
            return item;
        }

        private Transform holdHand;
        private Vector3 holdOffset;
        private Quaternion holdRotation = Quaternion.identity;
        internal Quaternion? alignTo;
        private RigidbodyInterpolation looseInterpolation;
        private CollisionDetectionMode looseDetection;

        internal void Hold(Transform hand, bool centred)
        {
            held = true;
            Loose.Remove(this);
            holdHand = hand;
            looseInterpolation = body.interpolation;
            looseDetection = body.collisionDetectionMode;
            body.interpolation = RigidbodyInterpolation.None;
            body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            body.isKinematic = true;
            body.useGravity = false;
            body.detectCollisions = false;
            transform.SetParent(null, true);
            Quaternion inv = Quaternion.Inverse(hand.rotation);
            holdOffset = centred ? Vector3.zero : inv * (transform.position - hand.position);
            holdRotation = inv * transform.rotation;
            FollowHand();
        }

        internal Pose? HandLocal { get; private set; }

        internal void Hold(Transform handBone, Pose local)
        {
            Hold(handBone, true);
            holdHand = null;
            HandLocal = local;
            transform.SetParent(handBone, false);
            float s = Mathf.Max(.001f, handBone.lossyScale.x);
            transform.localScale = Vector3.one / s;
            transform.localPosition = local.position;
            transform.localRotation = local.rotation;
        }

        internal void FollowHand()
        {
            if (!held || !holdHand) return;
            Quaternion rot = alignTo ?? holdHand.rotation * holdRotation;
            transform.SetPositionAndRotation(holdHand.position + holdHand.rotation * holdOffset, rot);
        }

        private void LateUpdate() => FollowHand();

        internal void Drop(Vector3 velocity, Vector3 angular)
        {
            held = false;
            holdHand = null;
            alignTo = null;
            HandLocal = null;
            transform.SetParent(null, true);
            transform.localScale = Vector3.one;
            body.isKinematic = false;
            body.useGravity = true;
            body.detectCollisions = true;
            body.interpolation = looseInterpolation == RigidbodyInterpolation.None ? RigidbodyInterpolation.Interpolate : looseInterpolation;
            body.collisionDetectionMode = looseDetection == CollisionDetectionMode.Discrete ? CollisionDetectionMode.ContinuousDynamic : looseDetection;
            body.velocity = velocity;
            body.angularVelocity = angular;
            looseSince = Time.time;
            if (!Loose.Contains(this)) Loose.Add(this);
        }

        internal void ThrowGrenade(Vector3 velocity, Vector3 angular)
        {
            Drop(velocity, angular);
            if (!pinPulled) return;
            Loose.Remove(this);
            if (grenade) grenade.armed = true;
            var ex = gameObject.AddComponent<ExplosiveObject>();
            ex.explosionData.IsLethal = false;
            ex.explosionData.DamageAmount = 125f;
            ex.explosionData.ExplosionRadius = 5f;
            if (HL2Grenade.ExplosionClips.Length > 0) ex.explosionData.BoomSFX = HL2Grenade.ExplosionClips;
            ex.explosionDelay = 3f;
            Destroy(this);
        }

        private void Update()
        {
            if (!held && Time.time - looseSince > 45f && kind != HLVRAmmoKind.Grenade) Destroy(gameObject);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (held || dropSound == null || collision.relativeVelocity.sqrMagnitude < .5f || Time.time - lastImpactSound < .2f) return;
            lastImpactSound = Time.time;
            var clip = GSounds.Get(dropSound);
            if (clip) AudioSource.PlayClipAtPoint(clip, transform.position, .8f);
        }

        private void OnDestroy() => Loose.Remove(this);
    }

    public sealed class HLVRHands : MonoBehaviour
    {
        private static HLVRHands instance;
        internal static HLVRAmmoItem HeldItem => instance ? instance.held : null;
        internal static bool HoldingRack => instance && instance.rackWeapon;
        internal static HLVRWeaponBase RackWeapon => instance ? instance.rackWeapon : null;

        private static float itemSeat;
        private static int itemSeatFrame = -10;
        internal static void ReportSeat(float amount)
        {
            itemSeat = amount;
            itemSeatFrame = Time.frameCount;
        }
        private static bool SeatDone => Time.frameCount - itemSeatFrame > 2 || itemSeat >= .95f;

        private static Transform LeftBone
        {
            get
            {
                var rig = GorillaTagger.Instance ? GorillaTagger.Instance.offlineVRRig : null;
                var centre = rig ? rig.leftHandTransform : null;
                if (!centre) return null;
                return centre.parent && centre.parent.name.StartsWith("hand.") ? centre.parent : centre;
            }
        }

        private static void HoldInHand(HLVRAmmoItem item, HLVRWeaponBase weapon, bool centred)
        {
            var bone = LeftBone;
            if (!bone)
            {
                item.Hold(LeftHand, centred);
                return;
            }
            Pose local = weapon && weapon.PocketKind == item.kind && item.kind != HLVRAmmoKind.Grenade
                ? weapon.ItemInHand(true, Scale)
                : new Pose(GorillaHand.GripCentre(true), Quaternion.identity);
            item.Hold(bone, local);
        }

        private HLVRAmmoItem held;
        private HLVRWeaponBase rackWeapon;
        private Vector3 rackGrabLocal;
        private bool wasInPocket;
        private float rackGrabValue;
        private bool leftGripWas, rightGripWas;
        private Vector3 lastLeft;
        private Quaternion lastLeftRot;
        private Vector3 leftVelocity, leftAngular;
        private bool hasLast;

        public static void Ensure()
        {
            if (instance) return;
            var go = new GameObject("HLVRHands");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<HLVRHands>();
        }

        private static float Scale => GTPlayer.Instance ? Mathf.Max(.01f, GTPlayer.Instance.scale) : 1f;
        private static Transform LeftHand => GorillaTagger.Instance ? GorillaTagger.Instance.leftHandTransform : null;
        private static Transform RightHand => GorillaTagger.Instance ? GorillaTagger.Instance.rightHandTransform : null;
        private static Transform Head => GTPlayer.Instance && GTPlayer.Instance.headCollider ? GTPlayer.Instance.headCollider.transform : null;

        private static bool LeftGrip() => ControllerInputPoller.instance != null && ControllerInputPoller.GetGrab(XRNode.LeftHand);
        private static bool RightGrip() => ControllerInputPoller.instance != null && ControllerInputPoller.GetGrab(XRNode.RightHand);

        private static Vector3 BodyLocal(Vector3 world)
        {
            var head = Head;
            if (!head) return new Vector3(0f, 99f, 0f);
            Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(head.up, Vector3.up);
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 rel = (world - head.position) / Scale;
            return new Vector3(Vector3.Dot(rel, right), rel.y, Vector3.Dot(rel, fwd));
        }

        internal static bool InAmmoPocket(Vector3 world)
        {
            Vector3 p = BodyLocal(world);
            bool shoulder = p.z < .1f && p.y > -.4f && p.y < .45f && Mathf.Abs(p.x) < .6f && (p.z < -.02f || Mathf.Abs(p.x) > .12f || p.y > .12f);
            bool hip = p.y < -.62f && p.y > -1.05f && Mathf.Abs(p.x) > .08f && Mathf.Abs(p.x) < .5f && p.z > -.3f && p.z < .25f;
            return shoulder || hip;
        }

        internal static bool InGrenadePocket(Vector3 world)
        {
            Vector3 p = BodyLocal(world);
            return p.y < -.22f && p.y > -.62f && Mathf.Abs(p.x) < .22f && p.z > -.05f && p.z < .3f;
        }

        internal static bool ClaimsLeftGrab(Vector3 hand)
        {
            if (instance && (instance.held || (instance.rackWeapon && !instance.rackWeapon.RackIsForegrip))) return true;
            var weapon = HLVRWeaponBase.Current;
            if (weapon && weapon.HasRack && !weapon.RackIsForegrip && weapon.NearRack(hand)) return true;
            if (FindLoose(hand)) return true;
            if (weapon && InAmmoPocket(hand)) return true;
            return HLVRAmmo.Count(HLVRAmmoKind.Grenade) > 0 && InGrenadePocket(hand) && (!weapon || !weapon.NearBody(hand, .1f));
        }

        private static HLVRAmmoItem FindLoose(Vector3 hand)
        {
            float best = .14f * Scale;
            HLVRAmmoItem found = null;
            foreach (var item in HLVRAmmoItem.Loose)
            {
                if (!item || item.held) continue;
                var col = item.GetComponent<Collider>();
                float d = col ? Mathf.Sqrt(col.bounds.SqrDistance(hand)) : Vector3.Distance(item.transform.position, hand);
                if (d < best) { best = d; found = item; }
            }
            return found;
        }

        private static void Buzz(bool left, float amp = .15f, float dur = .04f) =>
            GorillaTagger.Instance?.StartVibration(left, amp, dur);

        private void Update()
        {
            var left = LeftHand;
            if (!left) return;
            Vector3 pos = left.position;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (hasLast)
            {
                leftVelocity = Vector3.Lerp(leftVelocity, (pos - lastLeft) / dt, .6f);
                Quaternion dq = left.rotation * Quaternion.Inverse(lastLeftRot);
                dq.ToAngleAxis(out float ang, out Vector3 axis);
                if (ang > 180f) ang -= 360f;
                if (!float.IsNaN(axis.x)) leftAngular = axis * (ang * Mathf.Deg2Rad / dt);
            }
            lastLeft = pos;
            lastLeftRot = left.rotation;
            hasLast = true;

            var weapon = HLVRWeaponBase.Current;
            bool grip = LeftGrip();
            bool pressed = grip && !leftGripWas;
            bool released = !grip && leftGripWas;
            leftGripWas = grip;

            bool inPocket = !held && !rackWeapon && ((weapon && InAmmoPocket(pos)) || (HLVRAmmo.Count(HLVRAmmoKind.Grenade) > 0 && InGrenadePocket(pos)));
            if (inPocket && !wasInPocket) Buzz(true, .08f, .02f);
            wasInPocket = inPocket;

            if (pressed && !held && !rackWeapon) TryGrab(weapon, pos);

            if (rackWeapon)
            {
                if (!rackWeapon.isActiveAndEnabled || rackWeapon != weapon) ReleaseRack();
                else if (released) ReleaseRack();
                else
                {
                    float pulled = rackWeapon.RackPulled(pos, rackGrabLocal);
                    rackWeapon.DriveRack(Mathf.Clamp01(rackGrabValue + pulled));
                }
            }

            if (held)
            {
                bool fits = held.kind != HLVRAmmoKind.Grenade && weapon && weapon.PocketKind == held.kind;
                held.alignTo = fits && held.HandLocal == null ? weapon.ItemHoldRotation() : (Quaternion?)null;
                held.FollowHand();
                HandPoser.Request(true, held.kind == HLVRAmmoKind.Grenade ? FingerCurl.Grenade : fits ? weapon.InsertCurl : FingerCurl.Magazine);
                if (held.kind == HLVRAmmoKind.Grenade) UpdateGrenadePin();
                else if (weapon && SeatDone && weapon.TryAcceptItem(held))
                {
                    Buzz(true, .3f, .06f);
                    if (held.rounds <= 0 || held.kind != HLVRAmmoKind.Magnum)
                    {
                        Destroy(held.gameObject);
                        held = null;
                    }
                }
                if (held && released) ReleaseItem(weapon);
            }
            rightGripWas = RightGrip();
        }

        private void TryGrab(HLVRWeaponBase weapon, Vector3 hand)
        {
            if (weapon && weapon.HasRack && weapon.NearRack(hand))
            {
                rackWeapon = weapon;
                rackGrabLocal = weapon.RackGrabLocal(hand);
                rackGrabValue = weapon.RackValue;
                weapon.OnRackGrabbed();
                Buzz(true);
                return;
            }
            var loose = FindLoose(hand);
            if (loose)
            {
                held = loose;
                HoldInHand(held, weapon, false);
                Buzz(true);
                return;
            }
            if (weapon && InAmmoPocket(hand))
            {
                held = weapon.TakeFromPocket();
                if (held)
                {
                    HoldInHand(held, weapon, true);
                    Buzz(true, .2f, .05f);
                }
                else
                {
                    VRGUI.Instance?.ShowCaptionsText($"No {weapon.PocketKind} ammo left", Color.red, 1.5f, false);
                    Buzz(true, .05f, .02f);
                }
                return;
            }
            if (InGrenadePocket(hand) && (!weapon || !weapon.NearBody(hand, .1f)) && HLVRAmmo.Take(HLVRAmmoKind.Grenade, 1) > 0)
            {
                held = HLVRAmmoItem.CreateGrenade();
                if (!held)
                {
                    HLVRAmmo.Give(HLVRAmmoKind.Grenade, 1);
                    return;
                }
                HoldInHand(held, weapon, true);
                Buzz(true, .2f, .05f);
            }
        }

        private void ReleaseRack()
        {
            var weapon = rackWeapon;
            rackWeapon = null;
            if (weapon) weapon.OnRackLetGo();
        }

        private void ReleaseItem(HLVRWeaponBase weapon)
        {
            var item = held;
            held = null;
            Vector3 at = item.transform.position;
            bool stowed = item.kind == HLVRAmmoKind.Grenade
                ? !item.pinPulled && (InGrenadePocket(at) || InAmmoPocket(at))
                : InAmmoPocket(at);
            if (stowed)
            {
                HLVRAmmo.Give(item.kind, item.rounds);
                Destroy(item.gameObject);
                Buzz(true, .1f, .03f);
                return;
            }
            Vector3 vel = leftVelocity;
            if (GTPlayer.Instance) vel += GTPlayer.Instance.RigidbodyVelocity;
            if (item.kind == HLVRAmmoKind.Grenade) item.ThrowGrenade(vel * 1.5f, leftAngular);
            else item.Drop(vel, leftAngular);
        }

        private void UpdateGrenadePin()
        {
            if (held.pinPulled) return;
            Transform ring = HLVRWeaponBase.FindPart(held.transform, "v_grenade.ring") ?? HLVRWeaponBase.FindPart(held.transform, "pin");
            Vector3 ringPos = ring ? ring.position : held.transform.position;
            var right = RightHand;
            bool rightPressed = RightGrip() && !rightGripWas;
            bool byHand = right && rightPressed && Vector3.Distance(right.position, ringPos) < .09f * Scale;
            var head = Head;
            bool byTeeth = head && Vector3.Distance(head.position - head.up * .08f * Scale + head.forward * .06f * Scale, ringPos) < .07f * Scale;
            if (!byHand && !byTeeth) return;
            held.pinPulled = true;
            held.grenade?.PlayPullPin();
            var clip = GSounds.Get("mine_mode");
            if (clip) AudioSource.PlayClipAtPoint(clip, ringPos, .9f);
            Buzz(true, .35f, .05f);
            if (byHand) Buzz(false, .35f, .05f);
        }
    }
}
