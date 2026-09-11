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

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using GPhys.Abstracts;

namespace GPhys.Types.Objects
{
    public class AR2 : GWeapon
    {
        public bool gunShipShoots = false;

        private Vector3 recoilOffset = Vector3.zero;
        private Vector3 recoilVelocity = Vector3.zero;
        private float recoilAmount = 0.15f;
        private float recoilSmoothTime = 0.05f;
        private Transform recoilHand = null;

        public ParticleSystem bellyParticle;

        private Quaternion recoilRotation = Quaternion.identity;
        private float recoilRotationAmount = 6f;
        private float recoilRotationSmoothTime = 0.03f;

        private Quaternion? originalHandLocalRotation = null;
        private Vector3 accumulatedRecoilRotation = Vector3.zero;

        private Vector3? originalHandLocalPosition = null;

        private const float TRIGGER_THRESHOLD = 0.5f;
        private const float RECOIL_RESET_THRESHOLD_SQR = 0.0001f;
        private const float ROTATION_RESET_THRESHOLD_SQR = 0.1f;
        private const float BULLET_HOLE_OFFSET = 0.001f;
        private readonly Vector3 forwardRecoil = -Vector3.forward;

        public AudioClip ar2ShotSound;
        public AudioClip ar2AltFireSound;
        public AudioClip ar2ReloadFirst;
        public AudioClip ar2ReloadLast;
        public AudioClip ar2Charge;

        private Dictionary<Texture2D, Texture2D> readableCache =
            new Dictionary<Texture2D, Texture2D>();

        private bool shotDelayed = false;
        private float delayedFireTime = 0f;
        private int shotsFired = 0;
        private float altFireRadius = 10f;
        private float altFireDuration = 2f;
        private float altFireMass = 150f;

        private void Start()
        {
            currentAmmo = maxAmmo;
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            devHoldable = GetComponent<GPhysHoldable>();
            //rb = GetComponent<Rigidbody>();

            bellyParticle = transform.FindBone("bellyparticle").GetComponent<ParticleSystem>();

            fireCooldown = 0.1f;
            maxAmmo = 30;
            damage = 11f;
        }

        public bool didAltFireThisFrame = false;
        public void Update()
        {
            bool inHand = devHoldable.isHeld && devHoldable.isMine;
            bool inLeftHand = false;

            if (inHand)
            {
               // rb.isKinematic = true;

                float triggerValue = !Keyboard.current.xKey.isPressed
                    ? ControllerInputPoller.TriggerFloat(
                        inLeftHand
                            ? UnityEngine.XR.XRNode.LeftHand
                            : UnityEngine.XR.XRNode.RightHand
                    )
                    : 1f;

                bool reloadPressed =
                    (
                        inLeftHand
                            ? ControllerInputPoller.instance.leftControllerSecondaryButton
                            : ControllerInputPoller.instance.rightControllerSecondaryButton
                    ) || Keyboard.current.bKey.wasPressedThisFrame;

                bool altFirePressed =
                    (
                        inLeftHand
                            ? ControllerInputPoller.instance.leftControllerPrimaryButton
                            : ControllerInputPoller.instance.rightControllerPrimaryButton
                    ) || Keyboard.current.gKey.wasPressedThisFrame;

                if (shotDelayed && Time.time > delayedFireTime)
                {
                    DelayedAttack();
                }

                if (altFirePressed && !isReloading && !didAltFireThisFrame && !shotDelayed)
                {
                    SecondaryAttack();
                    didAltFireThisFrame = true;
                }
                else if (didAltFireThisFrame && !altFirePressed)
                {
                    didAltFireThisFrame = false;
                }

                if (reloadPressed && !isReloading && currentAmmo < maxAmmo && !shotDelayed)
                {
                    StartReload();
                }

                if (recoilHand != null)
                {
                    ProcessRecoil();
                }

                if (triggerValue > TRIGGER_THRESHOLD && canShoot && !isReloading && !shotDelayed)
                {
                    if (!hasPlayedTriggerSound)
                    {
                        Shoot(inLeftHand);
                        hasPlayedTriggerSound = true;
                    }
                }
                else if (triggerValue <= TRIGGER_THRESHOLD)
                {
                    hasPlayedTriggerSound = false;
                }

                if (!canShoot && Time.time - lastShotTime >= fireCooldown)
                {
                    canShoot = true;
                    hasPlayedTriggerSound = false;
                }

                if (gunShipShoots)
                {
                    canShoot = true;
                    hasPlayedTriggerSound = false;
                }
            }
            else
            {
               // rb.isKinematic = false;
                ResetRecoil();
            }
        }

