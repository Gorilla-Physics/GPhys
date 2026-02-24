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

using GorillaLocomotion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types.Objects.Vehicles
{
    public class AirboatController : MonoBehaviour
    {
        public Rigidbody rb;
        public AudioSource audioSource;
        public float enginePower = 4000f;
        public float turnPower = 100f;
        public float hoverHeight = 0.8f;
        public float hoverForce = 300f;

        private bool isPlayerControlling;
        private Vector3 lastValidPosition;
        private float currentSpeed;

        public Transform seat;

        private bool isOnWater;

        public float buoyancyPointOffset = 1.5f;
        private float originalDrag = 0.2f;
        private float originalAngularDrag = 0.2f;
        private bool hasStoredOriginalDrag = false;

        private void FixedUpdate()
        {
            ApplyHoverForce();

            float forward = 0f;
            float turn = 0f;

            var inputPoller = ControllerInputPoller.instance;
            var keyboard = Keyboard.current;

            if (isPlayerControlling)
            {
                var mainCamera = Camera.main;
                if (mainCamera != null && GTPlayer.Instance != null)
                {
                    Vector3 headOffset = mainCamera.transform.position - GTPlayer.Instance.transform.position;
                    Vector3 seatHeadPosition = seat.position - headOffset;
                    GTPlayer.Instance.transform.position = seatHeadPosition;
                    GTPlayer.Instance.lastHeadPosition = seatHeadPosition;
                }
                else if (GTPlayer.Instance != null)
                {
                    GTPlayer.Instance.transform.position = seat.position;
                    GTPlayer.Instance.lastHeadPosition = seat.position;
                    Debug.Log("bro");
                }
                if (GTPlayer.Instance != null)
                {
                    GTPlayer.Instance.turnParent.transform.rotation = seat.rotation;
                    GTHealth.Instance.DoLaunch(Vector3.zero);
                }
                else
                {
                    Debug.LogWarning("[AirboatController] GTPlayer instance is null, cannot set position and rotation.");
                }

                if (currentSpeed > 1f)
                {
                    EZBHaptic.GPhysHaptics.PlayVehicleHaptic("airboat", "hover");
                }

                if (inputPoller != null)
                {
                    forward = inputPoller.rightControllerPrimary2DAxis.y * 10;
                    turn = inputPoller.rightControllerPrimary2DAxis.x * 10;
                }

                if (keyboard != null)
                {
                    if (keyboard.wKey.isPressed) forward += 10f;
                    if (keyboard.sKey.isPressed) forward -= 10f;
                    if (keyboard.aKey.isPressed) turn -= 10f;
                    if (keyboard.dKey.isPressed) turn += 10f;
                }

                rb.AddForce(transform.forward * forward * enginePower * 3 * Time.fixedDeltaTime);
                rb.AddTorque(transform.up * turn * turnPower * 50f * Time.fixedDeltaTime);

                currentSpeed = rb.velocity.magnitude;

                if (audioSource != null)
                {
                    audioSource.pitch = Mathf.Lerp(0.5f, 1.5f, currentSpeed);

                    if (!audioSource.isPlaying)
                    {
                        audioSource.Play();
                    }
                }

                if (inputPoller != null && inputPoller.rightControllerSecondaryButton ||
                    keyboard != null && keyboard.mKey.wasPressedThisFrame)
                {
                    OnPlayerExit();
                }
            }
            else
            {
                if (inputPoller != null && inputPoller.rightGrab ||
                    keyboard != null && keyboard.enterKey.wasPressedThisFrame)
                {
                    Debug.Log("[AirboatController] Player is trying to enter the airboat.");
                    if (GorillaTagger.Instance != null && GorillaTagger.Instance.bodyCollider != null &&
                        Vector3.Distance(GorillaTagger.Instance.bodyCollider.transform.position, transform.position) < 6f)
                    {
                        OnPlayerEnter();
                    }
                }
            }

            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 50f))
            {
                lastValidPosition = transform.position;
            }

            PreventFlipping();
        }

        public void Update()
        {
            DetectWater();
        }

        private void ApplyHoverForce()
        {
            if (isOnWater) return;

            Ray ray = new Ray(transform.position, -transform.up);
            if (Physics.Raycast(ray, out RaycastHit hit, hoverHeight))
            {
                float proportionalHeight = (hoverHeight - hit.distance) / hoverHeight;
                Vector3 force = transform.up * proportionalHeight * hoverForce;
                rb.AddForceAtPosition(force, transform.position);
            }
        }

        private void DetectWater()
        {
            Vector3 position = transform.position;

            Vector3[] buoyancyPoints = new Vector3[]
            {
                position + transform.forward * buoyancyPointOffset + transform.right * buoyancyPointOffset,
                position + transform.forward * buoyancyPointOffset - transform.right * buoyancyPointOffset,
                position - transform.forward * buoyancyPointOffset + transform.right * buoyancyPointOffset,
                position - transform.forward * buoyancyPointOffset - transform.right * buoyancyPointOffset
            };

            GPhysWaterVolume[] waterVolumes = Plugin.Instance.allWaterVolumes.ToArray();

            bool wasOnWater = isOnWater;
            isOnWater = false;
            int pointsInWater = 0;

            for (int p = 0; p < buoyancyPoints.Length; p++)
            {
                Vector3 buoyancyPoint = buoyancyPoints[p];
                float buoyancyPointY = buoyancyPoint.y;

                float closestWaterSurfaceY = float.MinValue;
                bool foundWaterAtPoint = false;

                for (int i = 0; i < waterVolumes.Length; i++)
                {
                    var water = waterVolumes[i];

                    if (!water.IsPointInsideXZ(buoyancyPoint))
                        continue;

                    float surfaceY = water.GetSurfaceY();
                    float depth = surfaceY - buoyancyPointY;

                    if (depth > 0f && surfaceY > closestWaterSurfaceY)
                    {
                        closestWaterSurfaceY = surfaceY;
                        foundWaterAtPoint = true;
                    }
                }

                if (foundWaterAtPoint)
                {
                    isOnWater = true;
                    pointsInWater++;

                    float depth = closestWaterSurfaceY - buoyancyPointY;
                    float buoyancy = Mathf.Clamp(depth / hoverHeight, 0f, 1f) * (hoverForce * 0.25f);

                    Vector3 pointVelocity = rb.GetPointVelocity(buoyancyPoint);
                    float damping = -pointVelocity.y * 8f;

                    Vector3 force = Vector3.up * (buoyancy + damping);
                    rb.AddForceAtPosition(force, buoyancyPoint, ForceMode.Acceleration);
                }
            }

            if (isOnWater && pointsInWater > 0)
            {
                float waterDragMultiplier = Mathf.Lerp(1f, 3f, pointsInWater / 4f);
                rb.drag = originalDrag * waterDragMultiplier;
                rb.angularDrag = originalAngularDrag * (waterDragMultiplier * 1.5f);
            }
            else if (!isOnWater && wasOnWater)
            {
                rb.drag = originalDrag;
                rb.angularDrag = originalAngularDrag;
            }
        }

        public Quaternion rotationLast;

        public void OnPlayerEnter()
        {
            if (!ModdingLockedMeasures.isInModdedLobby)
            {
                Debug.Log("Non Modded lobbies are not allowed to use vehicles.");
                return;
            }

            isPlayerControlling = true;
            rotationLast = GTPlayer.Instance.turnParent.transform.rotation;

            foreach (GameObject cosmetic in VRRig.LocalRig.cosmetics)
            {
                cosmetic.GetComponentInChildren<Renderer>().enabled = false;
                cosmetic.GetComponent<Renderer>().enabled = true;
            }
            VRRig.LocalRig.bodyRenderer.enabled = false;
            VRRig.LocalRig.faceSkin.enabled = false;
            VRRig.LocalRig.mainSkin.enabled = false;

            if (audioSource != null)
                audioSource.Play();
        }

        public void OnPlayerExit()
        {
            isPlayerControlling = false;
            if (audioSource != null)
                audioSource.Stop();

            GTPlayer.Instance.turnParent.transform.rotation = rotationLast;
            GorillaTagger.Instance.rigidbody.isKinematic = false;

            foreach (GameObject cosmetic in VRRig.LocalRig.cosmetics)
            {
                cosmetic.GetComponentInChildren<Renderer>().enabled = transform;
                cosmetic.GetComponent<Renderer>().enabled = false;
            }
            VRRig.LocalRig.bodyRenderer.enabled = true;
            VRRig.LocalRig.faceSkin.enabled = true;
            VRRig.LocalRig.mainSkin.enabled = true;

            if (GTPlayer.Instance != null && seat != null)
            {
                Camera mainCamera = Camera.main;
                Vector3 exitDirection = -seat.right;
                if (mainCamera != null)
                {
                    Vector3 camRight = mainCamera.transform.right;
                    Vector3 toLeft = -seat.right;
                    Vector3 toRight = seat.right;

                    float leftDot = Vector3.Dot(camRight, toLeft);
                    float rightDot = Vector3.Dot(camRight, toRight);
                    exitDirection = leftDot > rightDot ? toLeft : toRight;
                }

                Vector3 exitOffset = exitDirection.normalized * 2f;

                Vector3 exitPosition = seat.position + exitOffset + Vector3.up * 0.5f;
                GTPlayer.Instance.transform.position = exitPosition;
            }
        }

        private void PreventFlipping()
        {
            Vector3 euler = transform.eulerAngles;
            if (Mathf.Abs(Mathf.DeltaAngle(euler.z, 180f)) < 10f)
            {
                euler.z = 0f;
                transform.eulerAngles = euler;
                rb.angularVelocity = Vector3.zero;
            }
        }
    }
}
