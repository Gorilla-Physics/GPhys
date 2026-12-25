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
using GPhys.PhysNetwork;
using UnityEngine;

namespace GPhys.Types.Objects
{
    // the combine sniper's rifle, for us. one shot, pump, and a magazine that goes in the left side.
    public sealed class SniperRifle : HLVRMagFed
    {
        internal static readonly GConsole.ConVar sk_plr_dmg_sniper_rifle = new("sk_plr_dmg_sniper_rifle", "120", "what your sniper rifle does to npcs");
        internal static readonly GConsole.ConVar sk_plr_dmg_sniper_rifle_player = new("sk_plr_dmg_sniper_rifle_player", "60", "what a sniper rifle does to other players");

        private const float BoltTravel = 1.9f / 3f, FireTime = .45f, PumpTime = .7f, Range = 150f;

        private bool spent, triggerWasDown, secondaryWasDown, laserOn = true;
        private Coroutine pumping;
        private Transform bolt, breech, eject, laserPoint;
        private Vector3 boltRest;
        private Renderer round;
        private readonly SniperLaser laser = new();

        public override HLVRAmmoKind PocketKind => HLVRAmmoKind.Sniper;
        protected override int ClipSize => 5;
        protected override int StartingReserve => 15;
        protected override float SocketRadius => .08f;
        protected override HandRest SupportRest => new(GripStyle.Under, "foregrip", new Vector3(0f, -.02f, 0f), FingerCurl.Handle);
        protected override HandRest InsertRest => new(GripStyle.Under, SocketName, new Vector3(0f, -.02f, -.03f), FingerCurl.Magazine);
        internal override bool SupportOnlyAtRest => true;
        protected override string RackBoneName => "pump";
        // full size it's about as long as you are.
        protected override float HandScale => HEVSuit.IsDesktop ? 1f : .8f;
        protected override Vector3 GunMove => new(-2f, -1.5f, 0f);
        protected override string RackGrabName => "foregrip";
        public override float RackTravel => .057f;
        protected override bool RackSprings => false;
        internal override bool RackIsForegrip => true;

        private bool NeedPump => !chambered && (spent || hasMag && magRounds > 0);

        private void Start()
        {
            CacheParts();
            InitMag();
            fireCooldown = FireTime;
            damage = 120f;
            if (shootSounds == null || shootSounds.Length == 0) shootSounds = new[] { GSounds.Get("npc_sniper_fire") };
            if (emptyClickSounds == null || emptyClickSounds.Length == 0) emptyClickSounds = new[] { GSounds.Get("dryfire_shotgun") };
            bolt = FindDeep(transform, "bolt");
            if (bolt) boltRest = bolt.localPosition;
            breech = FindDeep(transform, "breech");
            eject = FindDeep(transform, "eject");
            laserPoint = FindDeep(transform, "laser");
            round = View("Round");
            Scope = new WeaponScope(this, 9f, FindDeep(transform, "eye"), View("Lens"), View("Reticle"));
            var spare = View("Case");
            if (spare) spare.enabled = false;
            if (round) round.enabled = false;
        }

        private Renderer View(string part)
        {
            var found = FindDeep(transform, part);
            return found ? found.GetComponent<Renderer>() : null;
        }

        private void Update()
        {
            if (!HeldByMe())
            {
                triggerWasDown = secondaryWasDown = false;
                return;
            }
            if (!canShoot && Time.time - lastShotTime >= fireCooldown) canShoot = true;
            HandleReloadInput();

            bool secondary = SecondaryPressed(false);
            if (secondary && !secondaryWasDown) Step(laserOn ? "laseroff" : "laseron");
            secondaryWasDown = secondary;

            bool trigger = TriggerHeld(false);
            if (HEVSuit.IsDesktop)
            {
                if (pumping == null && NeedPump && !IsReloading() && Time.time - lastShotTime >= FireTime) pumping = StartCoroutine(Pump());
                if (pumping != null || NeedPump)
                {
                    triggerWasDown = trigger;
                    return;
                }
            }
            if (trigger && !triggerWasDown && canShoot)
            {
                if (chambered && RackValue < .1f) Shoot(false);
                else PlayRandomClip(emptyClickSounds);
            }
            triggerWasDown = trigger;
        }

        public override void Shoot(bool leftHand)
        {
            if (!chambered || !canShoot || !shootPoint) return;
            chambered = false;
            spent = true;
            canShoot = false;
            lastShotTime = Time.time;
            PhysNetworking.SendWeaponAction(devHoldable, "shoot");
            VibrationManager.GunshotVibration(leftHand);
            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("shotgun", "recoil");
            Bang();
            FireScent();

            Transform me = GorillaTagger.Instance ? GorillaTagger.Instance.transform : transform;
            var ignored = new List<Transform> { transform };
            if (GorillaTagger.Instance && GorillaTagger.Instance.offlineVRRig) ignored.Add(GorillaTagger.Instance.offlineVRRig.transform);
            SniperRound.Fire(shootPoint.position, DesktopMouse.AimFrom(shootPoint.position, shootPoint.forward, Range), me, "Sniper Rifle",
                sk_plr_dmg_sniper_rifle.GetFloat(), sk_plr_dmg_sniper_rifle_player.GetFloat(), ignored,
                networked: devHoldable == null || devHoldable.isMine);
        }