        private void ProcessRecoil()
        {
            recoilOffset = Vector3.SmoothDamp(
                recoilOffset,
                Vector3.zero,
                ref recoilVelocity,
                recoilSmoothTime * 0.5f
            );

            float dampingFactor = Time.deltaTime / (recoilRotationSmoothTime * 3f);
            accumulatedRecoilRotation = Vector3.Slerp(
                accumulatedRecoilRotation,
                Vector3.zero,
                dampingFactor
            );

            recoilHand.localPosition += recoilOffset;

            Quaternion recoilDelta = Quaternion.Euler(accumulatedRecoilRotation);
            recoilHand.localRotation = recoilHand.localRotation * recoilDelta;

            if (
                recoilOffset.sqrMagnitude < RECOIL_RESET_THRESHOLD_SQR
                && accumulatedRecoilRotation.sqrMagnitude < ROTATION_RESET_THRESHOLD_SQR
            )
            {
                ResetRecoil();
            }
        }

        private void SecondaryAttack()
        {
            if (shotDelayed)
                return;

            shotDelayed = true;
            delayedFireTime = Time.time + ar2AltFireSound.length * 0.5f;
            canShoot = false;
            lastShotTime = Time.time;

            if (audioSource != null && ar2Charge != null)
            {
                audioSource.PlayOneShot(ar2Charge);
            }
            if(bellyParticle != null)
            {
                bellyParticle.Play();
            }

            VibrationManager.GunshotVibration(
                //devHoldable.InLeftHand
                false);
            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("ar2", "altfire");
        }

        private void DelayedAttack()
        {
            shotDelayed = false;

            if (audioSource != null && ar2AltFireSound != null)
            {
                audioSource.PlayOneShot(ar2AltFireSound);
            }

            VibrationManager.GunshotVibration(
                //devHoldable.InLeftHand
                false);

            Vector3 velocity = shootPoint.forward * 10f;

            Plugin.Instance.SpawnCombineBall(shootPoint.position, shootPoint.rotation, velocity);

            Transform handTransform =// devHoldable.InLeftHand
                false
                ? GorillaTagger.Instance.leftHandTransform
                : GorillaTagger.Instance.rightHandTransform;

            DoRecoil(handTransform, true);      

            canShoot = true;
            hasPlayedTriggerSound = false;
        }

        private void ResetRecoil()
        {
            if (recoilHand != null)
            {
                if (originalHandLocalPosition.HasValue)
                    recoilHand.localPosition = originalHandLocalPosition.Value;
                if (originalHandLocalRotation.HasValue)
                    recoilHand.localRotation = originalHandLocalRotation.Value;

                originalHandLocalPosition = null;
                originalHandLocalRotation = null;
                accumulatedRecoilRotation = Vector3.zero;
                recoilHand = null;
            }
        }

        public override void Shoot(bool leftHand)
        {
            if (currentAmmo <= 0)
            {
                PlayEmptyClick();
                return;
            }

            if (Photon.Pun.PhotonNetwork.InRoom && devHoldable != null)
            {
                GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("holdableaction", "shoot",
                    Photon.Pun.PhotonNetwork.LocalPlayer.UserId, leftHand.ToString());
            }

            VibrationManager.GunshotVibration(leftHand);

            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("ar2", "recoil");

            currentAmmo--;
            canShoot = false;
            lastShotTime = Time.time;
            shotsFired++;

            shootEffect?.Play();

            if (audioSource != null && ar2ShotSound != null)
            {
                audioSource.PlayOneShot(ar2ShotSound);
            }

            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.Gunfire,
                shootPoint.position,
                2.5f,
                0.9f,
                true,
                shootPoint
            );
            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.Gunfire,
                shootPoint.position,
                0.5f,
                120f,
                true
            );

