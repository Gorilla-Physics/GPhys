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
using GPhys.Types.Objects.FlyingNPCs;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class CombineMine : GNPC
    {
        public override string NpcClass => "Combine";

        public enum State
        {
            Idle,
            Planting,
            Planted,
            Flipping,
            Carried,
            Launched,
            AttemptingUnplant
        }
        public State currentState = State.Idle;

        public const int m_IMaxFlipAttempts = 5;
        public const int breakForce = 70;
        private const int BOUNCEBOMB_MAX_FLIPS = 5;
        private const float VALID_LOCATION_CHECK_RADIUS = 12f * 15f;
        private const float JOINT_BREAK_FORCE = 10000f;
        private const float MIN_PROXIMITY_SQR = 676f;
        private const float MINE_RADIUS = 24f;
        public int m_iFlipAttempts = 0;
        public Animator animator;
        public Vector3 plantedPosition;
        public Quaternion plantedRotation;
        public Rigidbody rb;
        public Rigidbody tempRb;

        public float ArmHeights = 0f;
        public float ArmHeightsTarget = 0f;
        public float ArmHeightsVelocity = 15f; // the speed at which the arms move towards the target height

        public ParticleSystem fatFuck;

        public ConfigurableJoint joint;

        public Color PlantedColour = new Color(0, 255, 0);
        public Color UnPlantedColour = new Color(0, 0, 255);
        public Color AngryColour = new Color(255, 0, 0);
        public Color PlantingColour = new Color(255, 255, 0);

        private static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        private Transform detectedTarget;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;
        private bool isFlipping = false;

        public bool launchedByPhysGun = false;

        protected override void Start()
        {
            maxHealth = int.MaxValue;
            isCombine = true;
            rb = GetComponent<Rigidbody>();
            rb.mass = 10f;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            //rb.automaticCenterOfMass = false;
            //rb.centerOfMass = new Vector3(0, 0.5f, 0);
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            base.Start(); 

            m_iFlipAttempts = 0;
            animator = GetComponentInChildren<Animator>();
            fatFuck = GetComponentInChildren<ParticleSystem>();

            SetFatFuckColour(UnPlantedColour);
        }
        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (CityScanner.GlobalGorillaTransform != null)
                sharedPotentialTargets.Add(CityScanner.GlobalGorillaTransform);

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
        private Transform FindClosestTarget(float maxDistance)
        {
            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance > maxDistance) continue;

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    bestTarget = target;
                }
            }
            return bestTarget;
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse(newState, out State parsedState))
            {
                currentState = parsedState;
            }
        }

        public Color currentColour;
        public void SetFatFuckColour(Color colour)
        {
            if (fatFuck == null) return;
            Color finalColour = colour;
            finalColour.a = 165f;
            fatFuck.startColor = finalColour;
            currentColour = colour;
            // restart fatFuck
            fatFuck.Stop();
            this.DelayedAction(0.001f, () => fatFuck.Play());
        }
        public float timeHoldingPhysgun = 0f;
        public bool heldByPhysgun;
        public bool didPluck = false;
        public void TryPickupPhysgun()
        {
            // set colour to PlantingColour
            SetFatFuckColour(PlantingColour);
            timeHoldingPhysgun = Time.time;
            heldByPhysgun = true;
        }

        public void TryDropPhysgun()
        {
            if (currentState != State.Idle)
            {
                // we got dropped before we got plucked out, reset
                SetFatFuckColour(PlantedColour);
            }
            else
            {
                SetFatFuckColour(UnPlantedColour);
            }
            heldByPhysgun = false;
            didPluck = false;
        }

        public void Update()
        {
            // go towards the arm heights without smoothing so they look rough but not too rough
            ArmHeights = Mathf.MoveTowards(ArmHeights, ArmHeightsTarget, ArmHeightsVelocity * Time.deltaTime);

            animator.SetFloat("Height", ArmHeights);

            if(heldByPhysgun)
            {
                // 2 seconds then pluck (destroy joint and stuff)
                if(timeHoldingPhysgun < Time.time - 2f && !didPluck)
                {
                    didPluck = true;
                    if (currentState == State.Planted || currentState == State.Planting)
                    {
                        ChangeState(State.Idle);
                        if (joint != null) { Destroy(joint); joint = null; }
                        if (tempRb != null) { Destroy(tempRb.gameObject); tempRb = null; }
                    }
                }
                else if(didPluck)
                {
                    // go back and fourth with arms while held to look like we're struggling
                    ArmHeightsTarget = Mathf.PingPong(Time.time * 5f, 1f);
                }
            }

            if (currentState == State.Planted && !heldByPhysgun)
            {
                HandleProximityDetection();
            }
        }

        public bool didResetProxColour = false;

        public void HandleProximityDetection()
        {
            if (Time.time >= individualTargetCheckTime)
            {
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
                UpdateGlobalTargetCache();
                detectedTarget = FindClosestTarget(6f);
            }

            if (detectedTarget != null)
            {
                float dist = Vector3.Distance(transform.position, detectedTarget.position);

                if (dist <= 6f)
                {
                    if(currentColour != AngryColour)
                        SetFatFuckColour(AngryColour);

                    didResetProxColour = true;

                    if (dist <= 5f && dist >= 4f && !isFlipping && currentState != State.Flipping)
                    {
                        isFlipping = true;
                        StartCoroutine(FlipCor(Vector3.up, 5f));
                    }
                }
                else
                {
                    detectedTarget = null;
                    isFlipping = false;
                }
            }
            else
            {
                isFlipping = false;
                if (!didResetProxColour)
                {
                    SetFatFuckColour(PlantedColour);
                    didResetProxColour = true;
                }
            }
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Idle:
                    SetFatFuckColour(UnPlantedColour);
                    break;
                case State.Planted:
                    SetFatFuckColour(PlantedColour);
                    break;
                case State.Planting:
                    SetFatFuckColour(PlantedColour);
                    break;
                case State.AttemptingUnplant:
                    SetFatFuckColour(PlantingColour);
                    break;
                case State.Launched:
                    SetFatFuckColour(AngryColour);
                    break;
                case State.Flipping:
                    SetFatFuckColour(AngryColour);
                    break;
                case State.Carried:
                    SetFatFuckColour(UnPlantedColour);
                    break;
            }
        }

        public void SetArmHeightsTarget(float target)
        {
            ArmHeightsTarget = target;

            if(target > 0.5f)
            {
                this.EmitSound("rm_rmine_blades_in1");
            }
            else if (target < -0.5f)
            {
                this.EmitSound("rm_rmine_blades_out1");
            }
        }

        protected override void OnDie()
        {
            ExplosionLibrary.Instance.Explode("Default", transform);
            Destroy(gameObject, 0.001f);
        }

        public float guiStrength = 5f;
        public void OnGUI()
        {
            return;
            // flip button
            if(GUILayout.Button("Flip"))
            {
                StartCoroutine(FlipCor(Vector3.up, guiStrength));
            }
            guiStrength = GUILayout.HorizontalSlider(guiStrength, 0f, 20f);
            GUILayout.Label($"Flip Strength: {guiStrength}");
        }
        private IEnumerator SelfRightCor()
        {
            if (isFlipping) yield break;
            isFlipping = true;
            ChangeState(State.Flipping);

            SetArmHeightsTarget(1f);
            if (joint != null) Destroy(joint);
            if (tempRb != null) Destroy(tempRb.gameObject);

            yield return new WaitForSeconds(0.3f);

            const float MINE_MAX_JUMP_HEIGHT = 30f;
            const float MINE_MIN_JUMP_HEIGHT = 5f;

            float height = MINE_MAX_JUMP_HEIGHT;
            if (Physics.Raycast(transform.position, Vector3.up, out RaycastHit headHit, MINE_MAX_JUMP_HEIGHT))
            {
                height = Mathf.Clamp(headHit.point.y - transform.position.y - MINE_RADIUS, MINE_MIN_JUMP_HEIGHT, MINE_MAX_JUMP_HEIGHT);
            }

            this.EmitSound("rm_rmine_blip3");

            float gravity = Mathf.Abs(Physics.gravity.y);
            float timeToApex = Mathf.Sqrt(2f * height / gravity);
            float totalAirTime = timeToApex * 2f;

            float jumpVelocity = gravity * timeToApex;
            // Always jump up, regardless of current orientation
            rb.AddForce(Vector3.up * (jumpVelocity * rb.mass), ForceMode.Impulse);

            // Spin around a horizontal axis to help flip upright
            Vector3 spinAxis = Vector3.Cross(transform.up, Vector3.up);
            if (spinAxis.sqrMagnitude < 0.01f)
                spinAxis = transform.right; // fallback if already nearly upright/upside down

            float requiredOmega = (3f * Mathf.PI) / totalAirTime;
            rb.angularVelocity = spinAxis.normalized * requiredOmega;

            float elapsed = 0f;
            float checkTimeout = 8f;
            while (elapsed < checkTimeout)
            {
                elapsed += Time.deltaTime;
                bool settled = rb.velocity.magnitude < 0.1f &&
                               rb.angularVelocity.magnitude < 0.1f &&
                               IsOnGround();

                if (settled)
                {
                    isFlipping = false;
                    ChangeState(State.Idle);
                    yield break;
                }
                yield return null;
            }
            isFlipping = false;
            ChangeState(State.Idle);
        }
        public override bool DeflectProjectiles() => true;

        public IEnumerator FlipCor(Vector3 direction, float force)
        {
            SetArmHeightsTarget(1f);
            if (joint != null) Destroy(joint);
            if (tempRb != null) Destroy(tempRb.gameObject);

            yield return new WaitForSeconds(0.3f);

            const float MINE_MAX_JUMP_HEIGHT = 80f;
            const float MINE_MIN_JUMP_HEIGHT = 5f; 

            float height = MINE_MAX_JUMP_HEIGHT;
            if (Physics.Raycast(transform.position, Vector3.up, out RaycastHit headHit, MINE_MAX_JUMP_HEIGHT))
            {
                height = Mathf.Clamp(headHit.point.y - transform.position.y - MINE_RADIUS, MINE_MIN_JUMP_HEIGHT, MINE_MAX_JUMP_HEIGHT);
            }

            this.EmitSound("rm_rmine_blip3");

            float gravity = Mathf.Abs(Physics.gravity.y);
            float timeToApex = Mathf.Sqrt(2f * height / gravity);
            float totalAirTime = timeToApex * 2f;

            float jumpVelocity = gravity * timeToApex;
            rb.AddForce(transform.up * (jumpVelocity * rb.mass), ForceMode.Impulse);

            rb.angularVelocity = ComputeFaceDownSpin(direction, totalAirTime);

            ChangeState(State.Flipping);
            StartCoroutine(CheckUpsideDownAfterFlip());
        }

        public void Flip(Vector3 force, Vector3 torque)
        {
            if (m_iFlipAttempts > m_IMaxFlipAttempts)
            {
                SetNextThink(int.MaxValue);
                return;
            }

            if (joint != null) { Destroy(joint); joint = null; }
            if (tempRb != null) { Destroy(tempRb.gameObject); tempRb = null; }

            this.EmitSound("rm_rmine_blip3");

            float verticalVelocityAfter = rb.linearVelocity.y + Vector3.Dot(force, Vector3.up) / rb.mass;
            float gravity = Mathf.Abs(Physics.gravity.y);

            float totalAirTime = verticalVelocityAfter > 0f
                ? (2f * verticalVelocityAfter / gravity)
                : 0.5f;

            rb.AddForce(force, ForceMode.Impulse);
            rb.angularVelocity = ComputeFaceDownSpin(force, totalAirTime);

            m_iFlipAttempts++;

            if (currentState == State.Planted)
                ChangeState(State.Idle);
        }

        private Vector3 ComputeFaceDownSpin(Vector3 hintDirection, float totalAirTime)
        {
            const float TARGET_RADIANS = 3f * Mathf.PI;

            Vector3 flatHint = Vector3.ProjectOnPlane(
                hintDirection.sqrMagnitude > 0.001f ? hintDirection : transform.forward,
                Vector3.up
            );
            Vector3 spinAxis = flatHint.sqrMagnitude > 0.001f
                ? Vector3.Cross(Vector3.up, flatHint.normalized).normalized
                : transform.right;

            float d = rb.angularDamping;
            float requiredOmega;
            if (d > 0.001f)
            {
                float decay = 1f - Mathf.Exp(-d * totalAirTime);
                requiredOmega = TARGET_RADIANS * d / decay;
            }
            else
            {
                requiredOmega = TARGET_RADIANS / totalAirTime;
            }

            return spinAxis * requiredOmega;
        }

        private IEnumerator CheckUpsideDownAfterFlip()
        {
            float checkTimeout = 8f;
            float elapsed = 0f;

            while (elapsed < checkTimeout)
            {
                elapsed += Time.deltaTime;

                bool settled = rb.velocity.magnitude < 0.1f &&
                               rb.angularVelocity.magnitude < 0.1f &&
                               IsOnGround();

                if (settled)
                {
                    if (Vector3.Dot(transform.up, Vector3.up) <= 0f)
                        ForceKill();
                    else
                        ChangeState(State.Idle);
                    yield break;
                }

                yield return null;
            }

            if (currentState == State.Flipping)
                ChangeState(State.Idle);
        }

        private bool IsOnGround()
        {
            return Physics.Raycast(transform.position, Vector3.down, out _, 0.2f, groundLayer);
        }

        public void ChangeState(State newState)
        {
            currentState = newState;
            HandleStateChange();
        }

        public void TryPlanting()
        {
            if (currentState == State.Planted || currentState == State.Planting)
                return;

            StartCoroutine(PlantingSequence());
        }

        public IEnumerator PlantingSequence()
        {
            ChangeState(State.Planting);
            SetArmHeightsTarget(0f);

            float settleWaitTime = 0f;
            while (true)
            {
                if (rb.velocity.magnitude < 0.1f && IsOnGround())
                {
                    settleWaitTime += Time.deltaTime;
                    if (settleWaitTime > 0.5f)
                        break;
                }
                else
                {
                    settleWaitTime = 0f;
                }
                yield return null;
            }

            RaycastHit hit;
            if (!TraceLine(transform.position, transform.position + Vector3.down * 1f, out hit, groundLayer))
            {
                ChangeState(State.Idle);
                yield break;
            }

            Rigidbody hitRb = hit.collider.GetComponent<Rigidbody>();
            if (hitRb != null && !hitRb.isKinematic)
            {
                if (hitRb.mass <= 10f)
                {
                    Vector3 hopForce = new Vector3(
                        Random.Range(-1000f, 1000f),
                        2500f,
                        Random.Range(-1000f, 1000f)
                    );
                    Flip(hopForce, new Vector3(160f, 0f, 160f));
                    yield break;
                }
            }

            float uprightDot = Vector3.Dot(transform.up, Vector3.up);
            if (uprightDot <= 0.8f)
            {
                Flip(Vector3.up, new Vector3(1f, 0f, 0f));
                yield break;
            }

            if (!IsValidLocation())
            {
                yield break;
            }

            Plant(hit.point, hit.normal);
        }

        private bool IsValidLocation()
        {
            return true;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if(launchedByPhysGun)
            {
                ForceKill();
            }
            TryPlantOnCollision(collision);
        }

        private void OnCollisionStay(Collision collision)
        {
            TryPlantOnCollision(collision);
        }

        private void TryPlantOnCollision(Collision collision)
        {
            if (currentState == State.Planted || currentState == State.Planting || currentState != State.Idle)
                return;

            if (((1 << collision.gameObject.layer) & groundLayer.value) == 0)
                return;

            if (rb.velocity.magnitude < 0.1f && Vector3.Dot(transform.up, Vector3.up) > 0.8f)
            {
                ContactPoint contact = collision.contacts[0];
                StartCoroutine(PlantingOnCollision(contact.point, contact.normal));
            }
        }

        private IEnumerator PlantingOnCollision(Vector3 point, Vector3 normal)
        {
            ChangeState(State.Planting);
            SetArmHeightsTarget(0f);

            yield return new WaitForSeconds(0.1f);

            if (rb.velocity.magnitude < 0.1f && Vector3.Dot(transform.up, Vector3.up) > 0.8f)
            {
                Plant(point, normal);
            }
            else
            {
                ChangeState(State.Idle);
            }
        }

        public void Plant(Vector3 position, Vector3 normal)
        {
            ChangeState(State.Planted);

            plantedPosition = transform.position;
            plantedRotation = transform.rotation;

            GameObject tempRbObj = new GameObject("PantConstraint");
            tempRbObj.transform.position = transform.position;
            tempRbObj.transform.rotation = transform.rotation;
            tempRb = tempRbObj.AddComponent<Rigidbody>();
            tempRb.isKinematic = true;

            joint = gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = tempRb;

            joint.xMotion = ConfigurableJointMotion.Locked;
            joint.yMotion = ConfigurableJointMotion.Locked;
            joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = ConfigurableJointMotion.Free;
            joint.angularYMotion = ConfigurableJointMotion.Free;
            joint.angularZMotion = ConfigurableJointMotion.Free;

            joint.breakForce = JOINT_BREAK_FORCE;
            joint.breakTorque = float.PositiveInfinity;

            this.EmitSound("rm_combine_mine_deploy1");
        }

        public float UprightTime = 0f;
        protected override void Think()
        {
            switch (currentState)
            {
                case State.Idle:
                    if (TraceLine(transform.position, transform.position + Vector3.down * 0.1f, out RaycastHit hit, groundLayer))
                    {
                        //TryPlanting();
                    }
                    if (Vector3.Dot(transform.up, Vector3.up) < 0.1f && !isFlipping)
                    {
                        StartCoroutine(SelfRightCor());
                    }
                    break;

                case State.Planted:
                    if (Vector3.Dot(transform.up, Vector3.up) < 0.1f && !isFlipping)
                    {
                        StartCoroutine(SelfRightCor());
                    }
                    if (joint != null)
                    {
                        if (rb.angularVelocity.magnitude > 1f)
                        {
                            UprightTime += Time.deltaTime;
                            if (UprightTime > 2f)
                            {
                                ChangeState(State.AttemptingUnplant);
                                Destroy(joint);
                                Destroy(tempRb.gameObject);
                                joint = null;
                                tempRb = null;
                                this.EmitSound("rm_combine_mine_deactivate1");
                            }
                        }
                        else
                        {
                            UprightTime = 0f;

                            float uprightDot = Vector3.Dot(transform.up, Vector3.up);
                            Quaternion currentRotation = transform.rotation;
                            Quaternion targetRotation = plantedRotation;
                            Quaternion newRotation = Quaternion.RotateTowards(currentRotation, targetRotation, 50f * Time.deltaTime);
                            rb.MoveRotation(newRotation);
                        }
                    }
                    break;
            }
        }
    }
}