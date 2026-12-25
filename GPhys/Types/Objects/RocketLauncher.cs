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
using GPhys.Types;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace GPhys.Types.Objects
{
    public enum RocketType
    {
        Normal,
        Mortar
    }

    public class RocketLauncher : HLVRWeaponBase
    {
        public Transform launchPoint;
        public GameObject rocketPrefab;
        public float launchCooldownTime = 2f;
        public AudioSource sfxSource;
        public ParticleSystem launchParticles;
        public AudioClip launchFireClip;
        public AudioClip rocketExplode;
        public RocketType rocketType = RocketType.Normal;

        private bool launchCooldownActive;
        private float launchCooldownTimer;
        private List<GameObject> activeRockets = new List<GameObject>();
        private List<Rocket> activeRocketScripts = new List<Rocket>();
        private bool triggerWasDown;
        private const float searchRadius = 15f, LaserRange = 500f;

        private bool loaded = true;
        public override HLVRAmmoKind PocketKind => HLVRAmmoKind.Rocket;
        protected override HandRest SupportRest => new HandRest(GripStyle.Vertical, "foregrip", new Vector3(.034f, .006f, -.024f), new FingerCurl(.75f, .546f, .48f), new Vector3(-4f, 0f, 0f));
        protected override HandRest InsertRest => new HandRest(GripStyle.Vertical, SocketName, new Vector3(.043f, .031f, -.002f), new FingerCurl(1f, .746f, .734f), new Vector3(90f, 0f, 0f));
        protected override int ClipSize => 1;
        protected override int LoadedRounds => rocketType != RocketType.Normal || loaded ? 1 : 0;
        protected override int StartingReserve => 3;
        protected override string PocketPartName => "Missile";
        protected override string[] PocketGrabSounds => new[] { "RPG_AmmoGrab_DAv01a", "RPG_AmmoGrab_DAv01b" };
        protected override float SocketRadius => .12f;
        protected override bool CanAccept() => rocketType == RocketType.Normal && !loaded;

        protected override bool WantsQuickReload => CanAccept() && Reserve > 0;

        protected override IEnumerator QuickReload()
        {
            TakeInHand(1);
            yield return new WaitForSeconds(.9f);
            LoadFromHand();
            yield return new WaitForSeconds(.2f);
        }

        protected override bool Accept(ref int rounds)
        {
            if (!CanAccept() || rounds <= 0) return false;
            rounds--;
            loaded = true;
            Step("load");
            return true;
        }

        protected override void ApplyStep(string step)
        {
            if (step != "load") return;
            SetPartVisible("Missile", true);
            PlayState("idle");
            PlayRandomSound("RPG_AmmoInsert_DAv01a", "RPG_AmmoInsert_DAv01b");
        }

        internal RpgLaser laser;

        private void Start()
        {
            CacheParts();
            if (launchPoint == null || (shootPoint != null && launchPoint == shootPoint.parent)) launchPoint = shootPoint;
            if (sfxSource == null) sfxSource = audioSource;
            fireCooldown = 0.5f;
            damage = 100f;
            laser = RpgLaser.Create(FindDeep(transform, "laser") ?? FindDeep(transform, "muzzle") ?? transform);
            PlayState("idle");
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            UpdateLaser();
        }

        // hl2 traces it from your eyes, so the dot is where the crosshair is. in vr it goes where the launcher points.
        private void UpdateLaser()
        {
            if (!laser) return;
            var holdable = GetComponent<GPhysHoldable>();
            if (rocketType != RocketType.Normal || !holdable || !holdable.isHeld)
            {
                laser.Hide();
                return;
            }
            RaycastHit hit;
            Vector3 from = laser.Start, direction = AimForward;
            bool found;
            if (holdable.isMine && HEVSuit.IsDesktop && Camera.main)
            {
                var view = Camera.main.transform;
                (from, direction) = (view.position, view.forward);
                found = DesktopMouse.UnderCrosshair(view, LaserRange, out hit);
            }
            else found = Physics.Raycast(from, direction, out hit, LaserRange, LayerMask.GetMask("Gorilla Object", "Default", "NoMirror"), QueryTriggerInteraction.Ignore);
            laser.Aim(found ? hit.point : from + direction * LaserRange, found ? hit.normal : Vector3.zero);
        }

        public void Update()
        {
            if (launchCooldownActive)
            {
                launchCooldownTimer -= Time.deltaTime;
                if (launchCooldownTimer <= 0f) launchCooldownActive = false;
            }

            if (!HeldByMe())
            {
                triggerWasDown = false;
                return;
            }
            if (!canShoot && Time.time - lastShotTime >= fireCooldown) canShoot = true;

            bool trigger = TriggerHeld(false);
            if (rocketType == RocketType.Normal) HandleReloadInput();
            if (trigger && !triggerWasDown)
            {
                if (rocketType != RocketType.Normal)
                {
                    if (canShoot && !launchCooldownActive) LaunchRocket();
                }
                else if (loaded && canShoot) LaunchRocket();
                else PlayRandomClip(emptyClickSounds);
            }
            triggerWasDown = trigger;

            if (laser && laser.Lit)
            {
                for (int i = activeRocketScripts.Count - 1; i >= 0; i--)
                {
                    var rocketScript = activeRocketScripts[i];
                    if (rocketScript == null)
                    {
                        activeRocketScripts.RemoveAt(i);
                        activeRockets.RemoveAt(i);
                        continue;
                    }
                    rocketScript.SetTarget(laser.Point);
                }
            }
        }

        public void LaunchRocket()
        {
            if (rocketType == RocketType.Normal && (!loaded || !canShoot)) return;
            if (!rocketPrefab || !launchPoint) return;
            var weapon = GetComponent<GPhysHoldable>();
            var launch = GPhys.PhysNetwork.PhysNetworking.AnnounceExplosiveLaunch(weapon, "launchrocket",
                launchPoint.position, LaunchVelocity);
            Launch(launch, null);
            if (rocketType == RocketType.Normal)
            {
                loaded = false;
                canShoot = false;
                lastShotTime = Time.time;
                PlayState("fire");
                SetPartVisible("Missile", false);
                PlayNetworkSound();
            }
        }

        private void PlayNetworkSound()
        {
            if (sfxSource != null && launchFireClip != null) sfxSource.PlayOneShot(launchFireClip);
            else if (audioSource != null && launchFireClip != null) audioSource.PlayOneShot(launchFireClip);
        }

        private Vector3 LaunchVelocity => rocketType == RocketType.Mortar ? launchPoint.up * 20f :
            (XRSettings.isDeviceActive || !Camera.main ? launchPoint.forward : Camera.main.transform.forward) * 13f;

        internal void ReplayLaunch(string sender, GPhys.PhysNetwork.PhysNetworking.ExplosiveLaunch launch)
        {
            if (!rocketPrefab || !launchPoint) return;
            if (launch.Seed == 0)
                launch = new(launchPoint.position, rocketType == RocketType.Mortar ? launchPoint.up * 20f : launchPoint.forward * 13f);
            Launch(launch, sender);
        }

        private void Launch(GPhys.PhysNetwork.PhysNetworking.ExplosiveLaunch launch, string sender)
        {
            bool local = sender == null;
            bool wait = !local && launch.Seed != 0;
            if (rocketType == RocketType.Mortar)
            {
                SpawnMortar(launch.Origin, launchPoint.rotation, launch.Velocity, launch, sender);
            }
            else
            {
                var rocket = Instantiate(rocketPrefab, launch.Origin, Quaternion.LookRotation(launch.Velocity));
                var flight = rocket.AddComponent<Rocket>();
                flight.Initialize(launch.Velocity, local, wait);
                var explosive = rocket.AddComponent<ExplosiveObject>();
                explosive.explosionData = explosive.explosionData?.WithDamage(damage);
                if (explosive.explosionData != null) explosive.explosionData.IsLethal = false;
                explosive.Authoritative = local;
                explosive.WaitForNetworkDetonation = wait;
                explosive.destructOnTouch = true;
                explosive.effect = rocket.transform.GetChild(0).GetComponent<ParticleSystem>();
                explosive.source = rocket.GetComponent<AudioSource>();
                explosive.explosionDelay = 12f;
                explosive.frameBeforeDestroy = () =>
                {
                    var trail = rocket.transform.Find("Missile Rocket/Fire Small");
                    if (trail) trail.SetParent(null);
                };
                if (local)
                {
                    explosive.PublishDetonation = point => GPhys.PhysNetwork.PhysNetworking.PublishExplosiveEvent(launch, "detonate", point);
                    flight.PublishAim = point => GPhys.PhysNetwork.PhysNetworking.PublishExplosiveEvent(launch, "rocketaim", point, snapshot: true);
                    activeRockets.Add(rocket);
                    activeRocketScripts.Add(flight);
                }
                else if (wait)
                {
                    foreach (var col in rocket.GetComponentsInChildren<Collider>()) col.enabled = false;
                    GPhys.PhysNetwork.PhysNetworking.TrackExplosiveReplica(sender, launch, rocket, explosive.DetonateAt, flight.SetTarget);
                }
            }

            if (!local)
            {
                if (rocketType == RocketType.Normal) SetPartVisible("Missile", false);
                launchParticles?.Play();
                if (sfxSource)
                {
                    if (launchFireClip) sfxSource.clip = launchFireClip;
                    sfxSource.Play();
                }
                return;
            }
            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("rocket", "recoil");
            VibrationManager.RocketLaunchVibration(true);
            VibrationManager.RocketLaunchVibration(false);
            launchParticles?.Play();
            PlayNetworkSound();
            launchCooldownActive = true;
            launchCooldownTimer = launchCooldownTime * (rocketType == RocketType.Mortar ? .5f : 1f);
        }

        public void SpawnMortar(Vector3 spawn, Quaternion rotation, Vector3 velocity) =>
            SpawnMortar(spawn, rotation, velocity, default, null);

        private void SpawnMortar(Vector3 spawn, Quaternion rotation, Vector3 velocity,
            GPhys.PhysNetwork.PhysNetworking.ExplosiveLaunch launch, string sender)
        {
            if (Plugin.Instance.mortarPrefab != null && launchPoint != null)
            {
                GameObject mortarObj = Instantiate(
                    Plugin.Instance.mortarPrefab,
                    spawn,
                    rotation
                );
                Rigidbody mortarRb = mortarObj.GetComponent<Rigidbody>();
                GonarchMortar mortarScript = mortarObj.AddComponent<GonarchMortar>();
                if (mortarRb != null)
                {
                    mortarRb.AddForce(velocity, ForceMode.VelocityChange);
                }
                mortarScript.damage = 250;
                mortarScript.baseGon = null;
                mortarScript.Authoritative = sender == null;
                mortarScript.WaitForNetworkDetonation = sender != null && launch.Seed != 0;
                if (mortarScript.Authoritative)
                    mortarScript.PublishDetonation = point => GPhys.PhysNetwork.PhysNetworking.PublishExplosiveEvent(launch, "detonate", point);
                else if (mortarScript.WaitForNetworkDetonation)
                {
                    foreach (var col in mortarObj.GetComponentsInChildren<Collider>()) col.enabled = false;
                    GPhys.PhysNetwork.PhysNetworking.TrackExplosiveReplica(sender, launch, mortarObj, mortarScript.DetonateAt);
                }
                mortarScript.Init();
            }
        }

        public override void Shoot(bool leftHand) => LaunchRocket();
    }

    public class GonarchMortar : MonoBehaviour
    {
        private AudioSource audioSource;
        public GameObject explosionEffectPrefab;
        public float explosionRadius = 4f;
        public float explosionForce = 700f;
        public float damage = 75f;
        public bool hasExploded = false;
        public Gonarch baseGon;
        internal bool Authoritative { get; set; } = true;
        internal bool WaitForNetworkDetonation { get; set; }
        internal System.Action<Vector3> PublishDetonation { get; set; }

        public void Init()
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
            Destroy(gameObject, WaitForNetworkDetonation ? 35f : 10f);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (hasExploded || WaitForNetworkDetonation)
                return;
            if (baseGon != null && collision.gameObject.GetComponent<Gonarch>() != null)
                return;
            if (collision.gameObject.GetComponent<GonarchMortar>() != null)
                return;
            if (collision.gameObject.GetComponent<RocketLauncher>() != null)
                return;

            DetonateAt(transform.position);
        }

        internal void DetonateAt(Vector3 position)
        {
            if (hasExploded)
                return;
            hasExploded = true;
            transform.position = position;
            if (Authoritative)
                PublishDetonation?.Invoke(position);

            if (audioSource != null)
                audioSource.Play();

            GameObject boom = Instantiate(
                Plugin.Instance.mortarBoomPrefab,
                transform.position,
                Quaternion.identity
            );
            var ps = boom.GetComponentInChildren<ParticleSystem>();
            if (ps != null)
                ps.Play();

            Collider[] colliders = Physics.OverlapSphere(transform.position, explosionRadius);

            Transform playerRoot = GorillaTagger.Instance?.transform.root;
            Vector3 selfPos = transform.position;
            float minDist = 0.01f;
            bool playerDamaged = false;
            var affectedNpcs = new HashSet<GNPC>();

            for (int i = 0; i < colliders.Length; i++)
            {
                var hit = colliders[i];
                Transform root = hit.transform.root;

                // the player only gets hurt once
                if (!playerDamaged && playerRoot != null && root == playerRoot)
                {
                    GTHealth.Instance?.Damage(damage, GTHealth.DamageType.Acid, "Gonarch");
                    playerDamaged = true;
                    continue;
                }

                GNPC gnpc = Authoritative ? hit.GetComponentInParent<GNPC>() : null;
                if (gnpc != null && !gnpc.IsDead && affectedNpcs.Add(gnpc))
                {
                    Gonarch gonarch = gnpc as Gonarch;
                    if (gonarch != null && gonarch == baseGon)
                        continue;

                    float dist = Vector3.Distance(gnpc.transform.position, selfPos);
                    if (dist < explosionRadius)
                    {
                        float scaledDamage = damage / Mathf.Max(dist, minDist);
                        gnpc.TakeDamage(scaledDamage, "Gonarch");
                    }
                }
            }

            if (!playerDamaged && GNPC.GlobalGorillaTransform != null)
            {
                float playerDist = Vector3.Distance(GNPC.GlobalGorillaTransform.position, selfPos);
                if (playerDist < explosionRadius)
                    GTHealth.Instance?.Damage(damage / Mathf.Max(playerDist, minDist), GTHealth.DamageType.Acid, "Gonarch");
            }

            // hide it
            Transform t = this.gameObject.transform;
            if (t.childCount > 0)
            {
                var child = t.GetChild(0);
                if (child != null)
                    child.gameObject.SetActive(false);
            }
            Destroy(gameObject, 5f);
        }
    }
}