            Transform handTransform = leftHand
                ? GorillaTagger.Instance.leftHandTransform
                : GorillaTagger.Instance.rightHandTransform;
            DoRecoil(handTransform);


            Vector3 finalPos = shootPoint.position + shootPoint.forward * maxRange;
            if (
                Physics.Raycast(
                    shootPoint.position,
                    shootPoint.forward,
                    out RaycastHit hit,
                    maxRange
                )
            )
            {
                finalPos = hit.point;
            }
            ShootLibrary.Instance.FireShot(BulletType.AR2, shootPoint.position, finalPos, GorillaTagger.Instance.transform, null, 1, new List<Transform>() { this.transform }, true);
        }

        public void DoRecoil(Transform hand, bool isAltFire = false)
        {
            if (hand == null)
                return;

            recoilHand = hand;
            originalHandLocalPosition ??= hand.localPosition;
            originalHandLocalRotation ??= hand.localRotation;

            float recoilMultiplier = isAltFire ? 3f : GetRecoilMultiplier();
            recoilOffset += forwardRecoil * recoilAmount * recoilMultiplier;

            float upwardRecoil = recoilRotationAmount * recoilMultiplier;
            float horizontalRecoil = UnityEngine.Random.Range(
                -recoilRotationAmount * 0.3f * recoilMultiplier,
                recoilRotationAmount * 0.3f * recoilMultiplier
            );

            accumulatedRecoilRotation += new Vector3(-upwardRecoil, horizontalRecoil, 0f);
            recoilRotation =
                originalHandLocalRotation.Value * Quaternion.Euler(accumulatedRecoilRotation);
        }

        public override void DoRecoil(Transform hand)
        {
            DoRecoil(hand, false);
        }

        private float GetRecoilMultiplier()
        {
            if (shotsFired < 2) return 1f;
            if (shotsFired < 3) return 1.2f;
            if (shotsFired < 4) return 1.4f;
            return 1.6f;
        }

        public override void StartReload()
        {
            if (isReloading || shotDelayed)
                return;

            if (Photon.Pun.PhotonNetwork.InRoom && devHoldable != null)
            {
                GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("holdableaction", "reload",
                    Photon.Pun.PhotonNetwork.LocalPlayer.UserId);
            }

            isReloading = true;
            shotsFired = 0;
            // PlayRandomSound(reloadSounds);
            audioSource.PlayOneShot(ar2ReloadFirst);
            Invoke(nameof(CompleteReload), reloadTime);
        }

        private void CompleteReload()
        {
            currentAmmo = maxAmmo;
            isReloading = false;
        }

        private void PlayEmptyClick()
        {
           // PlayRandomSound(emptyClickSounds);
        }

        private void PlayRandomSound(AudioClip[] sounds)
        {
            if (audioSource != null && sounds != null && sounds.Length > 0)
            {
                AudioClip clip = sounds[UnityEngine.Random.Range(0, sounds.Length)];
                audioSource.PlayOneShot(clip);
            }
        }

        public override int GetCurrentAmmo() => currentAmmo;

        public override int GetMaxAmmo() => maxAmmo;

        public override bool IsReloading() => isReloading;

        public bool CanHolster()
        {
            return !shotDelayed;
        }

        private Texture2D GetReadableTexture(Texture2D original)
        {
            if (readableCache.TryGetValue(original, out var cachedTexture))
                return cachedTexture;

            RenderTexture rt = RenderTexture.GetTemporary(
                original.width,
                original.height,
                0,
                RenderTextureFormat.Default,
                RenderTextureReadWrite.Linear
            );

            Graphics.Blit(original, rt);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;

            Texture2D readableTexture = new Texture2D(
                original.width,
                original.height,
                TextureFormat.RGBA32,
                false
            );
            readableTexture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            readableTexture.Apply();

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);

            readableCache[original] = readableTexture;
            return readableTexture;
        }
    }
}
