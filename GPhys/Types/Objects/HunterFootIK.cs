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
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class HunterFootIK : MonoBehaviour
    {
        public Hunter baseHunter;
        public AudioSource footstepSource;

        public MultiPositionConstraint footConstraint;
        public Transform footTarget;
        public Transform rayTarget;
        public LayerMask groundMask;
        public float rayDistance = 300f;
        public float dataTimeout = 0.01f;

        public bool enableSlerping = true;
        public float slerpSpeed = 10f;

        public HunterHitData currentData;
        public float lastHitTime;
        public RigBuilder rigBuilder;

        private Ray _ray;
        private RaycastHit _hit;
        private Vector3 _offsetCache;
        private Vector3 _targetLocalPosition;
        private Vector3 _currentLocalPosition;

        public Vector3 offsetDefault = new Vector3(0f, 0f, 0f);

        public bool stopHandMovement = false;

        public bool overrideFoot = false;
        public Vector3 overrideFootPosition;

        public bool stopConstraintMovement;
        public bool useLRFFoot = false; // left right forward backward, instead of just up and down

        public bool UseAnimatorTimes = true;
        public Vector3 footAtTimeWhenOne = Vector3.zero;
        public bool wasFootAtTimeWhenOneSet = false;
        public string animatorParameterName = "LeftFootDown";

        public bool forceResetFromTurn = false;
        public Quaternion lockedBodyRotation;

        public float turnResetAngle = 45f; // degrees, tweak as needed
        public float footSnapThreshold = 0.05f; // how close is "mostly there"
        private bool isReturningToOrigin = false;

        public struct HunterHitData
        {
            public Vector3 point;
            public Vector3 offset;
            public float distance;
        }

        private bool _hasData;

        public bool FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing = false;
        public float FreezeDotThreshold = 0.5f;
        public Vector3 initialRotation;
        public Vector3 initalFootPositionGlobal;

        public void Setup(MultiPositionConstraint footConstraint, LayerMask groundMask, Hunter Hunter, Transform sixsevenmangoes, Vector3 offset, float rayDistance = 300f, float dataTimeout = 0.1f)
        {
            this.footConstraint = footConstraint;
            this.groundMask = groundMask;
            this.rayDistance = rayDistance;
            this.dataTimeout = dataTimeout;
            this.baseHunter = Hunter;
            this.offsetDefault = offset;
            rigBuilder = transform.root.GetComponentInChildren<RigBuilder>();

            if (this.footConstraint == null)
                this.footConstraint = GetComponent<MultiPositionConstraint>();

            footTarget = transform.GetChild(0);
            this.rayTarget = footTarget;

            // Initialize slerp positions
            if (footTarget != null)
            {
                _currentLocalPosition = footTarget.localPosition;
                _targetLocalPosition = _currentLocalPosition;
            }

            footstepSource = footTarget.GetComponent<AudioSource>();
           // footstepSource.AddComponent<NearFarSourceManager>();
            footstepSource.AddComponent<C_Hunter_FOOTSTEPMANAGER>().footIK = this;
            footstepSource.GetComponent<C_Hunter_FOOTSTEPMANAGER>().corrisBone = sixsevenmangoes; // son what the fuck was i smoking
            footstepSource.GetComponent<SphereCollider>().includeLayers = ~0; // all layers
            footstepSource.GetComponent<Rigidbody>().includeLayers = ~0; // all layers
        }


        public void Update()
        {
           /* if (this.baseHunter != null && FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing)
            {
                SetGlobalFootPosition(initalFootPositionGlobal);
                ApplySlerping();
                float hunterDotToInit = Vector3.Dot(baseHunter.transform.forward, initialRotation);
                if (hunterDotToInit >= FreezeDotThreshold)
                {
                    return; // dont continue the update
                }
                initialRotation = baseHunter.transform.forward;
            }*/

            if (stopHandMovement)
                return;

            if (overrideFoot)
            {
                SetGlobalFootPosition(overrideFootPosition);
                ApplySlerping();
                return;
            }

            if (UseAnimatorTimes)
            {
                float animTime = baseHunter.animator.GetFloat(animatorParameterName);

                float angleDelta = Quaternion.Angle(lockedBodyRotation, baseHunter.transform.rotation);
                if (angleDelta > turnResetAngle && !isReturningToOrigin)
                {
                    isReturningToOrigin = true;
                    stopConstraintMovement = true;
                    SetFootOffset(Vector3.zero);
                }

                if (isReturningToOrigin)
                {
                    float dist = Vector3.Distance(footTarget.localPosition, Vector3.zero);
                    if (dist < footSnapThreshold)
                    {
                        isReturningToOrigin = false;
                        stopConstraintMovement = false;
                        lockedBodyRotation = baseHunter.transform.rotation;
                    }
                    else
                    {
                        SetFootOffset(Vector3.zero);
                    }
                    // in the background, calculate the footAtTimeWhenOne for when we return to normal operation
                    _ray.origin = footTarget.position + Vector3.up * 12f;
                    _ray.direction = Vector3.down;

                    // Get the foot's collider to exclude it from raycast results
                    Collider footCollider = footTarget.GetComponent<Collider>();

                    RaycastHit[] hits = Physics.RaycastAll(_ray, rayDistance, groundMask, QueryTriggerInteraction.Ignore);
                    float closestDist = float.MaxValue;
                    RaycastHit? bestHit = null;

                    foreach (var hit in hits)
                    {
                        if (footCollider != null && hit.collider == footCollider)
                            continue;

                        if (hit.collider.transform.root.GetComponent<Ragdoll>())
                            continue;

                        // if the hit is above the hunter's centre of boundries or if it hits any other foot ik, just ignore
                        if (hit.point.y > baseHunter.centreOfBoundries.y)
                            continue;

                        if (hit.collider.GetComponentInParent<StriderFootIK>() != null && hit.collider.GetComponentInParent<StriderFootIK>() != this)
                            continue;

                        if (hit.distance < closestDist)
                        {
                            closestDist = hit.distance;
                            bestHit = hit;
                        }
                    }

                    if (bestHit.HasValue)
                    {
                        currentData.point = bestHit.Value.point;
                        currentData.distance = this.transform.InverseTransformPoint(bestHit.Value.point).y;
                        lastHitTime = Time.time;
                        _hasData = true;
                    }
                    ApplySlerping();
                    return;
                }

                if (animTime > 0.5f && !forceResetFromTurn)
                {
                    stopConstraintMovement = true;
                    if (!wasFootAtTimeWhenOneSet)
                    {
                        footAtTimeWhenOne = footTarget.position;
                        wasFootAtTimeWhenOneSet = true;
                        lockedBodyRotation = baseHunter.transform.rotation;
                    }

                    SetGlobalFootPosition(footAtTimeWhenOne);
                    ApplySlerping();
                    return;
                }
                else if (animTime == 0f || animTime < 0.5f)
                {
                    if (wasFootAtTimeWhenOneSet)
                    {
                        // reset foot target local position target
                        SetFootOffset(Vector3.zero);
                    }
                    stopConstraintMovement = false;
                    wasFootAtTimeWhenOneSet = false;
                }
            }

            if (stopConstraintMovement && footConstraint.weight > 0.5f)
            {
                footConstraint.weight = 0f;
            }
            else if (!stopConstraintMovement && footConstraint.weight < 0.5f)
            {
                footConstraint.weight = 1f;
            }

            if (Time.time - lastHitTime > dataTimeout)
                _hasData = false;

            if (rayTarget == null || footConstraint == null)
                return;

            if (!_hasData)
            {
                _ray.origin = footTarget.position + Vector3.up * 4f;
                _ray.direction = Vector3.down;

                // Get the foot's collider to exclude it from raycast results
                Collider footCollider = footTarget.GetComponent<Collider>();

                RaycastHit[] hits = Physics.RaycastAll(_ray, rayDistance, groundMask, QueryTriggerInteraction.Ignore);
                float closestDist = float.MaxValue;
                RaycastHit? bestHit = null;

                foreach (var hit in hits)
                {
                    if (footCollider != null && hit.collider == footCollider)
                        continue;

                    if (hit.collider.transform.root.GetComponent<Ragdoll>())
                        continue;

                    // if the hit is above the hunter's centre of boundries or if it hits any other foot ik, just ignore
                    if (hit.point.y > baseHunter.centreOfBoundries.y)
                        continue;

                    if (hit.collider.GetComponentInParent<HunterFootIK>() != null && hit.collider.GetComponentInParent<HunterFootIK>() != this)
                        continue;

                    if (hit.distance < closestDist)
                    {
                        closestDist = hit.distance;
                        bestHit = hit;
                    }
                }

                if (bestHit.HasValue)
                {
                    currentData.point = bestHit.Value.point;
                    currentData.distance = this.transform.InverseTransformPoint(bestHit.Value.point).y;
                    currentData.offset = bestHit.Value.point - rayTarget.position;
                    lastHitTime = Time.time;
                    _hasData = true;
                }
            }

            if (_hasData && !useLRFFoot)
            {
                SetFootHeight(currentData.distance + offsetDefault.y);
                SetFootHorizontalOffset(offsetDefault.x);
                SetFootForwardOffset(offsetDefault.z);
            }
            else if (_hasData && useLRFFoot)
            {
                Vector3 localPoint = transform.InverseTransformPoint(currentData.point);
                SetFootHorizontalOffset(localPoint.x);
                SetFootForwardOffset(localPoint.z);
                SetFootHeight(localPoint.y);
            }

                ApplySlerping();
        }

        public void HandleFootHit()
        {
            Debug.Log("we hit the floor :3");
        }
        public void HandleFootRelease()
        {
            Debug.Log("we left the floor :3");
        }

        private void ApplySlerping()
        {
            if (footTarget == null)
                return;

            if (enableSlerping)
            {
                _currentLocalPosition = Vector3.Slerp(_currentLocalPosition, _targetLocalPosition, Time.deltaTime * slerpSpeed);
                footTarget.localPosition = _currentLocalPosition;
            }
            else
            {
                footTarget.localPosition = _targetLocalPosition;
                _currentLocalPosition = _targetLocalPosition;
            }
        }

        public void SetFootOffset(Vector3 offset)
        {
            if (footTarget != null)
                _targetLocalPosition = offset;
        }

        public void SetGlobalFootPosition(Vector3 globalPosition)
        {
            if (footTarget != null)
            {
                Vector3 localPosition = transform.InverseTransformPoint(globalPosition);
                _targetLocalPosition = localPosition;
            }
        }

        public void SetFootHeight(float height)
        {
            _offsetCache = _targetLocalPosition;
            _offsetCache.y = height;
            _targetLocalPosition = _offsetCache;
        }

        public void SetFootHorizontalOffset(float horizontalOffset)
        {
            _offsetCache = _targetLocalPosition;
            _offsetCache.x = horizontalOffset;
            _targetLocalPosition = _offsetCache;
        }

        public void SetFootForwardOffset(float forwardOffset)
        {
            _offsetCache = _targetLocalPosition;
            _offsetCache.z = forwardOffset;
            _targetLocalPosition = _offsetCache;
        }

        public void PlayFootstep()
        {
            string clipNameBase = "ministrider_footstep";
            int clips = 5;
            string chosenClip = $"{clipNameBase}{UnityEngine.Random.Range(1, clips + 1)}"; // would be stuff like "ministrider_footstep2"
            float l = this.EmitSound_L(chosenClip, 1f);
        }

        public class C_Hunter_FOOTSTEPMANAGER : MonoBehaviour
        {
            public HunterFootIK footIK;
            public float stepCooldown = 0.45f;
            public float lastStepTime;
            public Transform corrisBone;
            public SphereCollider footCollider;
            public bool lastlyGrounded;
            public bool wasOnGround;

            public void Start()
            {
                this.GetComponent<SphereCollider>().radius = 0.18f;
                footCollider = this.GetComponent<SphereCollider>();
            }

            public void Update()
            {
                // if we arent moving dont even bother
                if(footIK.baseHunter.agent.velocity.magnitude < 0.1f)
                {
                    lastlyGrounded = false; return;
                }

                // if it cant move, thats likely because we're doing an animation event, ik its nasty but it will work.
                if (!footIK.baseHunter.canMove || footIK.baseHunter.agent.velocity.magnitude > 0.1f)
                {
                    // lets use the animator thing for footsteps
                    if (footIK.baseHunter.animator.GetFloat(footIK.animatorParameterName) > 0.5f && Time.time - lastStepTime >= stepCooldown && !wasOnGround)
                    {
                        footIK.PlayFootstep();
                        lastStepTime = Time.time;
                        wasOnGround = true;
                    }
                    else if (footIK.baseHunter.animator.GetFloat(footIK.animatorParameterName) < 0.5f)
                    {
                        wasOnGround = false;
                    }
                }
            }
        }
    }
}
