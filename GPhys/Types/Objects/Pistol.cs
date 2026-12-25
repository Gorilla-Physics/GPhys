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

namespace GPhys.Types.Objects
{
    public class Pistol : HLVRMagFed
    {
        private static AudioClip[] _ShotClips;
        private static AudioClip[] ShotClips => _ShotClips ??= new AudioClip[]
        {
            GSounds.Get("Pistol_DAv01a"), GSounds.Get("Pistol_DAv01b"), GSounds.Get("Pistol_DAv01c"), GSounds.Get("Pistol_DAv01d"),
        };

        private static AudioClip[] _EmptyClickSoundsClips;
        internal static AudioClip[] EmptyClickSounds => _EmptyClickSoundsClips ??= new AudioClip[] { GSounds.Get("pistol_empty") };

        public bool gunShipShoots = false;
        private bool triggerWasDown;
        private bool slideLocked;

        public override HLVRAmmoKind PocketKind => HLVRAmmoKind.Pistol;
        protected override HandRest SupportRest => new HandRest(GripStyle.Cup, null, new Vector3(.019f, -.024f, 0f), FingerCurl.CupHand);
        protected override HandRest RackRest => new HandRest(GripStyle.Over, null, new Vector3(.012f, .012f, .009f), FingerCurl.Slide);
        protected override int ClipSize => 18;
        protected override string RackBoneName => "v_pistol.slide";
        protected override string RackGrabName => "slide";
        public override float RackTravel => .032f;
        protected override float RackRestValue => slideLocked ? 1f : 0f;

        private void Start()
        {
            CacheParts();
            InitMag();
            fireCooldown = 0.15f;
            damage = 5f;
            if (shootSounds == null || shootSounds.Length == 0) shootSounds = ShotClips;
            if (emptyClickSounds == null || emptyClickSounds.Length == 0) emptyClickSounds = new[] { GSounds.Get("pistol_empty") };
            PlayState("idle");
        }

        private void Update()
        {
            if (!HeldByMe())
            {
                triggerWasDown = false;
                return;
            }
            if (!canShoot && Time.time - lastShotTime >= fireCooldown) canShoot = true;
            HandleReloadInput();

            bool trigger = TriggerHeld(false);
            if (trigger && !triggerWasDown && canShoot)
            {
                if (gunShipShoots || (chambered && !slideLocked && !HLVRHands.HoldingRack)) Shoot(false);
                else
                {
                    PlayRandomClip(emptyClickSounds);
                    PlayState("dryfire");
                }
            }
            triggerWasDown = trigger;
        }

        public override void Shoot(bool leftHand)
        {
            if (!canShoot) return;
            if (!gunShipShoots && !ConsumeChamber()) return;
            GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "shoot");
            VibrationManager.GunshotVibration(leftHand);
            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("pistol", "recoil");
            canShoot = false;
            lastShotTime = Time.time;
            PlayState(slideLocked ? "firelast" : "fire");
            PlayNetworkShotEffects();
            FireScent();
            FireBullet(gunShipShoots ? BulletType.HunterChopper : BulletType.Pistol, leftHand);
        }

        protected override void OnRanDry()
        {
            if (hasMag) slideLocked = true;
        }

        protected override void OnRackForward()
        {
            slideLocked = false;
            base.OnRackForward();
        }

        internal override void PlayNetworkShotEffects()
        {
            shootEffect?.Play();
            MuzzleFlash(HL2FXLibrary.PlayerMuzzle.Pistol);
            EjectShell(ShellCasing.Kind.Pistol);
            PlayRandomClip(shootSounds);
        }
    }
}
