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
    public class AR2 : HLVRMagFed
    {
        private static AudioClip[] _ShotClips;
        internal static AudioClip[] ShotClips => _ShotClips ??= new AudioClip[]
        {
            GSounds.Get("AR2_fire1_DAv01a"), GSounds.Get("AR2_fire1_DAv01b"), GSounds.Get("AR2_fire1_DAv01c"), GSounds.Get("AR2_fire1_DAv01d"),
        };
        internal static AudioClip ShotSound => GSounds.Get("ar_2fire1");
        internal static AudioClip ReloadFirst => GSounds.Get("ar2_reload");
        internal static AudioClip ReloadLast => GSounds.Get("ar2_reload_push");
        internal static AudioClip AltFireSound => GSounds.Get("ar2secondar");
        internal static AudioClip Charge => GSounds.Get("ar2_charging");

        public bool gunShipShoots = false;
        public ParticleSystem bellyParticle;
        public AudioClip ar2ShotSound;
        public AudioClip ar2AltFireSound;
        public AudioClip ar2Charge;

        private bool triggerWasDown;
        private bool secondaryWasDown;
        private bool shotDelayed;
        private float delayedFireTime;
        private int shotsFired;

        public override HLVRAmmoKind PocketKind => HLVRAmmoKind.AR2;
        protected override Vector3 GunMove => new Vector3(-3.6f, -6.6f, -1.1f);
        protected override HandRest SupportRest => new HandRest(GripStyle.Under, "foregrip", new Vector3(-.022f, -.002f, .017f), new FingerCurl(.55f, .651f, .508f), new Vector3(0f, 0f, -13f));
        protected override HandRest RackRest => new HandRest(GripStyle.Over, null, new Vector3(-.072f, .048f, 0f), FingerCurl.Pinch);
        protected override int ClipSize => 30;
        protected override string RackBoneName => "v_irifle.bolt";
        public override float RackTravel => .05f;
        protected override string MagInSound => "ar2_reload";
        protected override string RackBackSound => "ar2_reload_rotate";
        protected override string RackForwardSound => "ar2_reload_push";

        private void Start()
        {
            CacheParts();
            InitMag();
            HLVRAmmo.Give(HLVRAmmoKind.AR2AltFire, 1);
            fireCooldown = 0.1f;
            damage = 8f;
            if (ar2AltFireSound == null) ar2AltFireSound = AltFireSound;
            if (ar2Charge == null) ar2Charge = Charge;
            PlayState("idle");
        }

        private void Update()
        {
            if (shotDelayed && Time.time > delayedFireTime) DelayedAttack();
            if (!HeldByMe())
            {
                triggerWasDown = false;
                secondaryWasDown = false;
                return;
            }
            if (!canShoot && Time.time - lastShotTime >= fireCooldown && !shotDelayed) canShoot = true;
            HandleReloadInput();

            bool secondary = SecondaryPressed(false);
            if (secondary && !secondaryWasDown && !shotDelayed) SecondaryAttack();
            secondaryWasDown = secondary;

            bool trigger = TriggerHeld(false);
            if (trigger && canShoot && !shotDelayed && !HLVRHands.HoldingRack)
            {
                if (gunShipShoots || chambered) Shoot(false);
                else if (!triggerWasDown)
                {
                    PlaySound("ar2_empty");
                    PlayState("dryfire");
                }
            }
            triggerWasDown = trigger;
        }

        protected override void OnRanDry() => PlayState("idle_empty");

        protected override void OnRackForward()
        {
            base.OnRackForward();
            if (chambered) PlayState("idle");
        }

        private void SecondaryAttack()
        {
            if (shotDelayed) return;
            if (HLVRAmmo.Take(HLVRAmmoKind.AR2AltFire, 1) <= 0)
            {
                PlaySound("ar2_empty");
                return;
            }
            shotDelayed = true;
            float delay = ar2AltFireSound != null ? Mathf.Min(0.5f, ar2AltFireSound.length * 0.5f) : 0.5f;
            delayedFireTime = Time.time + delay;
            canShoot = false;
            lastShotTime = Time.time;
            GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "ar2charge");
            PlayAltChargeEffects();
            VibrationManager.GunshotVibration(false);
            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("ar2", "altfire");
        }

        internal void PlayAltChargeEffects()
        {
            PlayClip(ar2Charge);
            bellyParticle?.Play();
        }

        internal void PlayAltFireSound() => PlayClip(ar2AltFireSound);

        internal void ReplayAltFire(string payload)
        {
            PlayAltFireSound();
            if (string.IsNullOrEmpty(payload) || !shootPoint) return;
            var fields = payload.Split(';');
            if (fields.Length != 6 ||
                !GPhys.Types.Networking.WeaponNetworkMessage.TryReadVector(string.Join(";", fields, 0, 3), out var position) ||
                !GPhys.Types.Networking.WeaponNetworkMessage.TryReadVector(string.Join(";", fields, 3, 3), out var direction) ||
                direction.sqrMagnitude is < .98f or > 1.02f || (position - shootPoint.position).sqrMagnitude > 64f) return;
            Plugin.Instance.SpawnCombineBall(position, Quaternion.LookRotation(direction), direction * CombineBall.LaunchSpeed,
                tracked: false, cosmetic: true);
        }

        private void DelayedAttack()
        {
            shotDelayed = false;
            Vector3 aim = DesktopMouse.AimFrom(shootPoint.position, shootPoint.forward);
            GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "ar2fire",
                GPhys.Types.Networking.WeaponNetworkMessage.FormatVector(shootPoint.position) + ";" +
                GPhys.Types.Networking.WeaponNetworkMessage.FormatVector(aim));
            PlayAltFireSound();
            VibrationManager.GunshotVibration(false);
            Vector3 velocity = aim * CombineBall.LaunchSpeed;
            Plugin.Instance.SpawnCombineBall(shootPoint.position, Quaternion.LookRotation(aim, shootPoint.up), velocity, tracked: false);
            PlayState("altfire");
            canShoot = true;
            triggerWasDown = true;
        }

        public override void Shoot(bool leftHand)
        {
            if (shotDelayed || !canShoot) return;
            if (!gunShipShoots && !ConsumeChamber()) return;
            GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "shoot");
            VibrationManager.GunshotVibration(leftHand);
            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("ar2", "recoil");
            canShoot = false;
            lastShotTime = Time.time;
            shotsFired++;
            if (chambered || gunShipShoots) PlayState(shotsFired % 3 == 0 ? "fire3" : shotsFired % 2 == 0 ? "fire2" : "fire");
            PlayNetworkShotEffects();
            FireScent();
            FireBullet(BulletType.AR2, leftHand);
        }

        internal override void PlayNetworkShotEffects()
        {
            shootEffect?.Play();
            MuzzleFlash(HL2FXLibrary.PlayerMuzzle.Combine);
            if (ar2ShotSound != null) PlayClip(ar2ShotSound);
            else PlayRandomClip(ShotClips);
        }

        public bool CanHolster() => !shotDelayed;
    }
}
