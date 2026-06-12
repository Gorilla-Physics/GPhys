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

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GPhys.Types.Objects;
using GPhys.Abstracts;

namespace GPhys.Types
{
    [System.Flags]
    public enum HeadcrabCanisterFlags
    {
        NoImpactSound = 1,
        NoLaunchSound = 2,
        StartImpacted = 4096,
        LandAtInitialPosition = 8192,
        WaitForInputToOpen = 16384,
        WaitForInputToSpawnHeadcrabs = 32768,
        NoSmoke = 65536,
        NoShake = 131072,
        RemoveOnImpact = 262144,
        NoImpactEffects = 524288
    }

    public class HeadcrabCanister : MonoBehaviour
    {
        public static AudioClip launchSound;
        public static AudioClip impactSound;
        public static AudioClip explosionSound;
        public static AudioClip incomingSound;
        public static AudioClip openSound;
        public static AudioClip afterLandingSound;

        public static GameObject explosionEffectPrefab;
        public static GameObject smokeEffectPrefab;
        public static GameObject trailEffectPrefab;

        public HeadcrabType headcrabType = HeadcrabType.Normal;
        public int headcrabCount = 4;
        public float damageRadius = 10f;
        public float damage = 50f;
        public float smokeLifetime = 30f;
        public HeadcrabCanisterFlags canisterFlags = HeadcrabCanisterFlags.NoImpactSound;

        public Transform launchPosition;
        public Vector3 impactPosition;
        public float flightSpeed = 50f;
        public float flightTime = 5f;

        public GameObject intactModel;
        public GameObject brokenModel;

        private bool hasLanded = false;
        private bool hasDetonated = false;
        private bool hasLaunched = false;
        private bool hasOpened = false;
        private bool incomingSoundStarted = false;

        private AudioSource audioSource;
        private Collider canisterCollider;

        private GameObject currentTrailEffect;
        private GameObject currentSmokeEffect;

        private float launchTime;
        private Vector3 launchPos;
        private Vector3 targetPos;
        private AnimationCurve flightCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        public event System.Action OnLaunched;
        public event System.Action OnImpacted;
        public event System.Action OnOpened;

        private static List<HeadcrabCanister> activeCanisters = new List<HeadcrabCanister>();

        public bool didInit = false;

        public static void InitializeCanisterResources(
            AudioClip launch = null,
            AudioClip impact = null,
            AudioClip explosion = null,
            AudioClip incoming = null,
            AudioClip open = null,
            AudioClip afterLanding = null,
            GameObject explosionEffect = null,
            GameObject smokeEffect = null,
            GameObject trailEffect = null)
        {
            if (launch != null) launchSound = launch;
            if (impact != null) impactSound = impact;
            if (explosion != null) explosionSound = explosion;
            if (incoming != null) incomingSound = incoming;
            if (open != null) openSound = open;
            if (afterLanding != null) afterLandingSound = afterLanding;
            if (explosionEffect != null) explosionEffectPrefab = explosionEffect;
            if (smokeEffect != null) smokeEffectPrefab = smokeEffect;
            if (trailEffect != null) trailEffectPrefab = trailEffect;

            Debug.Log("HeadcrabCanister static resources initialized");
        }

        void Awake()
        {
            InitializeCanister();
        }

        void OnEnable()
        {
            activeCanisters.Add(this);
        }

        void OnDisable()
        {
            activeCanisters.Remove(this);
        }

        public void InitializeCanister()
        {
            if (didInit) return;

            if(this.gameObject.GetComponent<Rigidbody>() != null)
            {
                GameObject.Destroy(this.gameObject.GetComponent<Rigidbody>());
            }

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

            canisterCollider = GetComponent<Collider>();

            intactModel = this.FindBone("NonExploded").gameObject;
            brokenModel = this.FindBone("Exploded").gameObject;

            if (HasFlag(HeadcrabCanisterFlags.StartImpacted))
            {
                SetupLandedState();
            }
            else
            {
                SetupPreLaunchState();
            }
            didInit = true;
        }

        private void SetupPreLaunchState()
        {
            canisterCollider.enabled = false;

            if (intactModel != null) intactModel.SetActive(true);
            if (brokenModel != null) brokenModel.SetActive(false);
        }

        private void SetupLandedState()
        {
            hasLanded = true;
            hasDetonated = true;
            hasLaunched = true;

            if (intactModel != null) intactModel.SetActive(false);
            if (brokenModel != null) brokenModel.SetActive(true);

            transform.position = impactPosition;

            StartCoroutine(DelayedOpen());
        }

