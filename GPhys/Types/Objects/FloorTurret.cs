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
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class FloorTurret : GNPC
    {
        public override bool CanBleed => false;
        public override string NpcClass => "Combine";
        public enum TurretState
        {
            Idle,
            Alert,
            FellOver,
            Dead
        }
        public TurretState currentState;
        public Animator animator;

        public Transform shootPoint;
        public ParticleSystem muzzleFlash;

        public bool hasTarget = false;
        public bool isShooting = false;
        public float shootCooldown = 0.045f;
        public float timeSinceLastShot = 0f;

        private bool isDeploying = false;
        private bool isRetracting = false;
        private bool canShoot = false;
        private float deployNoticeTime = 0f;
        private float deployStartTime = 0f;
        private float retractStartTime = 0f;
        private int retractPingCount = 0;
        private float lastPingTime = 0f;

        private const float DeployNoticeDelay = 0.01f;
        private const float DeployDuration = 0.5f;  
        private const float RetractPingInterval = 1.2f; 
        private const int RetractPingCountMax = 9;

        public bool isFallenDown = false;
        public bool fullyDeadButAlsoNotDead = false;
        public float fallenDownTime = 0f; // lasts 4 seconds before not doing anything ever (until someone picks it back up)

        public Transform currentTarget;

        public Vector3 targetDirection;

        public AudioClip deploySound;
        public AudioClip retractSound;
        public AudioClip alertSound;
        public AudioClip activeSound; // before starts shooting
        public AudioClip pingSound;
        public AudioClip[] shootSounds;
        public AudioSource audioSource;
        public AudioSource alarmSource;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        public float detectionRange = 60f;
        public float loseTargetRange = 70f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.3f;
        private Vector3 lastKnownTargetPosition;
        private Transform lastKnownTarget;
        private float lostTargetTime = -100f;
        private bool didLoseTarget = false;

        public ParticleLight light;

        protected override void Start()
        {
            currentHealth = int.MaxValue;
            base.Start();

            animator = GetComponentInChildren<Animator>();
            muzzleFlash = this.FindBone("Shoot").GetComponent<ParticleSystem>();
            shootPoint = muzzleFlash.transform;
            audioSource = GetComponent<AudioSource>();
            alarmSource = gameObject.AddComponent<AudioSource>();
            alarmSource.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
            alarmSource.clip = alertSound;
            // clone the rest
            alarmSource.minDistance = audioSource.minDistance;
            alarmSource.maxDistance = audioSource.maxDistance;
            alarmSource.spatialBlend = audioSource.spatialBlend;
            alarmSource.volume = audioSource.volume;
            alarmSource.loop = true;
            light = transform.FindBone("Light").AddComponent<ParticleLight>();
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            
        }

        protected override void HandleStateChange()
        {
            
        }
        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (GlobalGorillaTransform != null)
                sharedPotentialTargets.Add(GlobalGorillaTransform);

            if (Time.time - lastNPCCacheTime > npcCacheInterval)
            {
                cachedNPCs.Clear();
                var npcs = Plugin.EmulateFindGNPC();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead) continue;
                if (npc.NpcClass != "Combine")
                    sharedPotentialTargets.Add(npc.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime) return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance > detectionRange) continue;
                if (lastKnownTarget != null && target == lastKnownTarget && didLoseTarget && Time.time - lostTargetTime < 25f)
                    continue;
                if (CanSeeTarget(target) && distance < closestDistance)
                {
                    closestDistance = distance;
                    bestTarget = target;
                }
            }

            if (bestTarget != null)
            {
                if (currentTarget != bestTarget)
                {
                    currentTarget = bestTarget;
                    lastKnownTargetPosition = bestTarget.position;
                }
                lastKnownTargetPosition = bestTarget.position;
            }
            else if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance > loseTargetRange)
                {
                    lastKnownTarget = currentTarget;
                    currentTarget = null;
                    lostTargetTime = Time.time;
                    didLoseTarget = true;
                }
            }
        }

        private bool CanSeeTarget(Transform target)
        {
            bool canSeeTargetRay = false;
            bool canSeeTargetDot = false;
            if (target != null)
            {
                canSeeTargetDot = Vector3.Dot((target.position - shootPoint.position).normalized, transform.forward) > 0.15f; // only consider targets in a cone in front of the turret
                if (canSeeTargetDot)
                {
                    if (TraceLine(shootPoint.position, target.position, out RaycastHit info, groundLayer))
                    {
                        Debug.Log($"Raycast hit: {info.transform?.name}");
                        if (info.transform.root == target.root)
                        {
                            canSeeTargetRay = true;
                        }
                    }
                    else
                    {
                        canSeeTargetRay = true;
                        Debug.Log("Raycast did not hit anything.");
                    }
                }
            }

            return canSeeTargetRay && canSeeTargetDot;
        }

        protected override void OnDie()
        {
            Debug.Log("Turret has 'died' somehow.");
        }
        public override void Gib()
        {
            // we dont gib because we're cool
        }

        public void StartAlarm()
        {
            if (!alarmSource.isPlaying)
            {
                alarmSource.Play();
            }
        }

        public void StopAlarm()
        {
            if (alarmSource.isPlaying)
            {
                alarmSource.Stop();
            }
        }

        public void OnGUI()
        {
            return;
            if (GUILayout.Button("Shoot"))
            {
                Shoot(targetDirection);
            }
            if (GUILayout.Button("Set Traget Transform"))
            {
                currentTarget = GlobalGorillaTransform;
            }
            hasTarget = GUILayout.Toggle(hasTarget, "Has Target");
            isShooting = GUILayout.Toggle(isShooting, "Is Shooting");
            targetDirection.x = GUILayout.HorizontalSlider(targetDirection.x, -1f, 1f);
            targetDirection.y = GUILayout.HorizontalSlider(targetDirection.y, -1f, 1f);
            targetDirection.z = GUILayout.HorizontalSlider(targetDirection.z, -1f, 1f);
            GUILayout.Label($"Target Direction: {targetDirection}");
            GUILayout.Label($"Current State: {currentState}");

            if(GUILayout.Button("Set Target To Player"))
            {
                Transform target = GlobalGorillaTransform;
                if (target != null)
                {
                    targetDirection = (target.position - shootPoint.position).normalized;
                }
            }
        }

        public void PlaySound(AudioClip clip)
        {
            if (clip == null || audioSource == null)
            {
                return;
            }

            audioSource.PlayOneShot(clip);
        }

        public void PlayRandomShootSound()
        {
            if (shootSounds == null || shootSounds.Length == 0 || audioSource == null)
            {
                return;
            }
            AudioClip clip = shootSounds[UnityEngine.Random.Range(0, shootSounds.Length)];
            audioSource.PlayOneShot(clip);
        }

        private float smoothedUp = 0f;
        private float smoothedRight = 0f;
        public float aimSmoothingSpeed = 8f;
        public bool didPlayActiveSound = false;
        public bool didPlayDeploySound = false;

        public void Update()
        {
            // update animations
            if (animator != null)
            {
                animator.SetBool("Alerted", hasTarget);
                animator.SetBool("Shooting", isShooting && canShoot);

                // animator parameters for aiming direction, Up and Right, -1 is Down and Left, 0 is Centre for both, 1 is Up And Right
                float Up = Vector3.Dot(targetDirection, transform.up);
                float Right = Vector3.Dot(targetDirection, -transform.right);

                // Smoothing
                smoothedUp = Mathf.Lerp(smoothedUp, Up, Time.deltaTime * aimSmoothingSpeed);
                smoothedRight = Mathf.Lerp(smoothedRight, Right, Time.deltaTime * aimSmoothingSpeed);

                animator.SetFloat("Up", smoothedUp);
                animator.SetFloat("Right", smoothedRight);
            }

            UpdateGlobalTargetCache();
            UpdateTargetDetection();

            // if we arent upright set this to true (dot product)
            isFallenDown = Vector3.Dot(transform.up, Vector3.up) < 0.5f; // if the turret is tilted more than ~60 degrees from upright, consider it fallen down

            if (isFallenDown)
            {
                if (!fullyDeadButAlsoNotDead && fallenDownTime == 0f)
                {
                    fallenDownTime = Time.time;
                }

                if (fullyDeadButAlsoNotDead)
                {
                    return;
                }

                if (Time.time - fallenDownTime >= 4f)
                {
                    fullyDeadButAlsoNotDead = true;
                    StopAlarm();
                    light.FlashColourThenFadeToColour(light.color, Color.clear, 0f, 0.2f);
                }
                else
                {
                    // ping pong up down left rightreally fast left and right and spam shoot everywhere
                    float ping = Mathf.PingPong(Time.time * 9f, 2f) - 1f; // -1 to 1
                    targetDirection = Quaternion.Euler(0f, ping * 180f, 0f) * transform.forward;
                    timeSinceLastShot += Time.deltaTime;
                    if (timeSinceLastShot >= shootCooldown)
                    {
                        Shoot(shootPoint.forward);
                        timeSinceLastShot = 0f;
                    }
                    StartAlarm();
                    light.SetColourAndIntensity(Color.red, 1.5f);
                }
                return; 
            }
            else
            {
                if (fullyDeadButAlsoNotDead)
                {
                    fullyDeadButAlsoNotDead = false;
                    fallenDownTime = 0f;
                }
            }

            // raycast + dot product
            bool canSeeTargetRay = false;
            bool canSeeTargetDot = false;
            if (currentTarget != null)
            {
                canSeeTargetDot = Vector3.Dot((currentTarget.position - shootPoint.position).normalized, transform.forward) > 0.15f; // only consider targets in a cone in front of the turret
                if (canSeeTargetDot)
                {
                    if (TraceLine(shootPoint.position, currentTarget.position, out RaycastHit info, groundLayer))
                    {
                        Debug.Log($"Raycast hit: {info.transform?.name}");
                        if (info.transform.root == currentTarget.root)
                        {
                            canSeeTargetRay = true;
                        }
                    }
                    else
                    {
                        canSeeTargetRay = true;
                        Debug.Log("Raycast did not hit anything.");
                    }
                }
            }
            Debug.Log($"Can See Target Ray: {canSeeTargetRay}, Can See Target Dot: {canSeeTargetDot}");
            bool targetNow = currentTarget != null && canSeeTargetDot && canSeeTargetRay; // only consider target if we can see it with both raycast and dot product checks
            if (targetNow)
            {
                if (!isDeploying && !hasTarget)
                {
                    isDeploying = true;
                    deployNoticeTime = Time.time;
                    canShoot = false;
                    // Play deploy sound immediately
                    PlaySound(deploySound);
                    didPlayDeploySound = true;
                    didPlayActiveSound = false; // reset for next cycle
                }

                // wait for notice delay
                if (isDeploying && !hasTarget && Time.time - deployNoticeTime >= DeployNoticeDelay)
                {
                    hasTarget = true; // triggers deploy animation
                    deployStartTime = Time.time;
                    StartAlarm();
                    // delayed action to stop alarm once the stufff is done (when it can shoot)
                    this.DelayedAction(alarmSource.clip.length * 2, () => StopAlarm());
                    if (light != null)
                    {
                        light.SetColourAndIntensity(Color.red, 1.5f);
                    }
                }

                // play active sound after deploy duration
                if (hasTarget && isDeploying && !didPlayActiveSound && Time.time - deployStartTime >= DeployDuration)
                {
                    PlaySound(activeSound);
                    didPlayActiveSound = true;
                }

                // Wait for deploy animation to finish before shooting
                if (hasTarget && !canShoot && Time.time - deployStartTime >= DeployDuration + alarmSource.clip.length * 2)
                {
                    canShoot = true;
                }
                isShooting = canShoot; // start shooting as soon as we can shoot

                // reset retract vars
                isRetracting = false;
                retractPingCount = 0;
                lastPingTime = 0f;
            }
            else
            {
                // if "little gay turret~, mghhh ;3" just lost target, start retract sequence
                if (!isRetracting && hasTarget)
                {
                    isRetracting = true;
                    retractStartTime = Time.time;
                    retractPingCount = 0;
                    lastPingTime = Time.time;
                    canShoot = false;
                }

                isShooting = false;

                // handle retract pings
                if (isRetracting && hasTarget)
                {
                    if (Time.time - lastPingTime >= RetractPingInterval)
                    {
                        retractPingCount++;
                        lastPingTime = Time.time;
                        if (light != null)
                        {
                            light.FlashColourThenFadeToColour(Color.red, Color.clear, 0f, 0.2f);
                        }
                        PlaySound(pingSound);
                    }

                    if (retractPingCount >= RetractPingCountMax)
                    {
                        hasTarget = false; // triggers retract animation
                        currentTarget = null;
                        isRetracting = false;
                        isDeploying = false;
                        canShoot = false;
                        PlaySound(retractSound);
                    }
                }

                // if not deploying or retracting, ensure canShoot is false
                if (!isRetracting && !isDeploying)
                {
                    canShoot = false;
                }
            }

            // only allow shooting if canShoot is true
            if (isShooting && canShoot && currentTarget != null)
            {
                timeSinceLastShot += Time.deltaTime;
                if (timeSinceLastShot >= shootCooldown)
                {
                    Shoot(targetDirection);
                    timeSinceLastShot = 0f;
                }
            }

            // aim at target if possible
            if (hasTarget && currentTarget != null && canShoot)
            {
                targetDirection = (currentTarget.position - shootPoint.position).normalized;
            }
            else if(currentTarget != null)
            {
                // ping pong
                float ping = Mathf.PingPong(Time.time * 1.5f, 2f) - 1f; // -1 to 1
                targetDirection = Quaternion.Euler(0f, ping * 30f, 0f) * transform.forward; 
            }
        }

        public void Shoot(Vector3 direction)
        {
            if (muzzleFlash != null)
            {
                muzzleFlash.Play();
            }
            ShootLibrary.Instance.FireShot(BulletType.Turret, 
                shootPoint.position,
                shootPoint.position + direction * 7f, 
                transform, 
                (v, q, e) => { Debug.Log("hit"); }, // so doesnt freakout
                0.4f, new List<Transform>() { transform, transform.GetChild(0).GetChild(0), transform.GetChild(0).GetChild(1) }
            );
            PlayRandomShootSound();
        }

        protected override void Think()
        {
            switch(currentState)
            {
                case TurretState.Idle:
                    // idle behavior
                    break;
                case TurretState.Alert:
                    // alert behavior
                    break;
                case TurretState.FellOver:
                    // fell over behavior
                    break;
                case TurretState.Dead:
                    // dead behavior
                    break;
            }
        }
    }
}
