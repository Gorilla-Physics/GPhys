// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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

using GPhys.Abstracts;
using GPhys.Types.Achievements;
using GPhys.Types.Objects.RaceX.StandFamily;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types.Objects
{
    public class Pistol : GWeapon
    {
        public bool gunShipShoots = false;

        private Vector3 recoilOffset = Vector3.zero;
        private Vector3 recoilVelocity = Vector3.zero;
        private float recoilAmount = 0.1f;
        private float recoilSmoothTime = 0.08f;
        private Transform recoilHand = null;

        private Quaternion recoilRotation = Quaternion.identity;
        private float recoilRotationAmount = 7f;
        private float recoilRotationSmoothTime = 0.03f;

        private Quaternion? originalHandLocalRotation = null;
        private Vector3 accumulatedRecoilRotation = Vector3.zero;

        private Vector3? originalHandLocalPosition = null;

        private const float TRIGGER_THRESHOLD = 0.5f;
        private const float RECOIL_RESET_THRESHOLD_SQR = 0.0001f;
        private const float ROTATION_RESET_THRESHOLD_SQR = 0.1f;
        private const float BULLET_HOLE_OFFSET = 0.001f;
        private readonly Vector3 forwardRecoil = -Vector3.forward;

        private Dictionary<Texture2D, Texture2D> readableCache =
            new Dictionary<Texture2D, Texture2D>();

        private void Start()
        {
            currentAmmo = maxAmmo;
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            devHoldable = GetComponent<GPhysHoldable>();
            rb = GetComponent<Rigidbody>();
        }

        public void Update()
        {
            bool inHand = devHoldable.InHand;
            bool inLeftHand = devHoldable.InLeftHand;

            if (inHand)
            {
                rb.isKinematic = true;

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

                if (reloadPressed && !isReloading && currentAmmo < maxAmmo)
                {
                    StartReload();
                }

                if (recoilHand != null)
                {
                    ProcessRecoil();
                }

                if (triggerValue > TRIGGER_THRESHOLD && canShoot && !isReloading)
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
                }

                if (gunShipShoots)
                {
                    canShoot = true;
                    hasPlayedTriggerSound = false;
                }
            }
            else
            {
                rb.isKinematic = false;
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
                GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("holdableaction", devHoldable.ID, "shoot",
                    Photon.Pun.PhotonNetwork.LocalPlayer.UserId, leftHand.ToString());
            }

            VibrationManager.GunshotVibration(leftHand);

            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("pistol", "recoil");

            currentAmmo--;
            canShoot = false;
            lastShotTime = Time.time;

            shootEffect?.Play();
            PlayRandomSound(shootSounds);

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

            if (!gunShipShoots)
            {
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
                ShootLibrary.Instance.FireShot(BulletType.Pistol, shootPoint.position, finalPos, GorillaTagger.Instance.transform, null, 1, new List<Transform>() { this.transform }, true);
            }
            else
            {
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
                ShootLibrary.Instance.FireShot(BulletType.HunterChopper, shootPoint.position, finalPos, GorillaTagger.Instance.transform, null, 1, new List<Transform>() { this.transform });
            }
        }

        public override void DoRecoil(Transform hand)
        {
            if (hand == null)
                return;

            recoilHand = hand;
            originalHandLocalPosition ??= hand.localPosition;
            originalHandLocalRotation ??= hand.localRotation;

            recoilOffset += forwardRecoil * recoilAmount;

            float upwardRecoil = recoilRotationAmount * 2f;
            float horizontalRecoil = UnityEngine.Random.Range(
                -recoilRotationAmount * 0.3f,
                recoilRotationAmount * 0.3f
            );

            accumulatedRecoilRotation += new Vector3(-upwardRecoil, horizontalRecoil, 0f);
            recoilRotation =
                originalHandLocalRotation.Value * Quaternion.Euler(accumulatedRecoilRotation);
        }

        public override void StartReload()
        {
            if (isReloading)
                return;

            if (Photon.Pun.PhotonNetwork.InRoom && devHoldable != null)
            {
                GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("holdableaction", devHoldable.ID, "reload",
                    Photon.Pun.PhotonNetwork.LocalPlayer.UserId);
            }

            isReloading = true;
            PlayRandomSound(reloadSounds);
            Invoke(nameof(CompleteReload), reloadTime);
        }

        private void CompleteReload()
        {
            currentAmmo = maxAmmo;
            isReloading = false;
        }

        private void PlayEmptyClick()
        {
            PlayRandomSound(emptyClickSounds);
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