        public void LaunchCanister()
        {
            if (hasLaunched) return;

            hasLaunched = true;
            launchTime = Time.time;

            if (launchPosition != null)
            {
                launchPos = launchPosition.position;
            }
            else
            {
                launchPos = transform.position + Vector3.up * 1000f;
            }

            targetPos = impactPosition;
            if (targetPos == Vector3.zero)
            {
                targetPos = transform.position;
            }

            if (!HasFlag(HeadcrabCanisterFlags.NoLaunchSound) && launchSound != null)
            {
                audioSource.PlayOneShot(launchSound);
            }

            CreateTrailEffect();

            transform.position = launchPos;
            StartCoroutine(FlightCoroutine());

            OnLaunched?.Invoke();
        }

        public void OpenCanister()
        {
            if (!hasLanded || hasOpened) return;

            StartCoroutine(OpenCanisterCoroutine());
        }

        public void SpawnHeadcrabs()
        {
            if (!hasLanded || !hasOpened) return;

            StartCoroutine(SpawnHeadcrabsCoroutine());
        }

        public Quaternion goalRotation;

        private IEnumerator FlightCoroutine()
        {
            float startTime = Time.time;
            Vector3 startPos = launchPos;
            Vector3 endPos = targetPos;


            Vector3 midPoint = (startPos + endPos) * 0.5f;
            midPoint.y = Mathf.Max(startPos.y, endPos.y) + 200f;

            while (Time.time - startTime < flightTime)
            {
                float progress = (Time.time - startTime) / flightTime;

                Vector3 currentPos = CalculateBezierPoint(progress, startPos, midPoint, endPos);
                transform.position = currentPos;

                if (progress > 0.01f)
                {
                    Vector3 lastPos = CalculateBezierPoint(progress - 0.01f, startPos, midPoint, endPos);
                    Vector3 direction = (currentPos - lastPos).normalized;
                    if (direction != Vector3.zero)
                    {
                        //transform.rotation = Quaternion.LookRotation(direction);
                        // the forward is X+ axis, so account for that
                        transform.rotation = Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(0, 90f, 0);
                        goalRotation = Quaternion.LookRotation(direction, Vector3.up);
                    }
                }

                if (Vector3.Distance(currentPos, endPos) < 3f && !hasDetonated)
                {
                    break;
                }

                if (!incomingSoundStarted && Vector3.Distance(currentPos, endPos) < 500f)
                {
                    if (!HasFlag(HeadcrabCanisterFlags.NoImpactSound) && incomingSound != null)
                    {
                        audioSource.PlayOneShot(incomingSound);
                    }
                    incomingSoundStarted = true;
                }

                yield return null;
            }


            transform.position = endPos;
            ImpactCanister();
        }

        public void FixedUpdate()
        {
            if(hasLanded || hasDetonated) return;
            if (!hasLaunched) return;

            transform.rotation = goalRotation * Quaternion.Euler(0, 90f, 0);
        }

        private Vector3 CalculateBezierPoint(float t, Vector3 p0, Vector3 p1, Vector3 p2)
        {
            float u = 1 - t;
            float tt = t * t;
            float uu = u * u;

            Vector3 p = uu * p0;
            p += 2 * u * t * p1;
            p += tt * p2;

            return p;
        }

        private void ImpactCanister()
        {
            if (hasDetonated) return;

            hasDetonated = true;

            if (incomingSoundStarted)
            {
                audioSource.Stop();
            }

            if (!HasFlag(HeadcrabCanisterFlags.NoImpactSound) && impactSound != null)
            {
                audioSource.PlayOneShot(impactSound);
            }

            if (!HasFlag(HeadcrabCanisterFlags.NoImpactEffects))
            {
                CreateExplosionEffect();
            }

            if (!HasFlag(HeadcrabCanisterFlags.NoShake))
            {
            }

            DealAreaDamage();

            LandCanister();

            OnImpacted?.Invoke();
        }

        private void LandCanister()
        {
            hasLanded = true;

            if (intactModel != null) intactModel.SetActive(false);
            if (brokenModel != null) brokenModel.SetActive(true);

            canisterCollider.enabled = false;
            transform.position = impactPosition;

            if (currentTrailEffect != null)
            {
                Destroy(currentTrailEffect, 2f);
                currentTrailEffect = null;
            }

            if (!HasFlag(HeadcrabCanisterFlags.NoSmoke))
            {
                CreateSmokeEffect();
            }

            if (afterLandingSound != null)
            {
                audioSource.clip = afterLandingSound;
                audioSource.loop = true;
                audioSource.Play();
            }

            if (!HasFlag(HeadcrabCanisterFlags.WaitForInputToOpen))
            {
                StartCoroutine(DelayedOpen());
            }
        }

