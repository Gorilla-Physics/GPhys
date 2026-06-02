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
    public class AntlionGuardFootIK : MonoBehaviour
    {
        public AntlionGuard baseStrider;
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
        public bool useLRFFoot = false; // left right forward backward, instead of just up and down

        public struct StriderHitData
        {
            public Vector3 point;
            public float distance;
        }

        private bool _hasData;

        public bool isInit = false;

        public void Setup(MultiPositionConstraint footConstraint, Transform rayTarget, LayerMask groundMask, AntlionGuard strider, Transform imHornyAsFuckAndXenonHarassingMeIsTheOnlyWayToKeepItLikeThat, float rayDistance = 300f, float dataTimeout = 0.1f)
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
           // footstepSource.AddComponent<NearFarSourceManager>();
            footstepSource.AddComponent<C_AG_FOOTSTEPMANAGER>().footIK = this;
            footstepSource.GetComponent<C_AG_FOOTSTEPMANAGER>().corrisBone = imHornyAsFuckAndXenonHarassingMeIsTheOnlyWayToKeepItLikeThat; // son what the fuck was i smoking
            footstepSource.GetComponent<SphereCollider>().includeLayers = ~0; // all layers
            footstepSource.GetComponent<Rigidbody>().includeLayers = ~0; // all layers
            isInit = true;
        }

        public void Update()
        {
            if (!isInit) return;

            if (footTarget == null || footConstraint == null || baseStrider == null)
            {
                if (footTarget == null)
                    Debug.LogError($"{name}: footTarget is null in AntlionGuardFootIK.Update()");
                if (footConstraint == null)
                    Debug.LogError($"{name}: footConstraint is null in AntlionGuardFootIK.Update()");
                if (baseStrider == null)
                    Debug.LogError($"{name}: baseStrider is null in AntlionGuardFootIK.Update()");
                return;
            }
            if (overrideFoot)
            {
                SetGlobalFootPosition(overrideFootPosition);
                ApplySlerping();
                return;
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

            if (footConstraint == null)
                return;

            if (!_hasData)
            {
                if (footTarget == null)
                    return;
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

                    if (hit.collider.GetComponentInParent<AntlionGuardFootIK>() != null && hit.collider.GetComponentInParent<AntlionGuardFootIK>() != this)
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
        //    baseStrider.PlayFootstep(baseStrider.agent.velocity.magnitude > 5f, footstepSource);
        }

        public class C_AG_FOOTSTEPMANAGER : MonoBehaviour
        {
            public AntlionGuardFootIK footIK;
            public float stepCooldown = 0.35f;
            public float lastStepTime;
            public Transform corrisBone;
            public SphereCollider footCollider;

            public void Start()
            {
                this.GetComponent<SphereCollider>().radius = 0.13f;
                footCollider = this.GetComponent<SphereCollider>();
            }

            public void Update()
            {
                //  footCollider.center = corrisBone.InverseTransformPoint(footIK.footTarget.position);
                // actualy, lets do a spherecast to see if the foot is colliding with anything, and if it is, we play the footstep sound. this should be more reliable than relying on OnCollisionEnter, which can be finnicky with fast movements and small colliders
                RaycastHit hit;
                if (Physics.SphereCast(footIK.footTarget.position, footCollider.radius, Vector3.down, out hit, 0.13f, footIK.groundMask, QueryTriggerInteraction.Collide))
                {
                    if(hit.collider.transform.root.GetComponent<Ragdoll>())
                        return;
                    if (Time.time - lastStepTime >= stepCooldown)
                    {
                        footIK.PlayFootstep();
                        lastStepTime = Time.time;
                    }
                }
            }

            public void OnCollisionEnter(Collision collision)
            {
                Console.WriteLine("Foot collided with: " + collision.gameObject.name);
                if (Time.time - lastStepTime < stepCooldown)
                    return;

                if (collision.transform.root.GetComponent<Ragdoll>())
                    return;

                footIK.PlayFootstep();
                lastStepTime = Time.time;
            }
        }
    }
}
