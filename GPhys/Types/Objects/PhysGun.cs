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
    public class PhysGun : MonoBehaviour
    {
        public Transform gunPoint;
        public LineRenderer lineRenderer;
        public float maxDistance = 20f;
        public float holdDistance = 5f;
        public float moveSpeed = 10f;

        public AudioSource sfxSource;
        public AudioSource loopsfxSource;

        public bool hasPlayedOpenSound = false;
        public bool hasPlayedCloseSound = false;

        public ParticleSystem launchParticles;

        public bool isGrabbing = false;

        private Rigidbody grabbedRigidbody;
        private Vector3 grabOffset;

        private bool launchCooldownActive = false;
        private float launchCooldownTime = 4f;
        private float launchCooldownTimer = 0f;

        public void Update()
        {
            if (launchCooldownActive)
            {
                launchCooldownTimer -= Time.deltaTime;
                if (launchCooldownTimer <= 0f)
                {
                    launchCooldownActive = false;
                }
            }

            var devHoldable = gameObject.GetComponent<GPhysHoldable>();
            bool inHand = devHoldable.InHand;
            bool inLeftHand = devHoldable.InLeftHand;
            var rb = gameObject.GetComponent<Rigidbody>();

            if (inHand)
            {
                rb.isKinematic = true;
                float triggerValue = ControllerInputPoller.TriggerFloat(inLeftHand ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand);
                if (triggerValue > 0.5f && !isGrabbing && !launchCooldownActive)
                {
                    if (!hasPlayedOpenSound)
                    {
                        sfxSource.clip = Plugin.Instance.PhysGunSFX[3];
                        sfxSource.Play();

                        hasPlayedOpenSound = true;
                        hasPlayedCloseSound = false;
                    }
                    TryGrab();
                }
                else if (triggerValue < 0.5f && isGrabbing)
                {
                    if (!hasPlayedCloseSound)
                    {
                        sfxSource.clip = Plugin.Instance.PhysGunSFX[2];
                        sfxSource.Play();

                        loopsfxSource.Stop();

                        hasPlayedOpenSound = false;
                        hasPlayedCloseSound = true;
                    }
                    Release();
                }

                if (triggerValue > 0.5f && !launchCooldownActive)
                {
                    if (!hasPlayedOpenSound)
                    {
                        sfxSource.clip = Plugin.Instance.PhysGunSFX[3];
                        sfxSource.Play();

                        hasPlayedOpenSound = true;
                        hasPlayedCloseSound = false;
                    }
                }
                else if (triggerValue < 0.5f && !launchCooldownActive)
                {
                    if (!hasPlayedCloseSound)
                    {
                        sfxSource.clip = Plugin.Instance.PhysGunSFX[2];
                        sfxSource.Play();

                        loopsfxSource.Stop();

                        hasPlayedOpenSound = false;
                        hasPlayedCloseSound = true;
                    }
                }

                // Whoever is reading this, please forgive me for this thumbstick code.
                // I know it's not the best way to handle thumbstick input, but it works for now.
                // I am in debbuging hell right now.

                float thumbstickY = inLeftHand ? SteamVR_Actions.gorillaTag_LeftJoystick2DAxis.GetAxis(inLeftHand ? SteamVR_Input_Sources.LeftHand : SteamVR_Input_Sources.RightHand).y : SteamVR_Actions.gorillaTag_RightJoystick2DAxis.GetAxis(inLeftHand ? SteamVR_Input_Sources.LeftHand : SteamVR_Input_Sources.RightHand).y;
                if (thumbstickY != 0)
                {
                    holdDistance = Mathf.Clamp(holdDistance + thumbstickY * Time.deltaTime, 1f, 30f);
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

                if (isGrabbing)
                {
                    if (!loopsfxSource.isPlaying)
                    {
                        loopsfxSource.clip = Plugin.Instance.PhysGunSFX[8];
                        loopsfxSource.Play();
                    }
                    if ((inLeftHand ? ControllerInputPoller.instance.leftControllerSecondaryButton : ControllerInputPoller.instance.rightControllerSecondaryButton) && !launchCooldownActive)
                    {
                        LaunchObject();
                    }
                }
                else
                {
                    if (loopsfxSource.isPlaying)
                    {
                        loopsfxSource.Stop();
                    }
                }

                if (triggerValue > 0.5f && !launchCooldownActive)
                {
                    Ray ray = new Ray(gunPoint.position, gunPoint.forward);
                    if (!isGrabbing)
                    {
                        if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
                        {
                            lineRenderer.enabled = true;
                            lineRenderer.SetPosition(0, gunPoint.position);
                            lineRenderer.SetPosition(1, hit.point);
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
            if (launchCooldownActive)
                return;

            Ray ray = new Ray(gunPoint.position, gunPoint.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, maxDistance))
            {
                Rigidbody rb = hit.collider.attachedRigidbody;
                if (rb != null && !rb.isKinematic)
                {
                    if (!ModdingLockedMeasures.isInModdedLobby && rb.transform.root == GorillaTagger.Instance.transform.root)
                    {
                        return;
                    }

                    grabbedRigidbody = rb;
                    grabbedRigidbody.useGravity = false;
                    grabOffset = hit.point - rb.position;
                    isGrabbing = true;

                    if (grabbedRigidbody.transform.root.gameObject.GetComponent<CombineMine>())
                    {
                        grabbedRigidbody.transform.root.gameObject.GetComponent<CombineMine>().launchedByPhysGun = false;
                        grabbedRigidbody.transform.root.gameObject.GetComponent<CombineMine>().TryPickupPhysgun();
                    }
                    if (grabbedRigidbody.transform.root.gameObject.GetComponent<StriderBuster>() != null)
                    {
                        grabbedRigidbody.transform.root.gameObject.GetComponent<StriderBuster>().GrabbedByPlayer();
                    }
                }
            }
        }

        private void LaunchObject()
        {
            if (grabbedRigidbody != null)
            {
                Vector3 launchDirection = gunPoint.forward;
                float launchForce = 270f;

                grabbedRigidbody.useGravity = true;
                grabbedRigidbody.velocity = Vector3.zero;
                grabbedRigidbody.AddForce(launchDirection * launchForce, ForceMode.Impulse);

                if (grabbedRigidbody.transform.root.gameObject.GetComponent<ExplosiveObject>() != null)
                {
                    grabbedRigidbody.transform.root.gameObject.GetComponent<ExplosiveObject>().destructOnTouch = true;
                }

                if(grabbedRigidbody.transform.root.gameObject.GetComponent<CombineMine>())
                {
                    grabbedRigidbody.transform.root.gameObject.GetComponent<CombineMine>().launchedByPhysGun = true;
                }

                if (grabbedRigidbody.transform.root.gameObject.GetComponent<StriderBuster>() != null)
                {
                    grabbedRigidbody.transform.root.gameObject.GetComponent<StriderBuster>().launchedByPlayer = true;
                }

                Release();

                launchParticles.Play();

                grabbedRigidbody = null;
                isGrabbing = false;

                if (sfxSource != null)
                {
                    sfxSource.clip = Plugin.Instance.PhysGunSFX[9];
                    sfxSource.Play();
                }

                launchCooldownActive = true;
                launchCooldownTimer = launchCooldownTime;
            }
        }

        private void MoveObject()
        {
            Vector3 targetPos = gunPoint.position + gunPoint.forward * holdDistance - grabOffset;
            Vector3 direction = targetPos - grabbedRigidbody.position;
            grabbedRigidbody.velocity = direction * moveSpeed;
        }

        private void Release()
        {
            if (grabbedRigidbody.transform.root.gameObject.GetComponent<CombineMine>())
            {
                grabbedRigidbody.transform.root.gameObject.GetComponent<CombineMine>().TryDropPhysgun();
            }

            if (grabbedRigidbody.transform.root.gameObject.GetComponent<StriderBuster>() != null)
            {
                grabbedRigidbody.transform.root.gameObject.GetComponent<StriderBuster>().ReleasedByPlayer();
            }

            if (grabbedRigidbody != null)
            {
                grabbedRigidbody.useGravity = true;
                grabbedRigidbody = null;
            }

            isGrabbing = false;
        }

        private void DrawLine()
        {
            lineRenderer.enabled = true;
            lineRenderer.SetPosition(0, gunPoint.position);
            lineRenderer.SetPosition(1, grabbedRigidbody.position + grabOffset);
        }
    }
}
