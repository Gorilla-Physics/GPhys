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
    public class SMG : HLVRMagFed
    {
        private static AudioClip[] _ShotClips;
        internal static AudioClip[] ShotClips => _ShotClips ??= new AudioClip[]
        {
            GSounds.Get("smg1_DAv01r02a"), GSounds.Get("smg1_DAv01r02b"), GSounds.Get("smg1_DAv01r02c"), GSounds.Get("smg1_DAv01r02d"),
        };
        internal static AudioClip ShotSound => ShotClips[0];
        internal static AudioClip GrenadeShotSound => GSounds.Get("grenade_launcher1");

        public bool gunShipShoots = false;
        public AudioClip smgShotSound;
        public AudioClip smgGrenadeShotSound;
        private bool triggerWasDown;
        private bool secondaryWasDown;
        private int shotsFired;

        public override HLVRAmmoKind PocketKind => HLVRAmmoKind.SMG1;
        protected override Vector3 GunMove => new Vector3(-3.3f, -6.5f, -1.4f);
        protected override HandRest SupportRest => new HandRest(GripStyle.Vertical, "foregrip", new Vector3(.017f, .005f, -.005f), new FingerCurl(0f, .8f, 1f));
        protected override HandRest RackRest => new HandRest(GripStyle.Vertical, null, new Vector3(-.012f, .006f, -.014f), new FingerCurl(0f, .674f, 0f), new Vector3(0f, -49f, 0f));
        protected override int ClipSize => 45;
        protected override string RackBoneName => "v_smg.charginghandle";
        public override float RackTravel => .05f;

        private void Start()
        {
            CacheParts();
            InitMag();
            HLVRAmmo.Give(HLVRAmmoKind.SMG1Grenade, 1);
            fireCooldown = 0.075f;
            damage = 4f;
            if (smgGrenadeShotSound == null) smgGrenadeShotSound = GrenadeShotSound;
            if (emptyClickSounds == null || emptyClickSounds.Length == 0) emptyClickSounds = new[] { GSounds.Get("pistol_empty") };
            Scope = WeaponScope.OnGlass(this, "vr_smg_reflexsight", 30f);
            PlayState("idle");
        }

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
            if (secondary && !secondaryWasDown) ShootGrenade();
            secondaryWasDown = secondary;

            bool trigger = TriggerHeld(false);
            if (trigger && canShoot && !HLVRHands.HoldingRack)
            {
                if (gunShipShoots || chambered) Shoot(false);
                else if (!triggerWasDown)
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
            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("smg", "recoil");
            canShoot = false;
            lastShotTime = Time.time;
            shotsFired++;
            PlayState(shotsFired % 2 == 0 ? "fire2" : "fire");
            PlayNetworkShotEffects();
            FireScent();
            FireBullet(gunShipShoots ? BulletType.AR2 : BulletType.Pistol, leftHand);
        }

        public void ShootGrenade()
        {
            if (!Plugin.Instance.SMGGrenadePrefab || !grenPoint || !shootPoint) return;
            if (HLVRAmmo.Take(HLVRAmmoKind.SMG1Grenade, 1) <= 0)
            {
                PlayRandomClip(emptyClickSounds);
                return;
            }
            var launch = GPhys.PhysNetwork.PhysNetworking.AnnounceExplosiveLaunch(devHoldable, "shootgrenade",
                grenPoint.position, DesktopMouse.AimFrom(grenPoint.position, shootPoint.forward) * 10f + Vector3.up * 5f);
            LaunchGrenade(launch, null);
        }

        internal void ReplayLaunch(string sender, GPhys.PhysNetwork.PhysNetworking.ExplosiveLaunch launch)
        {
            if (!Plugin.Instance.SMGGrenadePrefab || !grenPoint || !shootPoint) return;
            if (launch.Seed == 0)
                launch = new(grenPoint.position, shootPoint.forward * 10f + Vector3.up * 5f);
            LaunchGrenade(launch, sender);
        }

        private void LaunchGrenade(GPhys.PhysNetwork.PhysNetworking.ExplosiveLaunch launch, string sender)
        {
            PlayClip(smgGrenadeShotSound);
            PlayState("altfire");
            var grenade = Instantiate(Plugin.Instance.SMGGrenadePrefab, launch.Origin, grenPoint.rotation);
            var rb = grenade.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.velocity = launch.Velocity;
            }
            bool local = sender == null;
            bool wait = !local && launch.Seed != 0;
            var boom = grenade.GetComponent<ExplosiveObject>();
            if (!boom) boom = grenade.AddComponent<ExplosiveObject>();
            boom.explosionData = boom.explosionData?.WithDamage(100f);
            if (boom.explosionData != null) boom.explosionData.IsLethal = false;
            boom.Authoritative = local;
            boom.WaitForNetworkDetonation = wait;
            boom.destructOnTouch = true;
            boom.explosionDelay = 12f;
            var grenadeColliders = grenade.GetComponentsInChildren<Collider>();
            if (wait)
            {
                foreach (var col in grenadeColliders) col.enabled = false;
                GPhys.PhysNetwork.PhysNetworking.TrackExplosiveReplica(sender, launch, grenade, boom.DetonateAt);
            }
            else
            {
                foreach (var own in GetComponentsInChildren<Collider>())
                    foreach (var col in grenadeColliders) Physics.IgnoreCollision(col, own);
            }
            if (local)
            {
                boom.PublishDetonation = point => GPhys.PhysNetwork.PhysNetworking.PublishExplosiveEvent(launch, "detonate", point);
                VibrationManager.GunshotVibration(false);
                EZBHaptic.GPhysHaptics.PlayWeaponHaptic("smg", "recoil");
            }
            canShoot = false;
            lastShotTime = Time.time;
        }

        internal override void PlayNetworkShotEffects()
        {
            shootEffect?.Play();
            MuzzleFlash(HL2FXLibrary.PlayerMuzzle.SMG1);
            EjectShell(ShellCasing.Kind.Rifle);
            if (smgShotSound != null) PlayClip(smgShotSound);
            else PlayRandomClip(ShotClips);
        }
    }
}
