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

using System;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class StriderFootIK : MonoBehaviour
    {
        public Strider baseStrider;
        public AudioSource footstepSource;

        public MultiPositionConstraint footConstraint;
        public Transform footTarget;
        public Transform rayTarget;
        public LayerMask groundMask;
        public float rayDistance = 300f;
        public float dataTimeout = 0.01f;

        public bool enableSlerping = true;
        public float slerpSpeed = 10f;

        public StriderHitData currentData;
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
        public string animatorParameterName = "LF";

        public bool forceResetFromTurn = false;
        public Quaternion lockedBodyRotation;

        public float turnResetAngle = 45f; // degrees, tweak as needed
        public float footSnapThreshold = 0.05f; // how close is "mostly there"
        private bool isReturningToOrigin = false;

        public struct StriderHitData
        {
            public Vector3 point;
            public float distance;
        }

        private bool _hasData;
        private bool _wasMovingLastFrame = false;

        public AnimationCurve footRaiseCurve = new AnimationCurve(
            new Keyframe(0f, 0f),   
            new Keyframe(0.5f, 2f),  
            new Keyframe(1f, 0f)    
        );

        public void Setup(MultiPositionConstraint footConstraint, Transform rayTarget, LayerMask groundMask, Strider strider, Transform sixsevenmangoes, float rayDistance = 300f, float dataTimeout = 0.1f)
        {
            this.footConstraint = footConstraint;
            this.rayTarget = rayTarget;
            this.groundMask = groundMask;
            this.rayDistance = rayDistance;
            this.dataTimeout = dataTimeout;
            this.baseStrider = strider;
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

            footstepSource = footTarget.GetComponent<AudioSource>();
            footstepSource.AddComponent<NearFarSourceManager>();
            footstepSource.GetComponent<NearFarSourceManager>().farDistance = 40f;
            footstepSource.GetComponent<NearFarSourceManager>().farVolumeDistance = 190f;

            // do the same for strech source
            AudioSource stretchSource = footTarget.transform.GetChild(0).GetComponent<AudioSource>();
            stretchSource.AddComponent<NearFarSourceManager>();
            stretchSource.GetComponent<NearFarSourceManager>().farDistance = 40f;
            stretchSource.GetComponent<NearFarSourceManager>().farVolumeDistance = 40f;

            footstepSource.AddComponent<C_STRIDER_FOOTSTEPMANAGER>().footIK = this;
            footstepSource.GetComponent<C_STRIDER_FOOTSTEPMANAGER>().corrisBone = sixsevenmangoes; // son what the fuck was i smoking
            footstepSource.GetComponent<SphereCollider>().includeLayers = ~0; // all layers
            footstepSource.GetComponent<Rigidbody>().includeLayers = ~0; // all layers
        }

        public void FixedUpdate()
        {
            if (baseStrider == null || baseStrider.agent == null)
                return;

            bool isMoving = baseStrider.agent.velocity.sqrMagnitude > 0.01f;
            float animTime = (isMoving || !baseStrider.canMove) ? baseStrider.animator.GetFloat(animatorParameterName) : 1f; 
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

            if (baseStrider.carriedByDropShip)
            {
                return; // we dont solve foot IK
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
                float angleDelta = Quaternion.Angle(lockedBodyRotation, baseStrider.transform.rotation);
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
                        lockedBodyRotation = baseStrider.transform.rotation;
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

                        if (hit.point.y > baseStrider.centreOfBounds.y)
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
                        footAtTimeWhenOne = currentData.point;
                        wasFootAtTimeWhenOneSet = true;
                        lockedBodyRotation = baseStrider.transform.rotation;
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

                    // if the hit is above the hunter's centre of boundries or if it hits any other foot ik, just ignore
                    if (hit.point.y > baseStrider.centreOfBounds.y)
                        continue;

                    if (hit.collider.GetComponentInParent<StriderFootIK>() != null && hit.collider.GetComponentInParent<StriderFootIK>() != this)
                        continue;

                    if(hit.collider.GetComponent<StriderFootIK>() != null && hit.collider.GetComponent<StriderFootIK>() != this)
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
                SetFootHeight(currentData.distance);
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
            AudioClip randomFootStep = baseStrider.striderFootstepSound[Random.Range(0, baseStrider.striderFootstepSound.Length)];
            footstepSource.PlayOneShot(randomFootStep);
            AudioSource s = footstepSource.transform.GetChild(0).GetComponent<AudioSource>();
            s.Stop(); // stop any previous stretch sound
        }

        public void PlayStretch()
        {
            AudioSource s = footstepSource.transform.GetChild(0).GetComponent<AudioSource>();
            if (s != null)
            {
                AudioClip randomStretch = PrecacheAsset<AudioClip>($"strider_legstretch{Random.Range(1, 3)}");
                s.clip = randomStretch;
                s.Play();
            }
        }

        public class C_STRIDER_FOOTSTEPMANAGER : MonoBehaviour
        {
            public StriderFootIK footIK;
            public float stepCooldown = 0.85f;
            public float lastStepTime;
            public Transform corrisBone;
            public SphereCollider footCollider;
            public bool isStretching = false;
            public bool wasOnGround = false;

            public void Start()
            {
                this.GetComponent<SphereCollider>().radius = 0.36f;
                footCollider = this.GetComponent<SphereCollider>();
            }

            public void Update()
            {
                // stretch / woosh sound
                if (footIK.baseStrider.animator.GetFloat(footIK.animatorParameterName.Replace("F", "W")) > 0.5f && !isStretching)
                {
                    footIK.PlayStretch();
                    isStretching = true;
                }
                else if (footIK.baseStrider.animator.GetFloat(footIK.animatorParameterName.Replace("F", "W")) < 0.5f && isStretching)
                {
                    isStretching = false;
                }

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
                if (!footIK.baseStrider.canMove || footIK.baseStrider.agent.velocity.magnitude > 0.1f)
                {
                    // lets use the animator thing for footsteps
                    if (footIK.baseStrider.animator.GetFloat(footIK.animatorParameterName) > 0.5f && Time.time - lastStepTime >= stepCooldown && !wasOnGround)
                    {
                        footIK.PlayFootstep();
                        lastStepTime = Time.time;
                        wasOnGround = true;
                    }
                    else if (footIK.baseStrider.animator.GetFloat(footIK.animatorParameterName) < 0.5f)
                    {
                        wasOnGround = false;
                    }
                }
            }
        }
    }
}