        private IEnumerator DelayedOpen()
        {
            yield return new WaitForSeconds(2f);
            OpenCanister();
        }

        private IEnumerator OpenCanisterCoroutine()
        {
            if (hasOpened) yield break;

            hasOpened = true;

            if (openSound != null)
            {
                audioSource.PlayOneShot(openSound);
            }

            Animator animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animator.Play("headcrabcannister01b_qc_skeleton_headcrabcannister01b_qc_skeleton");
                yield return new WaitForSeconds(1f);
            }

            OnOpened?.Invoke();

            if (!HasFlag(HeadcrabCanisterFlags.WaitForInputToSpawnHeadcrabs))
            {
                yield return new WaitForSeconds(1f);
                SpawnHeadcrabs();
            }
        }

        private IEnumerator SpawnHeadcrabsCoroutine()
        {
            int remainingHeadcrabs = headcrabCount;

            while (remainingHeadcrabs > 0)
            {
                SpawnSingleHeadcrab();
                remainingHeadcrabs--;

                if (remainingHeadcrabs > 0)
                {
                    yield return new WaitForSeconds(UnityEngine.Random.Range(0.5f, 2f));
                }
            }
        }

        private void SpawnSingleHeadcrab()
        {
            Transform spawnPoint = transform.Find("headcrabPoint");
            if (spawnPoint == null) spawnPoint = transform;

            GPhys.Plugin.Instance.SpawnHeadcrab(spawnPoint.position, spawnPoint.rotation, headcrabType, true);
        }

        private GameObject GetHeadcrabPrefab()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast:
                    return GPhys.Plugin.Instance.HeadcrabPrefab;
                case HeadcrabType.Poison:
                    return GPhys.Plugin.Instance.HeadcrabPoisionPrefab;
                case HeadcrabType.Baby:
                    return GPhys.Plugin.Instance.HeadcrabBabyPrefab;
                default:
                    return GPhys.Plugin.Instance.HeadcrabSlowPrefab;
            }
        }

        private void CreateTrailEffect()
        {
            if (trailEffectPrefab != null)
            {
                currentTrailEffect = Instantiate(trailEffectPrefab, transform.position, Quaternion.identity);
                currentTrailEffect.transform.SetParent(transform);
            }
        }

        private void CreateSmokeEffect()
        {
            if (smokeEffectPrefab != null)
            {
                currentSmokeEffect = Instantiate(smokeEffectPrefab, transform.position, Quaternion.identity);
                currentSmokeEffect.transform.SetParent(transform);

                if (smokeLifetime > 0)
                {
                    Destroy(currentSmokeEffect, smokeLifetime);
                }
            }
        }

        private void CreateExplosionEffect()
        {
            if (explosionEffectPrefab != null)
            {
                Instantiate(explosionEffectPrefab, transform.position, Quaternion.identity);
            }

            if (explosionSound != null)
            {
                audioSource.PlayOneShot(explosionSound);
            }
        }

        private void DealAreaDamage()
        {
            if (damage <= 0 || damageRadius <= 0) return;

            Collider[] colliders = Physics.OverlapSphere(transform.position, damageRadius);

            foreach (Collider collider in colliders)
            {
                if (collider == canisterCollider) continue;

                float distance = Vector3.Distance(transform.position, collider.transform.position);
                float damageScale = 1f - (distance / damageRadius);
                float actualDamage = damage * damageScale;

                var gnpc = collider.GetComponent<GNPC>();
                if (gnpc != null)
                {
                    gnpc.TakeDamage(actualDamage, "Exploded");
                }
            }
        }

        private bool HasFlag(HeadcrabCanisterFlags flag)
        {
            return (canisterFlags & flag) == flag;
        }

        public void StopSmoke()
        {
            if (currentSmokeEffect != null)
            {
                Destroy(currentSmokeEffect);
                currentSmokeEffect = null;
            }
        }

        public static List<HeadcrabCanister> GetActiveCanisters()
        {
            return new List<HeadcrabCanister>(activeCanisters);
        }

        void OnDestroy()
        {
            if (currentTrailEffect != null) Destroy(currentTrailEffect);
            if (currentSmokeEffect != null) Destroy(currentSmokeEffect);
        }
    }
}
