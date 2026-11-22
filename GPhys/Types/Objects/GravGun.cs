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
using Valve.VR;
using System.Collections;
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

            loopsfxSource = gameObject.AddComponent<AudioSource>();
            loopsfxSource.loop = true;
            loopsfxSource.clip = PrecacheAsset<AudioClip>("superphys_hold_loop");
            loopsfxSource.playOnAwake = false;

            grabPoint = this.FindBone("HoldPoint");
        }

        public void SetArmTarget(float target, float speed)
        {
            armTarget = target;
            armSpeed = speed;
            armMoving = true;
        }

        public void OpenClaws()
        {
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
            SetArmTarget(0f, 8f);
            for (int i = 0; i < AllOrbs.Length; i++)
            {
                if (AllOrbs[i] != null)
                    AllOrbs[i].Stop();
            }
            this.EmitSound("physcannon_claws_close");
        }

        public void LaunchEffect()
        {
            if (orbLaunch != null)
                orbLaunch.Play();
            this.EmitSounds(new[] { "superphys_launch1", "superphys_launch2", "superphys_launch3", "superphys_launch4" });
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
            bool inLeftHand = false;

            if (inHand)
            {
             //   rb.isKinematic = true;

                bool primaryDown = !Keyboard.current.iKey.isPressed ? inLeftHand
                    ? ControllerInputPoller.instance.leftControllerPrimaryButton
                    : ControllerInputPoller.instance.rightControllerPrimaryButton : true;

                float triggerValue = ControllerInputPoller.TriggerFloat(inLeftHand ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand);

                bool primaryPressed = primaryDown && !wasPrimaryDown;

                if (primaryPressed)
                {
                    if (!isGrabbing && !launchCooldownActive)
                    {
                        TryGrab();
                    }
                    else if (isGrabbing)
                    {
                        Release();
                    }
                }

                wasPrimaryDown = primaryDown;

                if (isGrabbing && grabbedRigidbody != null)
                {
                    MoveObject();
                }

                if (grabbedRigidbody == null && isGrabbing)
                {
                    Release();
                }

                if (triggerValue > 0.5f && !launchCooldownActive)
                {
                    if (isGrabbing)
                        LaunchObject();
                    else
                        LaunchRaycast();
                }

                if (grabPoint != null && !isGrabbing)
                {
                    Ray ray = new Ray(grabPoint.position, grabPoint.forward);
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

        private float originalMass = 0f;
        public Quaternion originalRotation;

        private void TryGrab()
        {
            Ray ray = new Ray(grabPoint.position, grabPoint.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, grabLimit))
            {
                Rigidbody rb = hit.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic)
                {
                    if (rb.mass > maxGrabMass)
                        return;

                    if (!ModdingLockedMeasures.isInModdedLobby && rb.transform.root == GorillaTagger.Instance.transform.root)
                        return;

                    float dist = Vector3.Distance(grabPoint.position, hit.point);
                    if (dist <= 6f)
                    {
                        originalRotation = rb.rotation;
                        grabbedRigidbody = rb;
                        originalMass = rb.mass;
                        grabbedRigidbody.useGravity = false;
                        grabbedRigidbody.drag = 10f;
                        grabbedRigidbody.angularDrag = 10f;
                        grabbedRigidbody.mass = 1f; 
                        isGrabbing = true;
                        loopsfxSource.Play();

                        if (grabbedRigidbody.transform.root.gameObject.GetComponent<StriderBuster>() != null)
                        {
                            grabbedRigidbody.transform.root.gameObject.GetComponent<StriderBuster>().GrabbedByPlayer();
                        }

                        if(grabbedRigidbody.transform.root.gameObject.TryGetComponent<ManHack>(out ManHack mh))
                        {
                            mh.m_bHeldByPhyscannon = true;
                        }
                    }
                }
            }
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
            if (grabbedRigidbody != null)
            {
                grabbedRigidbody.useGravity = true;
                grabbedRigidbody.drag = 0f;
                grabbedRigidbody.angularDrag = 0.05f;
                grabbedRigidbody.mass = originalMass > 0f ? originalMass : 1f;
                grabbedRigidbody = null;
                loopsfxSource.Stop();
                this.EmitSound("physcannon_drop");

                if (grabbedRigidbody.transform.root.gameObject.GetComponent<StriderBuster>() != null)
                {
                    grabbedRigidbody.transform.root.gameObject.GetComponent<StriderBuster>().ReleasedByPlayer();
                }
                if (grabbedRigidbody.transform.root.gameObject.TryGetComponent<ManHack>(out ManHack mh))
                {
                    mh.m_bHeldByPhyscannon = false;
                }
            }
            isGrabbing = false;
        }

        private void LaunchObject()
        {
            if (grabbedRigidbody != null)
            {
                Vector3 launchDirection = grabPoint.forward;
                float launchForce = 270f;

                grabbedRigidbody.useGravity = true;
                grabbedRigidbody.velocity = Vector3.zero;
                grabbedRigidbody.AddForce(launchDirection * launchForce, ForceMode.Impulse);

                if (grabbedRigidbody.transform.root.gameObject.GetComponent<ExplosiveObject>() != null)
                {
                    grabbedRigidbody.transform.root.gameObject.GetComponent<ExplosiveObject>().destructOnTouch = true;
                }

                if (grabbedRigidbody.transform.root.gameObject.GetComponent<CombineMine>())
                {
                    grabbedRigidbody.transform.root.gameObject.GetComponent<CombineMine>().launchedByPhysGun = true;
                }

                if(grabbedRigidbody.transform.root.gameObject.GetComponent<StriderBuster>() != null)
                {
                    grabbedRigidbody.transform.root.gameObject.GetComponent<StriderBuster>().launchedByPlayer = true;
                }

                if (launchParticles != null)
                    launchParticles.Play();

                if (sfxSource != null && Plugin.Instance.PhysGunSFX.Length > 9)
                {
                    sfxSource.clip = Plugin.Instance.PhysGunSFX[9];
                    sfxSource.Play();
                }

                grabbedRigidbody = null;
                isGrabbing = false;

                launchCooldownActive = true;
                launchCooldownTimer = launchCooldownTime;

                loopsfxSource.Stop();
            }
        }

        private void LaunchRaycast()
        {
            Ray ray = new Ray(grabPoint.position, grabPoint.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, 7f))
            {
                Rigidbody rb = hit.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic)
                {
                    Vector3 launchDirection = grabPoint.forward;
                    float launchForce = 270f;

                    rb.useGravity = true;
                    rb.velocity = Vector3.zero;
                    rb.AddForce(launchDirection * launchForce, ForceMode.Impulse);

                    if (rb.transform.root.gameObject.GetComponent<ExplosiveObject>() != null)
                    {
                        rb.transform.root.gameObject.GetComponent<ExplosiveObject>().destructOnTouch = true;
                    }

                    if (rb.transform.root.gameObject.GetComponent<CombineMine>())
                    {
                        rb.transform.root.gameObject.GetComponent<CombineMine>().launchedByPhysGun = true;
                    }

                    if (launchParticles != null)
                        launchParticles.Play();

                    if (sfxSource != null && Plugin.Instance.PhysGunSFX.Length > 9)
                    {
                        sfxSource.clip = Plugin.Instance.PhysGunSFX[9];
                        sfxSource.Play();
                    }

                    launchCooldownActive = true;
                    launchCooldownTimer = launchCooldownTime;
                }
            }
            else
            {
                if (dryfireSoundTimer <= 0f)
                {
                    this.EmitSound("physcannon_dryfire");
                    dryfireSoundTimer = dryfireSoundDebounce;
                }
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
