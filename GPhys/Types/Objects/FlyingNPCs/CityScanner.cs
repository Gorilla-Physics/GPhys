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
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using static GPhys.Types.Objects.Strider;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class CityScanner : GNPC
    {
        public enum ScannerType
        {
            CityScanner,
            ShieldScanner,
        }
        public ScannerType Type = ScannerType.CityScanner;

        public enum State
        {
            Idle,
            Patrol,
            Hunt,
            CarryingMine,
            Dead
        }
        private State currentState = State.Idle;

        public Rigidbody rb;
        public Animator animator;
        private const float SourceToUnity = 0.0254f;
        private float currentBankAngle = 0f;
        private const float maxBankAngle = 10f;
        private const float bankSmoothing = 4f;

        public Vector3 targetPosition;
        public Transform currentTarget;

        public Transform lookAtRotation;

        private Vector3 noiseSeed;
        private float noiseTime;

        public float turnSpeed = 1.8f;
        public bool isAlerted = false;
        public bool tryingToPhoto = false;

        public float lastTimeSixSeven = 0f;

        public ParticleSystem effect;

        public Camera ScannerCamera;

        #region shield scanner stuff

        public bool isMouthOpen = false;
        public float lastLookAroundTime = 0f;
        public float randomLAT;
        #endregion

        public const float SCANNER_SPOTLIGHT_FLY_HEIGHT = 72;
        public const float SCANNER_NOSPOTLIGHT_FLY_HEIGHT = 72;

        public override bool CanBleed => false;
        public override string NpcClass => "Combine";

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        public float detectionRange = 120f;
        public float loseTargetRange = 120f;
        private Vector3 lastKnownTargetPosition;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;
        public float lastStateChangeTime;
        private const float patrolTargetSwitchDistance = 8f;
        private Vector3 currentPatrolTarget;
        private bool hasPatrolTarget = false;
        public Vector3 patrolPos;

        public AudioClip flyLoop;
        public AudioClip flyLoopHasTarget;
        public AudioSource loopSource;
        public int flyLoopType = 0; // 0 = no target, 1 = has target

        public Transform carryMine;
        private CombineMine carriedMine;
        private bool isDivingWithMine = false;
        private Vector3 diveTargetPosition;

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 40f;
            base.Start();

            int seed = GetInstanceID() ^ DateTime.Now.Millisecond;
            UnityEngine.Random.InitState(seed);
            noiseSeed = new Vector3(UnityEngine.Random.value * 1000f, UnityEngine.Random.value * 1000f, UnityEngine.Random.value * 1000f);
            noiseTime = UnityEngine.Random.value * 1000f;

            lookAtRotation = this.transform.FindBone("LookAtDir");
            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            flyLoop = PrecacheAsset<AudioClip>("cbot_fly_loop");
            flyLoopHasTarget = PrecacheAsset<AudioClip>("scanner_scan_loop1");
            loopSource = gameObject.transform.GetChild(0).AddComponent<AudioSource>();
            loopSource.spatialBlend = 1f;
            loopSource.maxDistance = 30f;
            SetFlyLoopType(0);

            rb = GetComponent<Rigidbody>();
            rb.linearDamping = 1.5f;
            rb.mass = 12;
            animator = GetComponentInChildren<Animator>();
            ScannerCamera = GetComponentInChildren<Camera>();
            effect = transform.FindBone("vfx_MuzzleFlash_02").GetComponent<ParticleSystem>();

            if (Type == ScannerType.ShieldScanner)
            {
                carryMine = transform.FindBone("HoldMine");
                if (carryMine == null)
                {
                    Debug.LogError("carryMine is null in SpawnAndAttachMine!");
                    return;
                }
                if (Random.Range(0, 5) < 1) // 20% chance to spawn with a mine
                {
                    SpawnAndAttachMine();
                    animator.SetBool("IsOpen", true);
                    animator.Play("OpenHover");
                }
            }
        }

        public void SetFlyLoopType(int type)
        {
            if (flyLoopType == type) return;
            flyLoopType = type;
            switch (flyLoopType)
            {
                case 0:
                    loopSource.clip = flyLoop;
                    break;
                case 1:
                    loopSource.clip = flyLoopHasTarget;
                    break;
            }
            loopSource.loop = true;
            loopSource.Play();
        }
        public void SpawnAndAttachMine()
        {
            if (carriedMine != null) return;
            if (carryMine == null)
            {
                Debug.LogError("carryMine is null in SpawnAndAttachMine!");
                return;
            }
            if (Plugin.Instance == null)
            {
                Debug.LogError("Plugin.Instance is null in SpawnAndAttachMine!");
                return;
            }
            var mineObj = Plugin.Instance.SpawnHopperMine(carryMine.position, carryMine.rotation);
            if (mineObj == null)
            {
                Debug.LogError("SpawnHopperMine returned null in SpawnAndAttachMine!");
                return;
            }
            CombineMine mine = mineObj as CombineMine;
            if (mine == null)
            {
                Debug.LogError("SpawnHopperMine did not return a CombineMine in SpawnAndAttachMine!");
                return;
            }
            mine.transform.SetParent(carryMine, true);
            mine.transform.localPosition = Vector3.zero;
            mine.transform.localRotation = Quaternion.identity;
            mine.currentState = CombineMine.State.Carried;
            mine.GetComponent<Rigidbody>().isKinematic = true;
            carriedMine = mine;
        }

        private void AddNoiseToVelocity(float deltaTime)
        {
            if (rb == null) return;

            noiseTime += deltaTime;

            float noiseScale = 0.08f;
            float noiseSpeed = 0.8f;

            Vector3 noiseVec = new Vector3(
                Mathf.PerlinNoise(noiseSeed.x, noiseTime * noiseSpeed) - 0.5f,
                Mathf.PerlinNoise(noiseSeed.y, noiseTime * noiseSpeed) - 0.5f,
                Mathf.PerlinNoise(noiseSeed.z, noiseTime * noiseSpeed) - 0.5f
            ) * 2f * noiseScale;

            rb.velocity += noiseVec;
        }

        public void AnimationUpdate()
        {
            // set floats MoveX (left right) and MoveZ (up down) to velocity
            if (rb == null) return;
            if (Type != ScannerType.CityScanner)
            {
                if (isMouthOpen)
                {
                    animator.SetBool("isOpen", true);
                    animator.CrossFade("OpenUp", 0.2f);
                }
                else if (animator.GetBool("isOpen"))
                {
                    animator.SetBool("isOpen", false);
                    animator.CrossFade("CloseUp", 0.2f);
                }

                // randomly run "LookFor" trigger every 2-10 seconds
                if (Time.time - lastLookAroundTime > randomLAT)
                {
                    animator.SetTrigger("LookFor");
                    lastLookAroundTime = Time.time;
                    randomLAT = UnityEngine.Random.Range(2f, 10f);
                }
                return;
            }
            Vector3 localVelocity = transform.InverseTransformDirection(rb.velocity);
            animator.SetFloat("MoveX", localVelocity.x);
            animator.SetFloat("MoveZ", localVelocity.z);
            animator.SetBool("Alert", isAlerted);
        }

        /* float CNPC_CScanner::MinGroundDist( void )
{
	if ( m_nFlyMode == SCANNER_FLY_SPOT && !GetHintNode() )
	{
		return SCANNER_SPOTLIGHT_FLY_HEIGHT;
	}

	return SCANNER_NOSPOTLIGHT_FLY_HEIGHT;
}
        */

        public float MinGroundDist()
        {
            return SCANNER_NOSPOTLIGHT_FLY_HEIGHT;
        }
        public void TakePhoto(Transform target) => StartCoroutine(PhotoIE(target));

        private void SnapPhoto(Transform target)
        {
            // dont photo if we have a mine
            if (carriedMine != null && carriedMine.currentState == CombineMine.State.Carried)
            {
                Debug.Log("Cannot take photo while carrying a mine!");
                return;
            }

            Debug.Log("Snap! CityScanner took a photo at " + Time.time);
            if (Type == ScannerType.ShieldScanner)
            {
                this.EmitSound("scanner_photo1");
                // do shield scanner stuff
                Strider.ForceAllStridersToNoticeTarget(target);
                if (currentTarget.root == GlobalGorillaTransform.root)
                {
                    GlobalEffects.ScreenEffects.Instance.FlashScreen(7f, Color.white);
                }
                effect.Play();
            }
            else
            {
                StartCoroutine(SnapPhotoIE(target));
            }
        }

        public IEnumerator SnapPhotoIE(Transform target)
        {
            if (ScannerCamera == null)
            {
                Debug.LogError("ScannerCamera is null in SnapPhotoIE!");
                yield break;
            }
            if (effect == null)
            {
                Debug.LogError("effect is null in SnapPhotoIE!");
                yield break;
            }
            if (currentTarget == null)
            {
                Debug.LogWarning("currentTarget is null in SnapPhotoIE!");
            }
            if (GorillaTagger.Instance == null)
            {
                Debug.LogWarning("GorillaTagger.Instance is null in SnapPhotoIE!");
            }

            ScannerCamera.enabled = true;
            // make sure we are the least important camera
            ScannerCamera.depth = -1000;
            ScannerCamera.targetTexture = new RenderTexture(256, 256, 16);
            ScannerCamera.transform.LookAt(target);

            bool isGP = false;
            if (currentTarget != null && GorillaTagger.Instance != null)
            {
                isGP = mindControl ? false : currentTarget.transform.root == GorillaTagger.Instance.transform.root;
            }
            bool canSeeName = false;
            if (isGP && GorillaTagger.Instance != null && GorillaTagger.Instance.bodyCollider != null)
            {
                canSeeName = Vector3.Dot(transform.forward, -GorillaTagger.Instance.bodyCollider.transform.forward) > 0.5f;
            }

            string visibleName = string.Empty;
            if (canSeeName && GorillaTagger.Instance != null && GorillaTagger.Instance.offlineVRRig != null)
            {
                visibleName = TextVisibilityUtil.GetVisibleText(ScannerCamera, GorillaTagger.Instance.offlineVRRig.playerText1);
            }

            Task photoTask = Plugin.TakePhotoAsync(
                ScannerCamera,
                BepInEx.Paths.BepInExRootPath + "/Photos/CityScannerPhoto_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png",
                true,
                visibleName
            );

            yield return new WaitUntil(() => photoTask.IsCompleted);
            ScannerCamera.enabled = false;
            if (currentTarget.root == GlobalGorillaTransform.root)
            {
                if (GlobalEffects.ScreenEffects.Instance != null)
                    GlobalEffects.ScreenEffects.Instance.FlashScreen(2f, Color.white);
            }
            effect.Play();
            this.EmitSound("scanner_photo1");
        }


        public IEnumerator PhotoIE(Transform target)
        {
            isAlerted = false;
            tryingToPhoto = true;
            animator.SetBool("Flare", true);
            yield return new WaitForSeconds(1f);
            SnapPhoto(target);
            isAlerted = true;
            yield return new WaitForSeconds(1.7f);
            animator.SetBool("Flare", false);
            tryingToPhoto = false;
        }

        public void OnGUI()
        {
            return;

            // go to GlobalGorillaTransform
            if (ScannerCamera == null) return;
            if (GUI.Button(new Rect(10, 10, 150, 30), "Take Photo"))
            {
                TakePhoto(GlobalGorillaTransform);
            }
            if (GUI.Button(new Rect(10, 50, 150, 30), "Set Target"))
            {
                SetTarget(GlobalGorillaTransform);
            }
            if (GUI.Button(new Rect(10, 90, 150, 30), "Clear Target"))
            {
                SetTarget(null);
            }
            if (GUI.Button(new Rect(10, 130, 150, 30), "Go To Target"))
            {
                if (currentTarget != null)
                {
                    targetPosition = currentTarget.position;
                }
            }
        }

        public void SetTarget(Transform target)
        {
            if (target == null)
            {
                currentTarget = null;
                return;
            }
            lastTimeSixSeven = Time.time;
            currentTarget = target;
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Idle:
                    Debug.Log("[CityScanner] State changed to Idle");
                    break;
                case State.Patrol:
                    Debug.Log("[CityScanner] State changed to Patrol");
                    break;
                case State.Hunt:
                    Debug.Log("[CityScanner] State changed to Hunt");
                    break;
            }
        }

        protected override void OnDie()
        {
            Debug.Log("[CityScanner] Died");
            rb.useGravity = true;
            this.FindBone("Falling").GetComponent<ParticleSystem>().Play();
            this.EmitSound("scanner_siren2");
            ChangeState(State.Dead);
        }

        protected override void Think()
        {
            if (isDead) return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            currentState = newState;
            lastStateChangeTime = Time.time;
            HandleStateChange();
        }

        private void UpdateState()
        {
            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Hunt;
                    else if (timeSinceStateChange > 3f)
                        newState = State.Patrol;
                    break;
                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Hunt;
                    break;
                case State.Hunt:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private float nextPatrolPathAttemptTime = 0f;
        private const float patrolPathRetryDelay = 2f;

        private void PatrolUpdate(float deltaTime)
        {
            if (!hasPatrolTarget || Vector3.Distance(rb.position, currentPatrolTarget) < patrolTargetSwitchDistance)
            {
                var airNode = PathFinder.GetRandomAirNode(transform.position.y);
                if (airNode != null)
                {
                    currentPatrolTarget = airNode.Position;
                    hasPatrolTarget = true;
                }
                else
                {
                    hasPatrolTarget = false;
                    return;
                }
            }

            targetPosition = currentPatrolTarget;
            MoveToTarget(deltaTime, currentPatrolTarget);
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Idle:
                    break;
                case State.Patrol:
                    PatrolUpdate(Time.deltaTime);
                    break;
                case State.Hunt:
                    HuntUpdate(Time.deltaTime);
                    break;
            }
        }

        public float lastPictureTime = -100f;
        public float lostTargetTime = -100f;
        public bool didLoseTarget = false;
        public Transform lastKnownTarget;
        public float lastScanSound;

        public void HuntUpdate(float deltaTime)
        {
            if (currentTarget == null) return;

            // randomly play scan sounds
            if (Time.time - lastScanSound > 4f)
            {
                string[] audioClips = new string[] { "scanner_scan1", "scanner_scan2", "scanner_scan3", "scanner_scan4", "scanner_scan5", "scanner_scan_loop" };
                string clipToPlay = audioClips[Random.Range(0, audioClips.Length)];
                this.EmitSound(clipToPlay);
                lastScanSound = Time.time;
            }

            if (Time.time - lastPictureTime > 5f && transform.position.isCloseTo(currentTarget.position, 2f))
            {
                TakePhoto(currentTarget);
                lastPictureTime = Time.time;

                if (Random.Range(0, 5) < 3)
                {
                    // lose target
                    lastKnownTarget = currentTarget;
                    currentTarget = null;
                    lostTargetTime = Time.time;
                    didLoseTarget = true;
                    ChangeState(State.Patrol);
                }
            }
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
                // ignore lastKnownTarget if lostTargetTime was less than 25 seconds ago and didLoseTarget is true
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
                    currentTarget = null;
                }
            }
        }

        private bool CanSeeTarget(Transform target)
        {
            Vector3 origin = transform.position;
            float dist = Vector3.Distance(origin, target.position);
            Vector3 direction = (target.position - origin).normalized;
            if (!Physics.Raycast(origin, direction, out RaycastHit hit, dist, groundLayer))
                return true;

            if (hit.transform.root == target.root)
                return true;

            return false;
        }

        public void Update()
        {
            if (rb == null) return;
            if (isDead) return;
            float deltaTime = Time.deltaTime;
            MoveToTarget(deltaTime, targetPosition);
            AddNoiseToVelocity(deltaTime);
            MaintainHeight(deltaTime);
            AnimationUpdate();

            if(flyLoopType == 0 && currentTarget != null)
            {
                SetFlyLoopType(1);
            }
            else if (flyLoopType == 1 && currentTarget == null)
            {
                SetFlyLoopType(0);
            }

            if (Type == ScannerType.ShieldScanner && carriedMine != null && carriedMine.currentState == CombineMine.State.Carried)
            {
                if (currentTarget != null && !isDivingWithMine)
                {
                    Vector3 diveDir = (currentTarget.position - transform.position).normalized;
                    float diveDistance = 10f;
                    Vector3 diveEnd = transform.position + diveDir * diveDistance;
                    if (!Physics.Raycast(transform.position, diveDir, out RaycastHit hit, diveDistance, groundLayer))
                    {
                        isDivingWithMine = true;
                        diveTargetPosition = diveEnd;
                    }
                }
                else if (isDivingWithMine)
                {
                    MoveToTarget(deltaTime, diveTargetPosition);

                    if (Vector3.Distance(transform.position, diveTargetPosition) < 1.5f)
                    {
                        DropMine();
                        isDivingWithMine = false;
                        targetPosition = transform.position + Vector3.up * 12f;
                    }
                }
            }

            if (currentTarget != null)
            {
                targetPosition = currentTarget.position;
            }
            // if lastTimeSixSeven is more than 4 seconds ago, set alerted to false
            isAlerted = currentTarget != null && (Time.time - lastTimeSixSeven < 4f) && !tryingToPhoto;
        }
        private void DropMine()
        {
            if (carriedMine == null) return;
            carriedMine.transform.SetParent(null);
            carriedMine.currentState = CombineMine.State.Idle;

            Rigidbody mineRb = carriedMine.GetComponent<Rigidbody>();
            if (mineRb != null)
            {
                mineRb.isKinematic = false;
                Vector3 linearVel = rb.transform.forward * 4f + Vector3.down * 6f;
                mineRb.velocity = linearVel;
            }

            animator.SetBool("IsOpen", false);
            animator.CrossFade("CloseUp", 0.2f);

            carriedMine = null;
        }

        private void MaintainHeight(float deltaTime)
        {
            if (rb == null) return;

            RaycastHit hit;
            if (Physics.Raycast(rb.position, Vector3.down, out hit, 2.2f, groundLayer))
            {
                float force = Mathf.Lerp(0, 200f, 1f - (hit.distance / 2.2f));
                rb.AddForce(Vector3.up * force, ForceMode.Acceleration);
            }
        }

        public void MoveToTarget(float deltaTime, Vector3 targetPosition)
        {
            if (rb == null) return;

            Vector3 currentPosition = rb.position;
            Vector3 toTarget = (targetPosition - currentPosition);
            float distance = toTarget.magnitude;
            Vector3 targetDir = toTarget.normalized;

            Vector3 currentVelocity = rb.velocity;
            Vector3 currentDir = currentVelocity.normalized;

            float dot = Vector3.Dot(targetDir, currentDir);

            float accel = (dot > 0.25f) ? 250f : 128f;
            float zAccel = 400f;
            float decay = 0.15f;

            accel *= SourceToUnity;
            zAccel *= SourceToUnity;

            float slowDownDistance = 5.5f;
            if (distance < slowDownDistance)
            {
                accel *= distance / slowDownDistance;
                zAccel *= distance / slowDownDistance;

                // if distance is less than 1.4f, stop moving and just look at the target
                if (distance < 1.4f)
                {
                    // back away if distance is 0.8
                    if (distance < 0.7f)
                    {
                        accel = -100f * SourceToUnity;
                        zAccel = -200f * SourceToUnity;
                    }
                    else
                    {
                        accel = 0f;
                        zAccel = 0f;
                    }
                }
            }

            MoveInDirection(deltaTime, targetDir, accel, zAccel, decay);
            LookAt(targetDir, turnSpeed, Type == ScannerType.CityScanner ? 2 : 1);

            Vector3 right = Vector3.Cross(Vector3.up, targetDir).normalized;
            float bankAmount = Vector3.Dot(right, currentDir);// Calculate the torque needed to keep the scanner upright

            Vector3 currentUp = rb.transform.up;
            Vector3 torqueToUpright = Vector3.Cross(currentUp, Vector3.up) * 25f;
            rb.AddTorque(torqueToUpright, ForceMode.Acceleration);

            float targetBankAngle = bankAmount * maxBankAngle;
            currentBankAngle = Mathf.Lerp(currentBankAngle, targetBankAngle, bankSmoothing * deltaTime);
        }

        private void MoveInDirection(float deltaTime, Vector3 direction, float accel, float zAccel, float decay)
        {
            if (rb == null) return;

            Vector3 desiredVelocity = direction * accel;
            desiredVelocity.y = direction.y * zAccel;

            float maxSpeed = 15f; // Adjusted for smoother motion
            if (desiredVelocity.magnitude > maxSpeed)
                desiredVelocity = desiredVelocity.normalized * maxSpeed;

            rb.velocity = Vector3.Lerp(rb.velocity, desiredVelocity, decay);
        }

        public void LookAt(Vector3 targetDir, float speed, int type)
        {
            Vector3 finalTarget = targetDir;
            // add currentBankAngle
            Quaternion bankRotation = Quaternion.AngleAxis(currentBankAngle, Vector3.forward);
            float addY = 90;
            finalTarget = bankRotation * finalTarget;
            Quaternion bodyTargetRotation = Quaternion.LookRotation(finalTarget, Vector3.up);
            switch (type)
            {
                case 0: // neck (lookAtRotation)
                    if (lookAtRotation != null)
                    {
                        Quaternion bankRotation2 = Quaternion.identity;
                        bankRotation2 *= Quaternion.Euler(0f, addY, -30f);
                        Quaternion neckTargetRotation = Quaternion.LookRotation(bankRotation2 * targetDir, Vector3.up);
                        Vector3 currentEuler = lookAtRotation.rotation.eulerAngles;
                        Vector3 targetEuler = neckTargetRotation.eulerAngles;
                        float t = Mathf.Clamp01(speed * 4f * Time.deltaTime);
                        float newY = Mathf.LerpAngle(currentEuler.y, targetEuler.y, t);
                        float newZ = Mathf.LerpAngle(currentEuler.z, targetEuler.z, t);

                        lookAtRotation.rotation = Quaternion.Euler(0, newY, newZ);
                    }
                    break;
                case 1: // body
                    float maxDegreesDelta = 120f * Time.deltaTime;
                    Quaternion newRotation = Quaternion.RotateTowards(rb.rotation, bodyTargetRotation, maxDegreesDelta);
                    rb.MoveRotation(newRotation);
                    break;
                case 2: // body + neck
                    float maxDegreesDelta2 = 120f * Time.deltaTime;
                    Quaternion newRotation2 = Quaternion.RotateTowards(rb.rotation, bodyTargetRotation, maxDegreesDelta2);
                    rb.MoveRotation(newRotation2);
                    if (lookAtRotation != null)
                    {
                        Quaternion bankRotation2 = Quaternion.identity;
                        bankRotation2 *= Quaternion.Euler(0f, addY, -30f);
                        Quaternion neckTargetRotation = Quaternion.LookRotation(bankRotation2 * targetDir, Vector3.up);
                        Vector3 currentEuler = lookAtRotation.rotation.eulerAngles;
                        Vector3 targetEuler = neckTargetRotation.eulerAngles;
                        float t = Mathf.Clamp01(speed * 4f * Time.deltaTime);
                        float newY = Mathf.LerpAngle(currentEuler.y, targetEuler.y, t);
                        float newZ = Mathf.LerpAngle(currentEuler.z, targetEuler.z, t);
                        lookAtRotation.rotation = Quaternion.Euler(0, newY, newZ);
                    }
                    break;
            }
        }
    }
}
