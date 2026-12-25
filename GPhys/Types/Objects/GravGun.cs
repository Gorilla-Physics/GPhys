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
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using UnityEngine.XR;
using UnityEngine.InputSystem;
using GPhys.Types.Objects.FlyingNPCs;

namespace GPhys.Types.Objects
{
    public class GravGun : GWeapon
    {
        public Transform grabPoint;
        public float grabLimit = 12f;
        public float moveSpeed = 45f;

        public AudioSource sfxSource;
        public AudioSource loopsfxSource;
        public ParticleSystem launchParticles;

        private Rigidbody grabbedRigidbody;
        private bool isGrabbing = false;

        public void ForceRelease()
        {
            if (isGrabbing) Release();
        }

        private bool launchCooldownActive = false;
        private float launchCooldownTime = 0.7f;
        private float launchCooldownTimer = 0f;

        private bool wasPrimaryDown = false;

        public ParticleSystem[] AllOrbs;
        public ParticleSystem orbCharge;
        public ParticleSystem orbLaunch;
        public Animator gravAnimator;

        private float armTarget = 0f;
        private float armSpeed = 0f;
        private bool armMoving = false;

        private bool clawsOpen = false;

        private float dryfireCooldown = 0.2f;
        private float dryfireTimer = 0f;

        private float clawsSoundDebounce = 0.2f;
        private float clawsSoundTimer = 0f;
        private float dryfireSoundDebounce = 0.2f;
        private float dryfireSoundTimer = 0f;
        private bool lastClawsOpenState = false;

        private float holdDistance = 0.6f; 
        private float holdLerpSpeed = 15f; 
        private float maxGrabMass = 250f; 

        public void Start()
        {
            ParticleSystem[] particleSystems = GetComponentsInChildren<ParticleSystem>(true);
            AllOrbs = System.Array.FindAll(particleSystems, ps => ps.gameObject.name == "Orb");
            orbCharge = System.Array.Find(particleSystems, ps => ps.gameObject.name == "OrbCharge");
            orbLaunch = System.Array.Find(particleSystems, ps => ps.gameObject.name == "OrbLaunch");

            gravAnimator = GetComponentInChildren<Animator>();

            loopsfxSource = gameObject.AddEmitter();
            loopsfxSource.loop = true;
            loopsfxSource.clip = PrecacheAsset<AudioClip>("superphys_hold_loop");
            loopsfxSource.playOnAwake = false;

            grabPoint = this.FindBone("HoldPoint");
            muzzle = this.FindBone("v_physcannon.muzzle");
            prongs = new[] { this.FindBone("v_physcannon.tip_a"), this.FindBone("v_physcannon.tip_b"), this.FindBone("v_physcannon.tip_c") };
        }

        private Transform muzzle;
        private Transform[] prongs;
        private float nextArc, nextHoldUpdate, remoteHoldExpires;

        // DoEffectHolding. the glows on the prongs are already in the prefab.
        private void HoldEffect()
        {
            if (!HL2FXLibrary.Ready || prongs == null || Time.time < nextArc) return;
            nextArc = Time.time + .05f;
            foreach (var prong in prongs) HL2FXLibrary.Instance.GravGunHold(prong, muzzle);
        }

        // said again every second, so somebody who walks in late still sees it and a lost "0" can't leave it on.
        private void SendHold(bool holding)
        {
            if (holding && Time.unscaledTime < nextHoldUpdate) return;
            nextHoldUpdate = holding ? Time.unscaledTime + 1f : 0f;
            PhysNetworking.SendWeaponAction(devHoldable, "gravhold", holding ? "1" : "0");
        }

        internal void ReplayHold(bool holding) => remoteHoldExpires = holding ? Time.unscaledTime + 2.5f : 0f;

        public void SetArmTarget(float target, float speed)
        {
            armTarget = target;
            armSpeed = speed;
            armMoving = true;
        }

        public void OpenClaws()
        {
            PhysNetworking.SendWeaponAction(devHoldable, "gravclaws", "1");
            SetArmTarget(1f, 4f);
            for (int i = 0; i < AllOrbs.Length; i++)
            {
                if (AllOrbs[i] != null)
                    AllOrbs[i].Play();
            }
            this.EmitSound("physcannon_claws_open");
        }

