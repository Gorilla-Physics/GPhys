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

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.PhysNetwork;
using Photon.Pun;

namespace GPhys.Types.Objects
{
    public class SMG : GWeapon
    {
        public bool gunShipShoots = false;

        private Vector3 recoilOffset = Vector3.zero;
        private Vector3 recoilVelocity = Vector3.zero;
        private float recoilAmount = 0.12f;     
        private float recoilSmoothTime = 0.06f;   
        private Transform recoilHand = null;

        private Quaternion recoilRotation = Quaternion.identity;
        private float recoilRotationAmount = 5f;      
        private float recoilRotationSmoothTime = 0.025f;    

        private Quaternion? originalHandLocalRotation = null;
        private Vector3 accumulatedRecoilRotation = Vector3.zero;

        private Vector3? originalHandLocalPosition = null;

        private const float TRIGGER_THRESHOLD = 0.5f;
        private const float RECOIL_RESET_THRESHOLD_SQR = 0.0001f;
        private const float ROTATION_RESET_THRESHOLD_SQR = 0.1f;
        private const float BULLET_HOLE_OFFSET = 0.001f;
        private readonly Vector3 forwardRecoil = -Vector3.forward;
        public AudioClip smgShotSound;
        public AudioClip smgGrenadeShotSound;

        private Dictionary<Texture2D, Texture2D> readableCache =
            new Dictionary<Texture2D, Texture2D>();

        public Transform grenPoint;

        private void Start()
        {
            currentAmmo = maxAmmo;
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            devHoldable = GetComponent<GPhysHoldable>();
            rb = GetComponent<Rigidbody>();

            grenPoint = transform.FindBone("GrenadePoint");

            fireCooldown = 0.075f; 
            maxAmmo = 45;
            damage = 12f; 
        }
        public bool didGrenadeThisFrame = false;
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

                // get primary
                bool grenadePressed =
                    (
                        inLeftHand
                            ? ControllerInputPoller.instance.leftControllerPrimaryButton
                            : ControllerInputPoller.instance.rightControllerPrimaryButton
                    ) || Keyboard.current.gKey.wasPressedThisFrame;

                if (grenadePressed && !isReloading && !didGrenadeThisFrame)
                {
                    ShootGrenade();
                    didGrenadeThisFrame = true;
                }
                else if(didGrenadeThisFrame && !grenadePressed)
                {
                    didGrenadeThisFrame = false;
                }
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

        public void ShootGrenade()
        {
            if (Photon.Pun.PhotonNetwork.InRoom && devHoldable != null)
            {
                if (devHoldable.ownerUserId == PhotonNetwork.LocalPlayer.UserId) // do i own this?
                {
                    PhysNetworking.SendNetwEvent("objectevent", "shootgrenade", PhysNetworking.SpawnedObjectAndIDs[gameObject], PhotonNetwork.LocalPlayer.UserId);
                }
            }

            audioSource.PlayOneShot(smgGrenadeShotSound);

            GameObject grenade = Instantiate(Plugin.Instance.SMGGrenadePrefab, grenPoint.position, grenPoint.rotation);
            var grenadeRb = grenade.GetComponent<Rigidbody>();
            Collider[] cols = GetComponents<Collider>();
            foreach (var col in cols)
            {
                Physics.IgnoreCollision(grenade.GetComponent<Collider>(), col);
            }
            ExplosiveObject g = grenade.AddComponent<ExplosiveObject>();
            g.effect = grenade.transform.GetChild(0).GetComponent<ParticleSystem>();
            g.source = grenade.transform.GetChild(0).GetComponent<AudioSource>();
            g.explosionData.DamagePlayer = true;
            g.explosionData.IsLethal = false;
            g.destructOnTouch = true;
            g.explosionData.DamageAmount = 25f;
            g.explosionDelay = 3000f;
            grenadeRb.AddForce(
                shootPoint.forward * 10f + Vector3.up * 5f,
                ForceMode.VelocityChange
            );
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

            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("smg", "recoil");

            currentAmmo--;
            canShoot = false;
            lastShotTime = Time.time;

            shootEffect?.Play();

            if (audioSource != null && smgShotSound != null)
            {
                audioSource.PlayOneShot(smgShotSound);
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
                ShootLibrary.Instance.FireShot(BulletType.AR2, shootPoint.position, finalPos, GorillaTagger.Instance.transform, null, 1, new List<Transform>() { this.transform });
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
                -recoilRotationAmount * 0.4f,
                recoilRotationAmount * 0.4f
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
