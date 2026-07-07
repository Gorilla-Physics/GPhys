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
    public class StalkerFootIK : MonoBehaviour
    {
        public Stalker baseStalker;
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

        public float lastFootstepAnimThing = 0f;

        public bool isLeftFoot = false;

        public void Setup(MultiPositionConstraint footConstraint, LayerMask groundMask, Stalker Hunter, Transform sixsevenmangoes, Vector3 offset, float rayDistance = 300f, float dataTimeout = 0.1f)
        {
            this.footConstraint = footConstraint;
            this.groundMask = groundMask;
            this.rayDistance = rayDistance;
            this.dataTimeout = dataTimeout;
            this.baseStalker = Hunter;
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

            footstepSource = footTarget.GetComponent<AudioSource>();
            if (footstepSource == null)
                Debug.LogError($"{name}: footstepSource is null on {footTarget?.name} in StalkerFootIK.Setup!");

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
           // footstep stuff
            if(baseStalker.animator != null)
            {
                string key = isLeftFoot ? "LeftFoot" : "RightFoot";
                float value = baseStalker.animator.GetFloat(key);
                if (value > 0.7f && lastFootstepAnimThing <= 0.7f)
                {
                    PlayFootstep();
                    lastFootstepAnimThing = value;
                }
                else if (value <= 0.7f && lastFootstepAnimThing > 0.7f)
                {
                    lastFootstepAnimThing = value;
                }
            }

            if (stopHandMovement)
                return;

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
                    if (hit.point.y > baseStalker.centreOfBounds.y)
                        continue;

                    if (hit.collider.GetComponentInParent<StalkerFootIK>() != null && hit.collider.GetComponentInParent<StalkerFootIK>() != this)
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

        public float lastFootstepTime = 0f;
        public float footstepInterval = 0.2f;

        public void PlayFootstep()
        {
            if (Time.time - lastFootstepTime < footstepInterval)
                return;
            lastFootstepTime = Time.time;
            bool isLeft = isLeftFoot;
            string target = isLeft ? "left" : "right";
            string clipNameBase = $"stalker_footstep_{target}";
            int clips = 2;
            string chosenClip = $"{clipNameBase}{UnityEngine.Random.Range(1, clips + 1)}"; // would be stuff like "stalker_footstep_left1", "stalker_footstep_left2", "stalker_footstep_right1", "stalker_footstep_right2"
            float l = this.EmitSound_L(chosenClip, 1f);
        }
    }
}