        public void CloseClaws()
        {
            PhysNetworking.SendWeaponAction(devHoldable, "gravclaws", "0");
            SetArmTarget(0f, 8f);
            for (int i = 0; i < AllOrbs.Length; i++)
            {
                if (AllOrbs[i] != null)
                    AllOrbs[i].Stop();
            }
            this.EmitSound("physcannon_claws_close");
        }

        // no point means it was a player, and those only get the sound.
        internal void ReplayLaunch(string payload)
        {
            remoteHoldExpires = 0f;
            if (orbLaunch != null)
                orbLaunch.Play();
            this.EmitSounds(new[] { "superphys_launch1", "superphys_launch2", "superphys_launch3", "superphys_launch4" });
            // it only reaches 7, the rest is for lag.
            if (HL2FXLibrary.Ready && muzzle && !string.IsNullOrEmpty(payload) && Networking.WeaponNetworkMessage.TryReadVector(payload, out var point) &&
                (point - muzzle.position).sqrMagnitude < 144f)
                HL2FXLibrary.Instance.GravGunLaunch(muzzle, point);
        }

        private void LaunchBeam(Vector3 point)
        {
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.GravGunLaunch(muzzle, point);
            PhysNetworking.SendWeaponAction(devHoldable, "gravlaunch", Networking.WeaponNetworkMessage.FormatVector(point));
        }

        private void Update()
        {
            if (clawsSoundTimer > 0f) clawsSoundTimer -= Time.deltaTime;
            if (dryfireSoundTimer > 0f) dryfireSoundTimer -= Time.deltaTime;

            if (gravAnimator != null && armMoving)
            {
                float currentLevel = gravAnimator.GetFloat("OpenLevel");
                float newLevel = Mathf.MoveTowards(currentLevel, armTarget, armSpeed * Time.deltaTime);
                gravAnimator.SetFloat("OpenLevel", newLevel);

                if (Mathf.Approximately(newLevel, armTarget))
                {
                    armMoving = false;
                }
            }

            if (launchCooldownActive)
            {
                launchCooldownTimer -= Time.deltaTime;
                if (launchCooldownTimer <= 0f)
                {
                    launchCooldownActive = false;
                }
            }

            if (devHoldable == null)
                devHoldable = GetComponent<GPhysHoldable>();
           // if (rb == null)
           //     rb = GetComponent<Rigidbody>();

            bool inHand = devHoldable != null && devHoldable.isHeld && devHoldable.isMine;
            if (!inHand && Time.unscaledTime < remoteHoldExpires) HoldEffect();
            bool desktop = HEVSuit.IsDesktop;
            if (inHand && grabPoint && (!desktop || !Plugin.Instance.menuEnabled))
            {
                var poller = ControllerInputPoller.instance;
                var leftHand = GorillaLocomotion.GTPlayer.Instance?.LeftHand.controllerTransform;
                bool left = leftHand && transform.IsChildOf(leftHand);
                bool primaryDown = desktop ?
                    (DesktopMouse.Attack2 || Keyboard.current?.iKey.isPressed == true) :
                    poller && (left ? poller.leftControllerPrimaryButton : poller.rightControllerPrimaryButton);
                bool launch = desktop ? DesktopMouse.AttackPressed :
                    poller && ControllerInputPoller.TriggerFloat(left ? XRNode.LeftHand : XRNode.RightHand) > .5f;
                var view = desktop && Camera.main ? Camera.main.transform : grabPoint;
                var ray = new Ray(view.position, view.forward);

                if (primaryDown && !wasPrimaryDown)
                {
                    if (isGrabbing) Release();
                    else if (!launchCooldownActive) TryGrab(ray);
                }
                wasPrimaryDown = primaryDown;

                if (isGrabbing)
                {
                    HoldEffect();
                    SendHold(true);
                    if (grabbedRigidbody && PhysNetworking.LostGrabbedBody(grabbedRigidbody)) Release();
                    else if (grabbedRigidbody) MoveObject();
                    else if (!PhysNetworking.UpdateGrabbedPlayer(devHoldable, ray.GetPoint(1.75f), out _)) Release();
                }

                if (launch && !launchCooldownActive)
                {
                    if (isGrabbing) LaunchObject(ray.direction);
                    else LaunchRaycast(ray);
                }

                if (grabPoint != null && !isGrabbing)
                {
                    if (Physics.Raycast(ray, out RaycastHit hit, grabLimit))
                    {
                        Rigidbody hitRb = hit.collider.attachedRigidbody;
                        if (hitRb != null && !hitRb.isKinematic)
                        {
                            if (!clawsOpen)
                            {
                                if (clawsSoundTimer <= 0f)
                                {
                                    OpenClaws();
                                    clawsOpen = true;
                                    clawsSoundTimer = clawsSoundDebounce;
                                }
                            }
                        }
                        else
                        {
                            if (clawsOpen)
                            {
                                if (clawsSoundTimer <= 0f)
                                {
                                    CloseClaws();
                                    clawsOpen = false;
                                    clawsSoundTimer = clawsSoundDebounce;
                                }
                            }
                        }
                    }
                    else
                    {
                        if (clawsOpen)
                        {
                            if (clawsSoundTimer <= 0f)
                            {
                                CloseClaws();
                                clawsOpen = false;
                                clawsSoundTimer = clawsSoundDebounce;
                            }
                        }
                    }
                }
                else
                {
                    if (!clawsOpen)
                    {
                        if (clawsSoundTimer <= 0f)
                        {
                            OpenClaws();
                            clawsOpen = true;
                            clawsSoundTimer = clawsSoundDebounce;
                        }
                    }
                }
            }
            else
            {
              //  rb.isKinematic = false;
                if (isGrabbing)
                {
                    Release();
                }
                wasPrimaryDown = false;
            }
        }

