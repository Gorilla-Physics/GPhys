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
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Shotgun : HLVRWeaponBase
    {
        private enum Chamber { Empty, Live, Spent }

        private static AudioClip[] _FireClips;
        private static AudioClip[] FireClips => _FireClips ??= new AudioClip[]
        {
            GSounds.Get("shotgun_fire_DAv01a"), GSounds.Get("shotgun_fire_DAv01b"), GSounds.Get("shotgun_fire_DAv01c"), GSounds.Get("shotgun_fire_DAv01d"),
        };

        private int tube;
        private Chamber chamber = Chamber.Live;
        private bool triggerWasDown, secondaryWasDown;

        // how long fire01 and pump take in v_shotgun.mdl. hl2 waits for one, then the other.
        private const float FireTime = 10f / 30f, PumpTime = 16f / 30f;
        private Coroutine pumping;
        private bool NeedPump => pumpNeeded && tube > 0;

        public override HLVRAmmoKind PocketKind => HLVRAmmoKind.Buckshot;
        protected override HandRest SupportRest => new HandRest(GripStyle.Under, "foregrip", new Vector3(.082f, -.02f, .03f), FingerCurl.Handle);
        protected override HandRest InsertRest => new HandRest(GripStyle.Under, SocketName, new Vector3(0f, -.025f, 0f), FingerCurl.Pinch);
        internal override bool SupportOnlyAtRest => true;
        protected override int ClipSize => 6;
        protected override int LoadedRounds => tube + (chamber == Chamber.Live ? 1 : 0);
        protected override int PocketItemRounds => 1;
        protected override int StartingReserve => 12;
        protected override string PocketPartName => "Shell";
        protected override string[] PocketGrabSounds => new[] { "shotgun_reload_AmmoGrab_DAv03a", "shotgun_reload_AmmoGrab_DAv03b" };
        protected override float SocketRadius => .06f;
        protected override string RackBoneName => "v_shotgun.foregrip";
        protected override string RackGrabName => "foregrip";
        public override float RackTravel => .075f;
        protected override bool RackSprings => false;
        internal override bool RackIsForegrip => true;

        public bool pumpNeeded => chamber != Chamber.Live;

        private void Start()
        {
            CacheParts();
            tube = ClipSize - 1;
            chamber = Chamber.Live;
            fireCooldown = 0.3f;
            damage = 8f;
            if (shootSounds == null || shootSounds.Length == 0) shootSounds = FireClips;
            if (emptyClickSounds == null || emptyClickSounds.Length == 0)
                emptyClickSounds = new[] { GSounds.Get("dryfire_shotgun") };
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

            bool trigger = TriggerHeld(false), secondary = SecondaryPressed(false);
            bool both = secondary && !secondaryWasDown;
            secondaryWasDown = secondary;
            if (HEVSuit.IsDesktop)
            {
                // ItemPostFrame: the pump goes first, and holding the button down keeps shooting.
                if (pumping == null && NeedPump && !IsReloading() && Time.time - lastShotTime >= FireTime) pumping = StartCoroutine(Pump());
                if (pumping != null || NeedPump)
                {
                    triggerWasDown = trigger;
                    return;
                }
                if (chamber == Chamber.Live) triggerWasDown = false;
            }
            if ((trigger && !triggerWasDown || both) && canShoot)
            {
                if (chamber == Chamber.Live && RackValue < .1f)
                {
                    if (both && tube > 0) ShootBoth();
                    else Shoot(false);
                }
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
            if (chamber != Chamber.Live || !canShoot) return;
            chamber = Chamber.Spent;
            GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "shoot");
            VibrationManager.GunshotVibration(leftHand);
            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("shotgun", "recoil");
            canShoot = false;
            lastShotTime = Time.time;
            PlayState("fire");
            PlayNetworkShotEffects();
            FireScent();
            FireBullet(BulletType.Shotgun, leftHand);
        }

        // CWeaponShotgun::SecondaryAttack. two shells, twelve pellets.
        private void ShootBoth()
        {
            tube--;
            chamber = Chamber.Spent;
            VibrationManager.GunshotVibration(true);
            VibrationManager.GunshotVibration(false);
            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("shotgun", "recoil");
            canShoot = false;
            lastShotTime = Time.time;
            Step("double");
            FireScent();
            FireBullet(BulletType.ShotgunDouble);
        }

        private IEnumerator Pump()
        {
            float nextAttack = Time.time + PumpTime;
            yield return WorkRack();
            while (Time.time < nextAttack) yield return null;
            pumping = null;
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            if (pumping == null) return;
            // it still needs one, so it starts over next time it's out.
            StopCoroutine(pumping);
            pumping = null;
            OnRackLetGo();
        }

        internal override void PlayNetworkShotEffects()
        {
            shootEffect?.Play();
            MuzzleFlash(HL2FXLibrary.PlayerMuzzle.Shotgun);
            PlayRandomClip(shootSounds);
        }

        protected override void OnRackBack()
        {
            bool shell = chamber != Chamber.Empty;
            chamber = Chamber.Empty;
            Step("pumpback");
            if (shell) Step("shellout");
        }

        protected override void OnRackForward()
        {
            if (tube > 0 && chamber == Chamber.Empty)
            {
                tube--;
                chamber = Chamber.Live;
            }
            Step("pumpfwd");
        }

        protected override bool CanAccept() => tube < ClipSize;

        protected override bool WantsQuickReload => CanAccept() && Reserve > 0 || NeedPump;

        // pump first so there's something to shoot, then a shell at a time. pulling the trigger stops it, like hl2.
        protected override IEnumerator QuickReload()
        {
            while (pumping != null) yield return null;
            if (NeedPump) yield return WorkRack();
            while (CanAccept() && Reserve > 0 && !QuickReloadCut)
            {
                TakeInHand(1);
                yield return new WaitForSeconds(.2f);
                LoadFromHand();
                yield return new WaitForSeconds(.25f);
            }
            if (NeedPump) yield return WorkRack();
        }

        protected override bool Accept(ref int rounds)
        {
            if (rounds <= 0 || tube >= ClipSize) return false;
            rounds--;
            tube++;
            Step("shell");
            return true;
        }

        protected override void ApplyStep(string step)
        {
            switch (step)
            {
                case "pumpback": PlayRandomSound("shotgun_reload_pump-out_DAv03a", "shotgun_reload_pump-out_DAv03b"); break;
                case "shellout": EjectShell(ShellCasing.Kind.Shotgun); break;
                case "pumpfwd": PlayRandomSound("shotgun_reload_pump-in_DAv03a", "shotgun_reload_pump-in_DAv03b"); break;
                case "double":
                    shootEffect?.Play();
                    MuzzleFlash(HL2FXLibrary.PlayerMuzzle.Shotgun);
                    PlaySound("shotgun_alt_fire_DAv01");
                    PlayState("altfire");
                    break;
                case "shell":
                    PlayRandomSound("shotgun_reload_Insert_DAv03a", "shotgun_reload_Insert_DAv03b");
                    PlayState("reload");
                    break;
            }
        }
    }
}
