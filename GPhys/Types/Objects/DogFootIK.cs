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
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class DogFootIK : MonoBehaviour
    {
        public Dog baseDog;
        public AudioSource footstepSource;

        public MultiPositionConstraint footConstraint;
        public Transform footTarget;
        public Transform rayTarget;
        public LayerMask groundMask;
        public float rayDistance = 300f;
        public float dataTimeout = 0.01f;

        public bool enableSlerping = true;
        public float slerpSpeed = 10f;

        public DogHitData currentData;
        public float lastHitTime;
        public RigBuilder rigBuilder;

        private Ray _ray;
        private RaycastHit _hit;
        private Vector3 _offsetCache;
        private Vector3 _targetLocalPosition;
        private Vector3 _currentLocalPosition;

        public bool overrideFoot = false;
        public Vector3 overrideFootPosition;

        public bool stopConstraintMovement;
        public Vector3 posFroe;
        public bool freezeFoot = false;
        public bool useLRFFoot = false; // left right forward backward, instead of just up and down

        public bool UseAnimatorTimes = true;
        public Vector3 footAtTimeWhenOne = Vector3.zero;
        public bool wasFootAtTimeWhenOneSet = false;
        public string animatorParameterName = "f1";

        public bool forceResetFromTurn = false;
        public Quaternion lockedBodyRotation;

        public float turnResetAngle = 45f; // degrees, tweak as needed
        public float footSnapThreshold = 0.05f; // how close is "mostly there"
        private bool isReturningToOrigin = false;

        public struct DogHitData
        {
            public Vector3 point;
            public float distance;
        }

        private bool _hasData;
        private bool _wasMovingLastFrame = false;
        public float upOffset = 0.05f;

        public void Setup(MultiPositionConstraint footConstraint, Transform rayTarget, LayerMask groundMask, Dog Dog, string sixsevenmangoes, float upOffset = 0.05f)
        {
            this.footConstraint = footConstraint;
            this.rayTarget = rayTarget;
            this.groundMask = groundMask;
            this.rayDistance = rayDistance;
            this.dataTimeout = dataTimeout;
            this.baseDog = Dog;
            rigBuilder = transform.root.GetComponentInChildren<RigBuilder>();

            if (this.footConstraint == null)
                this.footConstraint = GetComponent<MultiPositionConstraint>();

            footTarget = transform.GetChild(0);

            // Initialize slerp positions
            if (footTarget != null)
            {
                _currentLocalPosition = footTarget.localPosition;
                _targetLocalPosition = _currentLocalPosition;
            }
            else
            {
                Debug.LogError("Foot target is not assigned. Please assign a foot target transform.");
            }

                footstepSource = footTarget.GetComponent<AudioSource>();
            // footstepSource.AddComponent<NearFarSourceManager>();
            footstepSource.AddComponent<C_Dog_FOOTSTEPMANAGER>().footIK = this;
          //  footstepSource.GetComponent<C_Dog_FOOTSTEPMANAGER>().corrisBone = sixsevenmangoes; // son what the fuck was i smoking
          //  footstepSource.GetComponent<SphereCollider>().includeLayers = ~0; // all layers
          //  footstepSource.GetComponent<Rigidbody>().includeLayers = ~0; // all layers

            animatorParameterName = sixsevenmangoes;
            this.upOffset = upOffset;
        }

        public void FixedUpdate()
        {
            if (baseDog == null || baseDog.agent == null)
                return;

            bool isMoving = baseDog.agent.velocity.sqrMagnitude > 0.001f;
            float animTime = (isMoving || !baseDog.canMove) ? baseDog.animator.GetFloat(animatorParameterName) : 1f; 
            if (isMoving != _wasMovingLastFrame)
            {
                _currentLocalPosition = footTarget != null ? footTarget.localPosition : Vector3.zero;
                _targetLocalPosition = _currentLocalPosition;
                wasFootAtTimeWhenOneSet = false;
                isReturningToOrigin = false;
                stopConstraintMovement = false;
            }
            _wasMovingLastFrame = isMoving;

            if (GConsole.gphys_debug.GetInt() == 1)
            {
                VisualDebug.Instance.DrawSphere(footTarget.position, 0.1f, ( animTime < 0.5f || isReturningToOrigin) ? Color.red : Color.green);
                VisualDebug.Instance.DrawLine(footTarget.position, currentData.point, Color.green);
            }

            if(freezeFoot)
            {
                SetGlobalFootPosition(posFroe);
                ApplySlerping();
                return;
            }

            if (overrideFoot)
            {
                SetGlobalFootPosition(overrideFootPosition);
                ApplySlerping();
                return;
            }
            if (UseAnimatorTimes)
            {
                float angleDelta = Quaternion.Angle(lockedBodyRotation, baseDog.transform.rotation);
                if (angleDelta > turnResetAngle && !isReturningToOrigin)
                {
                    isReturningToOrigin = true;
                    stopConstraintMovement = true;
                    footAtTimeWhenOne = footTarget.position;
                    SetFootOffset(Vector3.zero);
                }

                if (isReturningToOrigin)
                {
                    float dist = Vector3.Distance(footTarget.localPosition, Vector3.zero);
                    if (dist < footSnapThreshold)
                    {
                        isReturningToOrigin = false;
                        stopConstraintMovement = false;
                        lockedBodyRotation = baseDog.transform.rotation;
                        wasFootAtTimeWhenOneSet = false;
                    }
                    else
                    {
                        SetFootOffset(Vector3.zero);
                    }

                    _ray.origin = footTarget.position + Vector3.up * 12f;
                    _ray.direction = Vector3.down;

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

                        if (hit.point.y > baseDog.centreOfBounds.y)
                            continue;

                        if (hit.collider.GetComponentInParent<DogFootIK>() != null && hit.collider.GetComponentInParent<DogFootIK>() != this)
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
                        currentData.distance = this.transform.InverseTransformPoint(bestHit.Value.point).y + upOffset;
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
                        lockedBodyRotation = baseDog.transform.rotation;
                    }

                    SetGlobalFootPosition(footAtTimeWhenOne);
                    ApplySlerping();
                    return;
                }
                else if (animTime == 0f || animTime < 0.5f)
                {
                    if (wasFootAtTimeWhenOneSet)
                    {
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

                    if(hit.collider.transform.root.GetComponent<Dog>() != null)
                        continue;

                    // if the hit is above the hunter's centre of boundries or if it hits any other foot ik, just ignore
                    if (hit.point.y > baseDog.centreOfBounds.y)
                        continue;

                    if (hit.collider.GetComponentInParent<DogFootIK>() != null && hit.collider.GetComponentInParent<DogFootIK>() != this)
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
            }

            if (_hasData && !useLRFFoot)
                SetFootHeight(currentData.distance + upOffset);
            else if (_hasData && useLRFFoot)
            {
                Vector3 localPoint = transform.InverseTransformPoint(currentData.point + new Vector3(0, upOffset, 0));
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
            AudioClip randomFootStep = baseDog.movementType == Dog.MovementType.Walk ? PrecacheAsset<AudioClip>($"dog_footstep{Random.Range(1, 4)}") : PrecacheAsset<AudioClip>($"dog_footstep_run{Random.Range(1, 8)}");
            footstepSource.PlayOneShot(randomFootStep);
        }

        public class C_Dog_FOOTSTEPMANAGER : MonoBehaviour
        {
            public DogFootIK footIK;
            public float stepCooldown = 0.85f;
            public float lastStepTime;
            public SphereCollider footCollider;
            public bool isStretching = false;
            public bool wasOnGround = false;

            public void Start()
            {
            }

            public void Update()
            {

                //  footCollider.center = corrisBone.InverseTransformPoint(footIK.footTarget.position);
                // actualy, lets do a spherecast to see if the foot is colliding with anything, and if it is, we play the footstep sound. this should be more reliable than relying on OnCollisionEnter, which can be finnicky with fast movements and small colliders
                /*RaycastHit hit;
                if (Physics.SphereCast(footIK.footTarget.position, footCollider.radius, Vector3.down, out hit, 0.2f, footIK.groundMask, QueryTriggerInteraction.Collide))
                {
                    if (hit.collider.transform.root.GetComponent<Ragdoll>())
                        return;
                    if (Time.time - lastStepTime >= stepCooldown)
                    {
                        footIK.PlayFootstep();
                        lastStepTime = Time.time;
                    }
                }*/

                // if it cant move, thats likely because we're doing an animation event, ik its nasty but it will work.
                if (!footIK.baseDog.canMove || footIK.baseDog.agent.velocity.magnitude > 0.1f)
                {
                    // lets use the animator thing for footsteps
                    if (footIK.baseDog.animator.GetFloat(footIK.animatorParameterName) > 0.5f && Time.time - lastStepTime >= stepCooldown && !wasOnGround)
                    {
                        footIK.PlayFootstep();
                        lastStepTime = Time.time;
                        wasOnGround = true;
                    }
                    else if (footIK.baseDog.animator.GetFloat(footIK.animatorParameterName) < 0.5f)
                    {
                        wasOnGround = false;
                    }
                }
            }
        }
    }
}