        private float originalMass, originalDrag, originalAngularDrag;
        private bool originalGravity;
        public Quaternion originalRotation;

        private void TryGrab(Ray ray)
        {
            float reach = Mathf.Min(grabLimit, PhysNetworking.GravityGunPlayerReach);
            if (Physics.Raycast(ray, out var frozen, reach)) Maps.Source.SourceFrozenProp.Grabbed(frozen.collider);
            bool hitSomething = Physics.Raycast(ray, out var hit, reach, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            if (PhysNetworking.TryGrabPlayer(devHoldable, ray, reach, 1.75f, hit))
            {
                isGrabbing = true;
                if (loopsfxSource) loopsfxSource.Play();
                return;
            }
            var body = Vehicles.Jalopy.PullCargo(ray, hit);
            if (!body && (!hitSomething || PhysGun.IsPlayerCollider(hit.collider))) return;
            if (!body) body = hit.rigidbody;
            if (!body || Maps.Source.SourceEntityIO.PhysGunLocked(body) || body.mass > maxGrabMass || !PhysNetworking.TakeForGrab(body)) return;

            originalRotation = body.rotation;
            grabbedRigidbody = body;
            originalMass = body.mass;
            originalDrag = body.linearDamping;
            originalAngularDrag = body.angularDamping;
            originalGravity = body.useGravity;
            grabVelocity = Vector3.zero;
            body.useGravity = false;
            body.linearDamping = 10f;
            body.angularDamping = 10f;
            body.mass = 1f;
            isGrabbing = true;
            if (loopsfxSource) loopsfxSource.Play();

            var root = body.transform.root;
            if (root.TryGetComponent<StriderBuster>(out var buster)) buster.GrabbedByPlayer(Release);
            if (root.TryGetComponent<ManHack>(out var manhack)) manhack.m_bHeldByPhyscannon = true;
            Maps.Source.SourceEntityIO.WeaponHands(body, Maps.Source.SourceEntityIO.HandUse.Grab);
        }

        private Vector3 grabVelocity = Vector3.zero;

        private void MoveObject()
        {
            if (grabbedRigidbody == null) return;

            Vector3 targetPos = grabPoint.position + grabPoint.forward * holdDistance;

            float smoothTime = 1f / holdLerpSpeed; 
            Vector3 newPos = Vector3.SmoothDamp(grabbedRigidbody.position, targetPos, ref grabVelocity, smoothTime, moveSpeed);

            grabbedRigidbody.MovePosition(newPos);

            Quaternion targetRot = grabPoint.rotation;
            grabbedRigidbody.MoveRotation(Quaternion.Slerp(grabbedRigidbody.rotation, targetRot, Time.deltaTime * holdLerpSpeed));

            grabbedRigidbody.velocity *= 0.5f;
            grabbedRigidbody.angularVelocity *= 0.5f;
        }

        private void Release()
        {
            PhysNetworking.ReleaseGrabbedPlayer(devHoldable);
            RestoreHeldBody();
            if (loopsfxSource) loopsfxSource.Stop();
            if (isGrabbing)
            {
                SendHold(false);
                this.EmitSound("physcannon_drop");
            }
            isGrabbing = false;
        }

        private void RestoreHeldBody()
        {
            if (!grabbedRigidbody) return;
            var root = grabbedRigidbody.transform.root;
            if (root.TryGetComponent<StriderBuster>(out var buster)) buster.ReleasedByPlayer();
            if (root.TryGetComponent<ManHack>(out var manhack)) manhack.m_bHeldByPhyscannon = false;
            grabbedRigidbody.useGravity = originalGravity;
            grabbedRigidbody.linearDamping = originalDrag;
            grabbedRigidbody.angularDamping = originalAngularDrag;
            grabbedRigidbody.mass = originalMass;
            Maps.Source.SourceEntityIO.WeaponHands(grabbedRigidbody, Maps.Source.SourceEntityIO.HandUse.Drop);
            grabbedRigidbody = null;
        }

        private void OnDisable()
        {
            if (isGrabbing) Release();
            wasPrimaryDown = false;
        }

        private void LaunchObject(Vector3 direction)
        {
            if (grabbedRigidbody)
            {
                var body = grabbedRigidbody;
                RestoreHeldBody();
                LaunchBeam(body.worldCenterOfMass);
                LaunchBody(body, direction);
                Maps.Source.SourceEntityIO.WeaponHands(body, Maps.Source.SourceEntityIO.HandUse.Launch);
            }
            else
            {
                PhysNetworking.ReleaseGrabbedPlayer(devHoldable, direction);
                PhysNetworking.SendWeaponAction(devHoldable, "gravlaunch");
            }
            SendHold(false);
            isGrabbing = false;
            if (loopsfxSource) loopsfxSource.Stop();
            PlayLaunchEffects();
        }

        private static void LaunchBody(Rigidbody body, Vector3 direction)
        {
            body.useGravity = true;
            body.linearVelocity = Vector3.zero;
            body.AddForce(direction * 270f, ForceMode.Impulse);

            var root = body.transform.root;
            if (root.TryGetComponent<ExplosiveObject>(out var explosive)) explosive.destructOnTouch = true;
            if (root.TryGetComponent<CombineMine>(out var mine)) mine.launchedByPhysGun = true;
            if (root.TryGetComponent<RollerMine>(out var roller)) roller.OnPhysGunDrop(true);
            if (root.TryGetComponent<StriderBuster>(out var buster)) buster.launchedByPlayer = true;
        }

        private void PlayLaunchEffects()
        {
            if (launchParticles) launchParticles.Play();
            if (sfxSource && Plugin.Instance.PhysGunSFX.Length > 9)
            {
                sfxSource.clip = Plugin.Instance.PhysGunSFX[9];
                sfxSource.Play();
            }
            launchCooldownActive = true;
            launchCooldownTimer = launchCooldownTime;
        }

        private void LaunchRaycast(Ray ray)
        {
            if (Physics.Raycast(ray, out var hit, 7f)) Maps.Source.SourceFrozenProp.Grabbed(hit.collider);
            if (hit.collider && hit.rigidbody && !Maps.Source.SourceEntityIO.PhysGunLocked(hit.rigidbody) && !PhysGun.IsPlayerCollider(hit.collider) &&
                PhysNetworking.TakeForGrab(hit.rigidbody) && !hit.rigidbody.isKinematic)
            {
                Maps.Source.SourceEntityIO.WeaponHands(hit.rigidbody, Maps.Source.SourceEntityIO.HandUse.Punt);
                LaunchBeam(hit.point);
                LaunchBody(hit.rigidbody, ray.direction);
                PlayLaunchEffects();
            }
            else if (dryfireSoundTimer <= 0f)
            {
                this.EmitSound("physcannon_dryfire");
                dryfireSoundTimer = dryfireSoundDebounce;
            }
        }

        public override int GetCurrentAmmo() => -1;
        public override int GetMaxAmmo() => -1;
        public override bool IsReloading() => false;
        public override void Shoot(bool leftHand) { }
        public override void StartReload() { }
        public override void DoRecoil(Transform hand) { }
    }
}
