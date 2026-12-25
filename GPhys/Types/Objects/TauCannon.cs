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

using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types.Objects.RaceX.StandFamily;
using GPhys.Types.Objects.Vehicles;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class TauCannon : MonoBehaviour
    {
        public Transform shootPoint;
        public ParticleSystem chargeEffect;
        public ParticleSystem fireEffect;
        public LineRenderer beamRenderer;
        public float maxRange = 8192f;
        public float primaryDamage = 20f;
        public float maxSecondaryDamage = 200f;
        public float chargeTime = 4f;
        public float primaryCooldown = 0.2f;
        public float overchargeTime = 10f;
        public float overchargeDamage = 50f;
        public float penetrationThickness = 100f;
        public float reflectionAngle = 60f;

        public AudioSource audioSource;
        public AudioClip[] chargeSounds;
        public AudioClip[] fireSounds;
        public AudioClip[] aftershockSounds;
        public AudioClip overchargeSound;
        public AudioClip spinUpSound;

        public GameObject impactPrefab;
        public GameObject explosionPrefab;
        public float beamWidth = 0.1f;
        public Material beamMaterial;

        public GPhysHoldable devHoldable;

        public bool isCharging = false;
        public bool canShoot = true;
        public float chargeStartTime = 0f;
        public float lastShotTime = 0f;
        public float aftershockTime = 0f;
        public bool hasPlayedSpinUp = false;
        public bool isPrimaryFire = false;

        public const float TRIGGER_THRESHOLD = 0.5f;
        public const int MAX_BOUNCES = 10;
        public const float BEAM_LIFETIME = 0.1f;

        public Transform coolRotateTHing;

        public float currentSpinSpeed = 0f; // put this at class level
        public float spinDampSpeed = 4f;    // how quickly it winds down

        public bool isVehicleCannon = false;
        public ScoutCar carParent;

        public Vector3 aimDirection;

        public void Start()
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            if (!isVehicleCannon)
            {
                devHoldable = GetComponent<GPhysHoldable>();
            }

            if (shootPoint == null)
                shootPoint = this.transform.Find("LR");

            beamRenderer = GetComponentInChildren<LineRenderer>();
            coolRotateTHing = this.transform.FindBone("Rig_Buggy.gun_cylinders");

            if (beamRenderer != null)
            {
                beamRenderer.enabled = false;
                if (beamMaterial != null)
                    beamRenderer.material = beamMaterial;
            }
        }

        public void Update()
        {
            bool inHand = isVehicleCannon && carParent.isPlayerControlling;
            bool inLeftHand = !isVehicleCannon;
            if(!isVehicleCannon)
            {
                inHand = devHoldable.isHeld && devHoldable.isMine;
                inLeftHand = false;
            }

            if (inHand)
            {
                float triggerValue = ControllerInputPoller.TriggerFloat(
                    inLeftHand ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand
                );

                bool primaryPressed = triggerValue > TRIGGER_THRESHOLD || (isVehicleCannon ? DesktopMouse.VehicleAttack : DesktopMouse.Attack);
                bool secondaryPressed = (inLeftHand
                    ? ControllerInputPoller.instance.leftControllerPrimaryButton
                    : ControllerInputPoller.instance.rightControllerPrimaryButton) || (isVehicleCannon ? DesktopMouse.VehicleAttack2 : DesktopMouse.Attack2);

                if (primaryPressed && canShoot && !isCharging)
                {
                    PrimaryAttack();
                }

                if (secondaryPressed)
                {
                    SecondaryAttack();
                }
                else if (isCharging)
                {
                    ReleaseCharge();
                }

                if (!canShoot && Time.time - lastShotTime >= primaryCooldown)
                {
                    canShoot = true;
                }


                if (isCharging && Time.time - chargeStartTime >= overchargeTime)
                {
                    Overcharge();
                }

                UpdateChargeEffects();
            }
            else
            {
                if (isCharging && devHoldable?.isMine == false && Time.time - chargeStartTime <= overchargeTime + .5f)
                    UpdateChargeEffects();
                else if (isCharging)
                {
                    StopCharging();
                }
            }
            if (aftershockTime > 0f && Time.time >= aftershockTime)
            {
                PlayAfterShock();
                aftershockTime = 0f;
            }
        }

        public void SetAimDirection(Vector3 dir)
        {
            this.aimDirection = dir;
        }

        public void LateUpdate()
        {
            if (isVehicleCannon)
            {
                if (carParent == null)
                    carParent = GetComponentInParent<ScoutCar>();
            }
            if (shootPoint == null)
                shootPoint = this.transform.FindBone("LR");
            if (coolRotateTHing == null)
                coolRotateTHing = this.transform.FindBone("Rig_Buggy.gun_cylinders");
            if (beamRenderer == null)
                beamRenderer = GetComponentInChildren<LineRenderer>();
            if (audioSource == null)
            {
                if (GetComponent<AudioSource>() == null)
                    audioSource = gameObject.AddComponent<AudioSource>();
                else
                    audioSource = GetComponent<AudioSource>();
            }

            // is any of this null. (its always null)
            if (beamRenderer != null && shootPoint != null)
                beamRenderer.SetPosition(0, shootPoint.position);

            if (isCharging)
            {
                float chargePercent = Mathf.Clamp01((Time.time - chargeStartTime) / chargeTime);
                float spinSpeed = Mathf.Lerp(0f, 980f, chargePercent);
                currentSpinSpeed = spinSpeed;

                if (coolRotateTHing != null)
                    coolRotateTHing.Rotate(new Vector3(0, 0, 1), currentSpinSpeed * Time.deltaTime, Space.Self);

                float normalizedSpeed = spinSpeed / 980f;
                float duration = 0.05f;
                float frequency = Mathf.Lerp(0.2f, 1f, normalizedSpeed);
                float amplitude = Mathf.Lerp(0.1f, 1f, normalizedSpeed);

                bool isLeftHand = false;
                if (devHoldable != null)
                    isLeftHand = false;

                if (devHoldable?.isMine != false)
                        VibrationManager.Vibrate(duration, frequency, amplitude, isLeftHand);
            }
            else
            {
                currentSpinSpeed = Mathf.Lerp(currentSpinSpeed, 0f, Time.deltaTime * spinDampSpeed);

                if (Mathf.Abs(currentSpinSpeed) > 0.01f)
                {
                    if (coolRotateTHing != null)
                        coolRotateTHing.Rotate(new Vector3(0, 0, 1), currentSpinSpeed * Time.deltaTime, Space.Self);

                    float normalizedSpeed = Mathf.Clamp01(Mathf.Abs(currentSpinSpeed) / 980f);
                    float duration = 0.05f;
                    float frequency = Mathf.Lerp(0.2f, 1f, normalizedSpeed);
                    float amplitude = Mathf.Lerp(0.1f, 1f, normalizedSpeed);

                    bool isLeftHand = false;
                    if (devHoldable != null)
                        isLeftHand = false;

                    if (devHoldable?.isMine != false)
                        VibrationManager.Vibrate(duration, frequency, amplitude, isLeftHand);
                }
            }
        }


        public void PrimaryAttack()
        {
            isPrimaryFire = true;
            canShoot = false;
            lastShotTime = Time.time;

            wasLastAttackCharged = false;

            GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "taufire");
            if (devHoldable?.isMine != false) VibrationManager.GunshotVibration(false);

            PlayRandomSound(fireSounds);
            fireEffect?.Play();

            aftershockTime = Time.time + Random.Range(0.3f, 0.8f);

            StartCoroutine(RotateCoolRotateThingABit(50f, 0.5f, 0f));

            EZBHaptic.GPhysHaptics.PlayWeaponHaptic("tau", "fire");

            Fire(primaryDamage);
        }

        public IEnumerator RotateCoolRotateThingABit(float strength, float duration, float endStrength)
        {
            float elapsed = 0f;
            float startStrength = strength;
            float smoothVelocity = 0f;

            while (elapsed < duration)
            {
                float t = elapsed / duration;
                float targetStrength = Mathf.Lerp(startStrength, endStrength, Mathf.SmoothStep(0f, 1f, t));
                float currentStrength = Mathf.SmoothDamp(strength, targetStrength, ref smoothVelocity, 0.1f);

                coolRotateTHing.Rotate(new Vector3(0, 0, 1), currentStrength * Time.deltaTime * 60f, Space.Self);

                strength = currentStrength;
                elapsed += Time.deltaTime;
                yield return null;
            }

            coolRotateTHing.Rotate(new Vector3(0, 0, 1), endStrength * Time.deltaTime * 60f, Space.Self);
        }

        public void SecondaryAttack()
        {
            if (!isCharging)
            {
                StartCharging();
            }
        }

        public void StartCharging()
        {
            GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "taucharge");

            isCharging = true;
            chargeStartTime = Time.time;
            hasPlayedSpinUp = false;
            isPrimaryFire = false;

            wasLastAttackCharged = false;

            chargeEffect?.Play();

            if (spinUpSound != null)
            {
                audioSource.clip = spinUpSound;
                audioSource.loop = true;

                // loops from 2.633 seconds in

                audioSource.Play();
                hasPlayedSpinUp = true;
            }
            if (devHoldable?.isMine != false) EZBHaptic.GPhysHaptics.PlayWeaponHaptic("tau", "charge");
        }

        public void ReleaseCharge()
        {
            if (!isCharging) return;

            float chargePercent = Mathf.Clamp01((Time.time - chargeStartTime) / chargeTime);
            float damage = Mathf.Lerp(primaryDamage, maxSecondaryDamage, chargePercent);

            GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "taufire");

            StopCharging();

            if (devHoldable?.isMine != false)
            {
                VibrationManager.GunshotVibration(true);
                VibrationManager.GunshotVibration(false);
                EZBHaptic.GPhysHaptics.PlayWeaponHaptic("tau", "fire");
            }

            PlayRandomSound(fireSounds);
            fireEffect?.Play();

            aftershockTime = Time.time + Random.Range(0.3f, 0.8f);

            Vector3 baseControllerPos = XRSettings.isDeviceActive ? HEVSuit.Instance.rightHEVHand.handTransform.position : Camera.main.transform.position;
            Vector3 aimDirection = XRSettings.isDeviceActive ? HEVSuit.Instance.rightHEVHand.handTransform.forward : Camera.main.transform.forward;

            Vector3 startPos = shootPoint.position;
            Vector3 direction = shootPoint.forward;

            if (isVehicleCannon)
            {
                startPos = shootPoint.position;
                direction = aimDirection;
            }

            Vector3 finalPos = startPos + direction * maxRange;
            if (
                Physics.Raycast(
                    startPos,
                    direction,
                    out RaycastHit hit,
                    maxRange
                )
            )
            {
                finalPos = hit.point;
            }
            float multiplier = 20f / Mathf.Max(1f, Vector3.Distance(baseControllerPos, finalPos)); 
            ShootLibrary.Instance.FireShot(BulletType.Tau, startPos, finalPos, GorillaTagger.Instance.transform, null, multiplier, ShotIgnores(), FiredByMe, isVehicleCannon ? 0f : -1f);
        }

        public void Overcharge()
        {
            GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "tauovercharge");
            PlayNetworkOvercharge();
        }

        internal void PlayNetworkOvercharge()
        {
            StopCharging();
            if (overchargeSound && audioSource) audioSource.PlayOneShot(overchargeSound);
            aftershockTime = Time.time + 1f;
        }

        public bool wasLastAttackCharged = false;

        public void StopCharging()
        {
            isCharging = false;
            chargeEffect?.Stop();

            if (audioSource != null && hasPlayedSpinUp)
            {
                audioSource.Stop();
                audioSource.pitch = 1f;
                audioSource.loop = false;
                hasPlayedSpinUp = false;
                wasLastAttackCharged = true;
            }
        }

        private void OnDisable()
        {
            aftershockTime = 0f;
            if (isCharging) StopCharging();
        }

        internal void PlayNetworkShotEffects()
        {
            if (isCharging) StopCharging();
            PlayRandomSound(fireSounds);
            fireEffect?.Play();
            aftershockTime = Time.time + .5f;
        }

        public void UpdateChargeEffects()
        {
            if (isCharging)
            {
                float chargePercent = (Time.time - chargeStartTime) / chargeTime;

                if (audioSource.isPlaying)
                {
                    float pitch = Mathf.Lerp(1f, 2.5f, chargePercent);
                    audioSource.pitch = Mathf.Clamp(pitch, 1f, 2.5f);
                }

                if (chargeEffect != null)
                {
                    var emission = chargeEffect.emission;
                    emission.rateOverTime = Mathf.Lerp(10f, 50f, chargePercent);
                }
            }
        }

        // the muzzle sits inside the car's own box, so the whole car has to let the shot out.
        private List<Transform> ShotIgnores() => new() { isVehicleCannon && carParent ? carParent.transform : transform };
        private bool FiredByMe => isVehicleCannon ? carParent && carParent.isPlayerControlling : devHoldable?.isMine == true;

        public void Fire(float damage)
        {
            Vector3 baseControllerPos = XRSettings.isDeviceActive ? HEVSuit.Instance.rightHEVHand.handTransform.position : Camera.main.transform.position;
            Vector3 aimDirection = XRSettings.isDeviceActive ? HEVSuit.Instance.rightHEVHand.handTransform.forward : Camera.main.transform.forward;

            Vector3 startPos = shootPoint.position;
            Vector3 direction = shootPoint.forward;

            if(isVehicleCannon)
            {
                startPos = shootPoint.position;
                direction = aimDirection;
            }

            GPhys.PhysNetwork.PhysNetworking.SendWeaponAction(devHoldable, "taufire");

            Vector3 finalPos = startPos + direction * maxRange;
            if (
                Physics.Raycast(
                    startPos,
                    direction,
                    out RaycastHit hit,
                    maxRange
                )
            )
            {
                finalPos = hit.point;
            }
            ShootLibrary.Instance.FireShot(BulletType.Tau, startPos, finalPos, GorillaTagger.Instance.transform, null, 1, ShotIgnores(), FiredByMe, isVehicleCannon ? 0f : -1f);
        }

        public void FireBeam(Vector3 startPos, Vector3 direction, float damage, int bouncesLeft)
        {
            if (bouncesLeft <= 0 || damage <= 10f) return;

            if (Physics.Raycast(startPos, direction, out RaycastHit hit, maxRange))
            {
                ProcessHit(hit, damage, direction, bouncesLeft);
                DrawBeam(startPos, hit.point);
            }
            else
            {
                DrawBeam(startPos, startPos + direction * maxRange);
            }
        }

        public void ProcessHit(RaycastHit hit, float damage, Vector3 direction, int bouncesLeft)
        {
            GameObject hitObject = hit.collider.gameObject;

            if (hitObject.TryGetComponent<GNPC>(out var npc))
            {
                npc.TakeDamage(damage);
                Log.Info($"Hit NPC {npc.name} for {damage} damage with Tau Cannon");
                CreateImpactEffect(hit.point, hit.normal);
                BloodSystem.SplashBlood(hit.point);
                // overcharged? then theres no npc anymore, just gibs
                if (wasLastAttackCharged && damage > npc.maxHealth)
                {
                    GibSystem.SpawnGibExplosion("GorillaGib", hit.point, 7, Random.Range(3, 4), 15, 10);
                    Destroy(npc.gameObject, 0.0001f);
                }
                return;
            }

            if (hitObject.TryGetComponent<Headcrab>(out var headcrab))
            {
                headcrab.TakeDamage(damage);
                Log.Info($"Hit Headcrab for {damage} damage with Tau Cannon");
                CreateImpactEffect(hit.point, hit.normal);
                return;
            }

            if (hitObject.TryGetComponent<Houndeye>(out var houndeye))
            {
                houndeye.TakeDamage(damage);
                Log.Info($"Hit Houndeye for {damage} damage with Tau Cannon");
                CreateImpactEffect(hit.point, hit.normal);
                return;
            }

            if (hitObject.TryGetComponent<Barnacle>(out var barnacle))
            {
                barnacle.TakeDamage(damage);
                Log.Info($"Hit Barnacle for {damage} damage with Tau Cannon");
                CreateImpactEffect(hit.point, hit.normal);
                return;
            }

            if (hitObject.TryGetComponent<ExplosiveObject>(out var explosive))
            {
                explosive.Explode();
                Log.Info("Hit Explosive Object with Tau Cannon");
                CreateExplosionEffect(hit.point, hit.normal);
                return;
            }

            Collider[] nearby = Physics.OverlapSphere(hit.point, 8f);
            for (int i = 0; i < nearby.Length; i++)
            {
                if (!nearby[i].TryGetComponent<GNPC>(out var npc2)) continue;

                Log.Info($"Performing mesh hit test on NPC {npc2.name}");

                SkinnedMeshRenderer[] meshes = npc2.GetComponentsInChildren<SkinnedMeshRenderer>();

                for (int m = 0; m < meshes.Length; m++)
                {
                    Bounds worldBounds = meshes[m].bounds;

                    // did the shot leave the map
                    bool hitConfirmed = false;
                    Ray ray = new Ray(shootPoint.position, shootPoint.forward);

                    // where does the ray cross the edge of the world
                    if (worldBounds.IntersectRay(ray, out float distanceToBounds))
                    {
                        if (distanceToBounds <= hit.distance)
                        {
                            hitConfirmed = true;
                            Log.Info($"Confirmed hit on NPC {npc2.name} via raycast-world bounds intersection");
                            npc2.TakeDamage(damage);
                            Vector3 intersectPoint = ray.GetPoint(distanceToBounds);
                            BloodSystem.SplashBlood(intersectPoint);
                        }
                    }

                    // never crossed the edge ??? ok make something up
                    if (!hitConfirmed)
                    {
                        Log.Info($"Hit on NPC {npc2.name} ignored, raycast outside world bounds");
                    }
                }
            }

            if (hitObject.TryGetComponent<ClassicGeneworm.GenewormEye>(out ClassicGeneworm.GenewormEye eye))
            {
                eye.TakeDamage(damage);
                Log.Info($"Hit Geneworm Eye for {damage} damage");
                return;
            }
            if (hitObject.TryGetComponent<ClassicGeneworm.GenewormOrb>(out ClassicGeneworm.GenewormOrb orbit))
            {
                orbit.TakeDamage(damage);
                Log.Info($"Hit Geneworm Orbit for {damage} damage");
                return;
            }
            if (hitObject.TryGetComponent<ClassicGeneworm>(out ClassicGeneworm geneworm))
            {
                return;
            }

            if (ShouldReflect(hit.collider))
            {
                Vector3 reflectedDir = Vector3.Reflect(direction, hit.normal);
                float reflectionFactor = Vector3.Dot(-hit.normal, direction);

                if (reflectionFactor >= Mathf.Cos(reflectionAngle * Mathf.Deg2Rad))
                {
                    float newDamage = damage * (1f - reflectionFactor * 0.5f);
                    Vector3 newStart = hit.point + reflectedDir * 0.1f;

                    CreateExplosionEffect(hit.point, hit.normal, damage * reflectionFactor * 0.1f);
                    FireBeam(newStart, reflectedDir, newDamage, bouncesLeft - 1);
                }
                else if (!isPrimaryFire && bouncesLeft > 0)
                {
                    TryPenetrate(hit, direction, damage, bouncesLeft);
                }
            }
            else
            {
                CreateImpactEffect(hit.point, hit.normal);
            }
        }

        public void TryPenetrate(RaycastHit hit, Vector3 direction, float damage, int bouncesLeft)
        {
            Vector3 entryPoint = hit.point;
            Vector3 checkStart = entryPoint + direction * 0.1f;

            if (Physics.Raycast(checkStart, direction, out RaycastHit exitHit, penetrationThickness))
            {
                float wallThickness = Vector3.Distance(entryPoint, exitHit.point);

                if (wallThickness < damage)
                {
                    float newDamage = damage - wallThickness;
                    Vector3 exitPoint = exitHit.point + direction * 0.1f;

                    CreateExplosionEffect(exitHit.point, -direction, wallThickness * 0.5f);
                    FireBeam(exitPoint, direction, newDamage, bouncesLeft - 1);
                }
            }
        }

        public bool ShouldReflect(Collider collider)
        {
            return true;
        }

        public void DrawBeam(Vector3 start, Vector3 end)
        {

        }

        public void DisableBeam()
        {
        }

        public void CreateImpactEffect(Vector3 position, Vector3 normal)
        {
            if (impactPrefab != null)
            {
                GameObject impact = Instantiate(impactPrefab, position, Quaternion.LookRotation(normal));
                Destroy(impact, 2f);
            }
        }

        public void CreateExplosionEffect(Vector3 position, Vector3 normal, float intensity = 1f)
        {
            if (explosionPrefab != null)
            {
                GameObject explosion = Instantiate(explosionPrefab, position, Quaternion.LookRotation(normal));
                explosion.transform.localScale *= intensity;
                Destroy(explosion, 3f);
            }
        }

        public void PlayAfterShock()
        {
            if (aftershockSounds != null && aftershockSounds.Length > 0)
            {
                int randomIndex = Random.Range(0, aftershockSounds.Length + 1);
                if (randomIndex < aftershockSounds.Length)
                {
                    audioSource.PlayOneShot(aftershockSounds[randomIndex], Random.Range(0.7f, 0.8f));
                }
            }
        }

        public void PlayRandomSound(AudioClip[] sounds)
        {
            if (audioSource != null && sounds != null && sounds.Length > 0)
            {
                AudioClip clip = sounds[Random.Range(0, sounds.Length)];
                audioSource.PlayOneShot(clip);
            }
        }

        public bool IsCharging() => isCharging;

        public float GetChargePercent() => isCharging ? Mathf.Clamp01((Time.time - chargeStartTime) / chargeTime) : 0f;
    }
}
