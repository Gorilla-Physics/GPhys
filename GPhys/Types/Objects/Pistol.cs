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
    public class Pistol : MonoBehaviour
    {
        public Transform shootPoint;
        public ParticleSystem shootEffect;
        public float maxRange = 100f;
        public float damage = 25f;
        public float fireCooldown = 0.1f;
        public int maxAmmo = 30;
        public float reloadTime = 1.2f;

        public AudioSource audioSource;
        public AudioClip[] shootSounds;
        public AudioClip[] reloadSounds;
        public AudioClip[] emptyClickSounds;

        public bool gunShipShoots = false;

        private int currentAmmo;
        private bool canShoot = true;
        private bool isReloading = false;
        private float lastShotTime = 0f;
        private bool hasPlayedTriggerSound = false;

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

        public GameObject bulletHolePrefab;
        public float bulletHoleLifetime = 10f;
        public GameObject bulletHoleBloodPrefab;

        private GPhysHoldable devHoldable;
        private Rigidbody rb;
        private Vector3? originalHandLocalPosition = null;

        private const float TRIGGER_THRESHOLD = 0.5f;
        private const float RECOIL_RESET_THRESHOLD_SQR = 0.0001f;
        private const float ROTATION_RESET_THRESHOLD_SQR = 0.1f;
        private const float BULLET_HOLE_OFFSET = 0.001f;
        private readonly Vector3 forwardRecoil = -Vector3.forward;

        private Dictionary<Texture2D, Texture2D> readableCache =
            new Dictionary<Texture2D, Texture2D>();

        public LineRenderer[] debugLines;
        public bool enableDebugLines = false;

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

                if(gunShipShoots)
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

        public void Shoot(bool leftHand)
        {
            if (currentAmmo <= 0)
            {
                PlayEmptyClick();
                return;
            }

            if (Photon.Pun.PhotonNetwork.InRoom && devHoldable != null)
            {
                GPhys.PhysNetwork.AddonMain.SendNetwEvent("holdableaction", devHoldable.ID, "shoot",
                    Photon.Pun.PhotonNetwork.LocalPlayer.UserId, leftHand.ToString());
            }

            VibrationManager.GunshotVibration(leftHand);

            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("pistol", "recoil");

            currentAmmo--;
            canShoot = false;
            lastShotTime = Time.time;

            shootEffect?.Play();
            PlayRandomSound(shootSounds);

            // create scents for both the gunshot in general and the specific shoot point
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
                if (
                    Physics.Raycast(
                        shootPoint.position,
                        shootPoint.forward,
                        out RaycastHit hit,
                        maxRange
                    )
                )
                {
                    ProcessHit(hit);
                }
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

        private void ProcessHit(RaycastHit hit)
        {
            GameObject hitObject = hit.collider.gameObject;
            if(hitObject.TryGetComponent<Rigidbody>(out var rb))
            {
                if (hitObject.transform.root.TryGetComponent<Ragdoll>(out var rag))
                {
                    Vector3 forceDirection = hit.point - shootPoint.position;
                    rb.AddForceAtPosition(forceDirection.normalized * damage * 0.4f, hit.point, ForceMode.Impulse);
                }
            }

            hit.PlayImpactSound(ImpactSoundManager.ImpactType.ImpactBullet);

            if (hitObject.TryGetComponent<Zombie>(out var zombie))
            {
                // Calculate collider top (head area)
                Transform crab = zombie.FindBone("ValveBiped.HC_Head_Bone");
                bool isHeadshot = Vector3.Distance(crab.position, hit.point) < 0.2f;

                if (isHeadshot)
                {
                    zombie.wasHeadshotted = true;
                    zombie.TakeDamage(float.MaxValue); // instant kill on headshot
                    return;
                }
            }

            if (hitObject.TryGetComponent<GNPC>(out var npc))
            {
                npc.TakeDamage(damage);
                Debug.Log($"Hit NPC {npc.name} for {damage} damage");
                CreateBulletHole(hit, true);
                BloodSystem.SplashBlood(hit.point);
                return;
            }

            if (hitObject.TryGetComponent<Headcrab>(out var headcrab))
            {
                headcrab.TakeDamage(damage);
                Debug.Log($"Hit Headcrab for {damage} damage");
                CreateBulletHole(hit, true);
                return;
            }

            if (hitObject.TryGetComponent<Houndeye>(out var houndeye))
            {
                houndeye.TakeDamage(damage);
                Debug.Log($"Hit Houndeye for {damage} damage");
                CreateBulletHole(hit, true);
                return;
            }

            if (hitObject.TryGetComponent<ExplosiveObject>(out var explosive))
            {
                explosive.Explode();
                Debug.Log("Hit Explosive Object");
                return;
            }

            if (hitObject.TryGetComponent<Barnacle>(out var barnacle))
            {
                barnacle.TakeDamage(damage);
                Debug.Log($"Hit Barnacle for {damage} damage");
                CreateBulletHole(hit, true);
                return;
            }
            Collider[] nearby = Physics.OverlapSphere(hit.point, 8f);
            for (int i = 0; i < nearby.Length; i++)
            {
                if (!nearby[i].TryGetComponent<GNPC>(out var npc2)) continue;
                if (npc2.GetType() == typeof(Geneworm)) continue;

                Debug.Log($"Performing mesh hit test on NPC {npc2.name}");

                SkinnedMeshRenderer[] meshes = npc2.GetComponentsInChildren<SkinnedMeshRenderer>();

                for (int m = 0; m < meshes.Length; m++)
                {
                    Bounds worldBounds = meshes[m].bounds;
                    if (enableDebugLines)
                    {
                        if (debugRenderes == null || debugRenderes.Length == 0)
                        {
                            GameObject lineObj = new GameObject("DebugLineRenderer");
                            var lineRenderer = lineObj.AddComponent<LineRenderer>();
                            lineRenderer.loop = true; // optional, keeps it connected
                            lineRenderer.widthMultiplier = 0.02f;
                            lineRenderer.material = new Material(Shader.Find("GUI/Text Shader"));
                            debugRenderes = new LineRenderer[] { lineRenderer };
                        }

                        if (debugRenderes != null && debugRenderes.Length > 0)
                        {
                            var lineRenderer = debugRenderes[0];

                            // Calculate the 8 corners of the bounds
                            Vector3 min = worldBounds.min;
                            Vector3 max = worldBounds.max;

                            Vector3[] corners = new Vector3[8]
                            {
            new Vector3(min.x, min.y, min.z),
            new Vector3(max.x, min.y, min.z),
            new Vector3(max.x, max.y, min.z),
            new Vector3(min.x, max.y, min.z),
            new Vector3(min.x, min.y, max.z),
            new Vector3(max.x, min.y, max.z),
            new Vector3(max.x, max.y, max.z),
            new Vector3(min.x, max.y, max.z)
                            };

                            // Define the edges of the box
                            Vector3[] linePositions = new Vector3[]
                            {
            corners[0], corners[1],
            corners[1], corners[2],
            corners[2], corners[3],
            corners[3], corners[0],

            corners[4], corners[5],
            corners[5], corners[6],
            corners[6], corners[7],
            corners[7], corners[4],

            corners[0], corners[4],
            corners[1], corners[5],
            corners[2], corners[6],
            corners[3], corners[7]
                            };

                            lineRenderer.positionCount = linePositions.Length;
                            lineRenderer.SetPositions(linePositions);
                            lineRenderer.startColor = Color.red;
                            lineRenderer.endColor = Color.red;
                            lineRenderer.enabled = true;

                            Invoke(nameof(DisableDebugLine), 2f);
                        }
                    }
                    // Check if the raycast would hit the world bounds
                    bool hitConfirmed = false;
                    Ray ray = new Ray(shootPoint.position, shootPoint.forward);

                    // Check intersection between the ray and world bounds
                    if (worldBounds.IntersectRay(ray, out float distanceToBounds))
                    {
                        // Make sure the intersection is within the actual hit distance
                        if (distanceToBounds <= hit.distance)
                        {
                            hitConfirmed = true;
                            Debug.Log($"Confirmed hit on NPC {npc2.name} via raycast-world bounds intersection");
                            npc2.TakeDamage(damage);
                            CreateBulletHole(hit, true);
                            Vector3 intersectPoint = ray.GetPoint(distanceToBounds);
                            BloodSystem.SplashBlood(intersectPoint);
                        }
                    }

                    // Fallback if raycast doesn't intersect world bounds
                    if (!hitConfirmed)
                    {
                        Debug.Log($"Hit on NPC {npc2.name} ignored, raycast outside world bounds");
                    }
                }
            }

            if (hitObject.TryGetComponent<Geneworm.GenewormEye>(out Geneworm.GenewormEye eye))
            {
                eye.TakeDamage(damage);
                Debug.Log($"Hit Geneworm Eye for {damage} damage");
                CreateBulletHole(hit, true);
                return;
            }
            if (hitObject.TryGetComponent<Geneworm.GenewormOrb>(out Geneworm.GenewormOrb orbit))
            {
                orbit.TakeDamage(damage);
                Debug.Log($"Hit Geneworm Orbit for {damage} damage");
                CreateBulletHole(hit, true);
                return;
            }
            if (hitObject.TryGetComponent<Geneworm>(out Geneworm geneworm))
            {
                return;
            }
            CreateBulletHole(hit);
        }

        private LineRenderer[] debugRenderes;

        private void DisableDebugLine()
        {
            if (debugRenderes != null)
            {
                foreach (var lineRenderer in debugRenderes)
                {
                    lineRenderer.enabled = false;
                }
            }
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

        private void CreateBulletHole(RaycastHit hit, bool isBlood = false)
        {
            GameObject prefab = isBlood ? bulletHoleBloodPrefab : bulletHolePrefab;
            Debug.Log($"Creating bullet hole at {hit.point} with normal {hit.normal}");
            if (prefab == null)
            {
                Debug.LogWarning("Bullet hole prefab is not set.");
                return;
            }

            GameObject hole = null;

            try
            {
                Quaternion bulletRotation = Quaternion.FromToRotation(Vector3.forward, hit.normal);
                Vector3 position = hit.point + hit.normal * BULLET_HOLE_OFFSET;

                hole = Instantiate(prefab, position, bulletRotation);
                hole.transform.SetParent(hit.collider.transform, true);

                Vector3 worldScale = Vector3.one;
                if (hole.transform.parent != null)
                {
                    Vector3 parentLossyScale = hole.transform.parent.lossyScale;
                    worldScale = new Vector3(
                        parentLossyScale.x != 0 ? 1f / parentLossyScale.x : 1f,
                        parentLossyScale.y != 0 ? 1f / parentLossyScale.y : 1f,
                        parentLossyScale.z != 0 ? 1f / parentLossyScale.z : 1f
                    );
                }
                hole.transform.localScale = worldScale;
            }
            catch (Exception e)
            {
                Debug.LogError($"Error creating bullet hole: {e.Message}");
                return;
            }

            Destroy(hole, bulletHoleLifetime);
        }

        public void DoRecoil(Transform hand)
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

        public void StartReload()
        {
            if (isReloading)
                return;

            if (Photon.Pun.PhotonNetwork.InRoom && devHoldable != null)
            {
                GPhys.PhysNetwork.AddonMain.SendNetwEvent("holdableaction", devHoldable.ID, "reload",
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

        public int GetCurrentAmmo() => currentAmmo;

        public int GetMaxAmmo() => maxAmmo;

        public bool IsReloading() => isReloading;
    }
}
