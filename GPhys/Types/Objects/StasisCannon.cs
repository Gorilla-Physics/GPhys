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

using UnityEngine;
using Valve.VR;

namespace GPhys.Types.Objects
{
    public class StasisCannon : MonoBehaviour
    {
        public Transform gunPoint;
        public LineRenderer lineRenderer;
        public float maxDistance = 20f;
        public float holdDistance = 5f;
        public float moveSpeed = 10f;

        public AudioSource sfxSource;
        public AudioClip freeze;
        public AudioClip unfreeze;
        public AudioClip grab;

        public ParticleSystem freezeParticles;
        public ParticleSystem unfreezeParticles;

        public bool isGrabbing = false;
        private Rigidbody grabbedRigidbody;
        private Vector3 grabOffset;
        private bool isFrozen = false;

        private Rigidbody lastTargetRigidbody;
        private bool lastTargetFrozen = false;

        private float lastFreezeUnfreezeTime = -10f;
        private bool freezeUnfreezeButtonHeld = false;
        private const float freezeUnfreezeCooldown = 2f;

        public void Update()
        {
            var devHoldable = gameObject.GetComponent<GPhysHoldable>();
            bool inHand = devHoldable.InHand;
            bool inLeftHand = devHoldable.InLeftHand;
            var rb = gameObject.GetComponent<Rigidbody>();

            if (inHand)
            {
                rb.isKinematic = true;
                float triggerValue = ControllerInputPoller.TriggerFloat(inLeftHand ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand);

                if (triggerValue > 0.5f && !isGrabbing)
                {
                    TryGrab();
                }
                else if (triggerValue < 0.5f && isGrabbing)
                {
                    Release();
                }

                float thumbstickY = inLeftHand ? SteamVR_Actions.gorillaTag_LeftJoystick2DAxis.GetAxis(inLeftHand ? SteamVR_Input_Sources.LeftHand : SteamVR_Input_Sources.RightHand).y : SteamVR_Actions.gorillaTag_RightJoystick2DAxis.GetAxis(inLeftHand ? SteamVR_Input_Sources.LeftHand : SteamVR_Input_Sources.RightHand).y;
                if (thumbstickY != 0)
                {
                    holdDistance = Mathf.Clamp(holdDistance + thumbstickY * Time.deltaTime, 0.5f, 2f);
                }

                Ray ray = new Ray(gunPoint.position, gunPoint.forward);
                Rigidbody targetRigidbody = null;
                Vector3 hitPoint = Vector3.zero;
                if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
                {
                    targetRigidbody = hit.collider.attachedRigidbody;
                    hitPoint = hit.point;
                }

                bool secondaryButton = inLeftHand ? ControllerInputPoller.instance.leftControllerSecondaryButton : ControllerInputPoller.instance.rightControllerSecondaryButton;

                if (secondaryButton && !freezeUnfreezeButtonHeld && Time.time - lastFreezeUnfreezeTime >= freezeUnfreezeCooldown)
                {
                    if (targetRigidbody != null && !targetRigidbody.isKinematic)
                    {
                        targetRigidbody.velocity = Vector3.zero;
                        targetRigidbody.angularVelocity = Vector3.zero;
                        targetRigidbody.isKinematic = true;
                        lastTargetRigidbody = targetRigidbody;
                        lastTargetFrozen = true;
                        lastFreezeUnfreezeTime = Time.time;
                        freezeUnfreezeButtonHeld = true;
                        if (freezeParticles != null)
                        {
                            freezeParticles.transform.position = hitPoint;
                            freezeParticles.Play();
                        }
                        if (sfxSource != null) sfxSource.PlayOneShot(freeze);
                    }
                    else if (targetRigidbody != null && targetRigidbody.isKinematic)
                    {
                        targetRigidbody.isKinematic = false;
                        lastTargetRigidbody = targetRigidbody;
                        lastTargetFrozen = false;
                        lastFreezeUnfreezeTime = Time.time;
                        freezeUnfreezeButtonHeld = true;
                        if (unfreezeParticles != null)
                        {
                            unfreezeParticles.transform.position = hitPoint;
                            unfreezeParticles.Play();
                        }
                        if (sfxSource != null) sfxSource.PlayOneShot(unfreeze);
                    }
                }
                else if (!secondaryButton)
                {
                    freezeUnfreezeButtonHeld = false;
                    lastTargetRigidbody = null;
                }

                if (grabbedRigidbody != null)
                {
                    MoveObject();
                    DrawLine();
                }

                if (grabbedRigidbody == null && isGrabbing)
                {
                    Release();
                }

                if (triggerValue > 0.5f)
                {
                    if (!isGrabbing)
                    {
                        if (targetRigidbody != null)
                        {
                            lineRenderer.enabled = true;
                            lineRenderer.SetPosition(0, gunPoint.position);
                            lineRenderer.SetPosition(1, hitPoint);
                        }
                        else
                        {
                            lineRenderer.enabled = false;
                        }
                    }
                }
                else if (!isGrabbing)
                {
                    lineRenderer.enabled = false;
                }
            }
            else
            {
                rb.isKinematic = false;
                lineRenderer.enabled = false;
                if (isGrabbing)
                {
                    Release();
                }
            }
        }

        private void TryGrab()
        {
            Ray ray = new Ray(gunPoint.position, gunPoint.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
            {
                Rigidbody rb = hit.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic)
                {
                    grabbedRigidbody = rb;
                    grabbedRigidbody.useGravity = false;
                    grabOffset = hit.point - rb.position;
                    isGrabbing = true;
                    isFrozen = false;
                    if (sfxSource != null) sfxSource.PlayOneShot(grab);
                }
            }
        }

        private void MoveObject()
        {
            if (isFrozen) return;
            Vector3 targetPos = gunPoint.position + gunPoint.forward * holdDistance - grabOffset;
            Vector3 direction = targetPos - grabbedRigidbody.position;
            grabbedRigidbody.velocity = direction * moveSpeed;
        }

        private void Release()
        {
            if (grabbedRigidbody != null)
            {
                grabbedRigidbody.useGravity = true;
                if (isFrozen)
                {
                    grabbedRigidbody.isKinematic = false;
                    isFrozen = false;
                }
                grabbedRigidbody = null;
            }
            isGrabbing = false;
        }

        private void FreezeObject()
        {
            if (grabbedRigidbody != null && !isFrozen)
            {
                grabbedRigidbody.velocity = Vector3.zero;
                grabbedRigidbody.angularVelocity = Vector3.zero;
                grabbedRigidbody.isKinematic = true;
                isFrozen = true;
                if (freezeParticles != null) freezeParticles.Play();
                if (sfxSource != null) sfxSource.PlayOneShot(freeze);
            }
        }

        private void UnfreezeObject()
        {
            if (grabbedRigidbody != null && isFrozen)
            {
                grabbedRigidbody.isKinematic = false;
                isFrozen = false;
                if (unfreezeParticles != null) unfreezeParticles.Play();
                if (sfxSource != null) sfxSource.PlayOneShot(unfreeze);
            }
        }

        private void DrawLine()
        {
            lineRenderer.enabled = true;
            lineRenderer.SetPosition(0, gunPoint.position);
            lineRenderer.SetPosition(1, grabbedRigidbody.position + grabOffset);
        }
    }
}