        private void Bang()
        {
            shootEffect?.Play();
            MuzzleFlash(HL2FXLibrary.PlayerMuzzle.Magnum357);
            PlayRandomClip(shootSounds);
        }

        // the holes come with the shot itself, this is just the noise and the streak.
        internal override void PlayNetworkShotEffects()
        {
            CacheParts();
            Bang();
            if (shootPoint) SniperRound.Fire(shootPoint.position, shootPoint.forward, transform, "", 0f, 0f, cosmetic: true, silentImpact: true);
        }

        private IEnumerator Pump()
        {
            float nextAttack = Time.time + PumpTime;
            yield return WorkRack();
            while (Time.time < nextAttack) yield return null;
            pumping = null;
        }

        protected override IEnumerator QuickReload()
        {
            while (pumping != null) yield return null;
            yield return base.QuickReload();
        }

        protected override void OnRackBack()
        {
            if (spent) Step("ejectcase");
            else if (chambered)
            {
                // it was still good. you'd pick it up, so it's back in your pocket.
                HLVRAmmo.Give(PocketKind, 1);
                Step("ejectround");
            }
            spent = chambered = false;
            Step("rackback");
        }

        protected override void ApplyStep(string step)
        {
            switch (step)
            {
                case "ejectcase": Eject("Case"); break;
                case "ejectround": Eject("Round"); break;
                case "laseron": laserOn = true; break;
                case "laseroff": laserOn = false; break;
                case "rackback": PlayClip(GSounds.Get("shotgun_reload_pump-out_DAv03a"), 1f, .82f); break;
                case "rackfwd": PlayClip(GSounds.Get("shotgun_reload_pump-in_DAv03a"), 1f, .82f); break;
                default: base.ApplyStep(step); break;
            }
        }

        private void Eject(string part)
        {
            var from = FindDeep(transform, part);
            if (!eject || !from || !from.TryGetComponent<MeshFilter>(out var mesh)) return;
            var brass = new GameObject("Sniper" + part);
            brass.transform.SetPositionAndRotation(eject.position, from.rotation);
            brass.transform.localScale = from.lossyScale;
            brass.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
            brass.AddComponent<MeshRenderer>().sharedMaterials = from.GetComponent<Renderer>().sharedMaterials;
            var box = brass.AddComponent<BoxCollider>();
            box.center = mesh.sharedMesh.bounds.center;
            box.size = mesh.sharedMesh.bounds.size;
            foreach (var mine in GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(box, mine);
            var body = brass.AddComponent<Rigidbody>();
            body.mass = .05f;
            Vector3 right = Vector3.Cross(AimUp, AimForward);
            Vector3 carried = HeldByMe() && GorillaLocomotion.GTPlayer.Instance ? GorillaLocomotion.GTPlayer.Instance.RigidbodyVelocity : Vector3.zero;
            body.linearVelocity = carried + right * Random.Range(1.3f, 1.9f) + AimUp * Random.Range(.7f, 1.2f) - AimForward * .3f;
            body.angularVelocity = Random.onUnitSphere * 14f;
            Destroy(brass, 8f);
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (!initialised || !bolt) return;
            Vector3 back = RackPullDirection * (RackValue * RackTravelWorld * BoltTravel);
            bolt.localPosition = boltRest + bolt.parent.InverseTransformVector(back);
            if (round)
            {
                bool shows = RackValue > .45f && hasMag && magRounds > 0;
                if (shows && breech) round.transform.position = breech.position;
                round.enabled = shows;
            }
            Laser(devHoldable != null && devHoldable.isHeld);
        }

        private void Laser(bool held)
        {
            // through the scope you'd be looking down the beam.
            if (!held || !laserOn || !laserPoint || !shootPoint || Scope is { Showing: true })
            {
                laser.Hide();
                return;
            }
            Vector3 from = shootPoint.position, aim = devHoldable.isMine ? DesktopMouse.AimFrom(from, shootPoint.forward, Range) : shootPoint.forward;
            Vector3 to = from + aim * Range;
            float nearest = Range;
            int count = Physics.RaycastNonAlloc(from, aim, hits, Range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (hits[i].distance >= nearest || hits[i].transform.IsChildOf(transform)) continue;
                nearest = hits[i].distance;
                to = hits[i].point;
            }
            laser.Points(laserPoint.position, to);
        }

        private static readonly RaycastHit[] hits = new RaycastHit[32];

        protected override void OnDisable()
        {
            base.OnDisable();
            laser.Hide();
            if (pumping == null) return;
            StopCoroutine(pumping);
            pumping = null;
            OnRackLetGo();
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            laser.Remove();
        }
    }
}
