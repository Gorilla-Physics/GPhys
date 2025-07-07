using GorillaLocomotion;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects.Vehicles
{
    public class ScoutCar : MonoBehaviour
    {
        public WheelCollider frontLeftWheel;
        public WheelCollider frontRightWheel;
        public WheelCollider rearLeftWheel;
        public WheelCollider rearRightWheel;

        public Transform frontLeftWheelTransform;
        public Transform frontRightWheelTransform;
        public Transform rearLeftWheelTransform;
        public Transform rearRightWheelTransform;

        public Transform seatTransform;
        public AudioSource engineAudio;
        public float motorTorque = 2500f;
        public float maxSteerAngle = 35f;

        private bool isPlayerControlling;
        private float currentSpeed;
        private float steerInput;
        private float motorInput;

        public Transform steeringWheel;

        private Vector3 lastValidPosition;

        private void FixedUpdate()
        {
            float forward = 0f;
            float turn = 0f;

            var inputPoller = ControllerInputPoller.instance;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;

            if (isPlayerControlling)
            {
                var mainCamera = Camera.main;
                if (mainCamera != null && GTPlayer.Instance != null)
                {
                    Vector3 headOffset = mainCamera.transform.position - GTPlayer.Instance.transform.position;
                    Vector3 seatHeadPosition = seatTransform.position - headOffset;
                    GTPlayer.Instance.transform.position = seatHeadPosition;
                    GTPlayer.Instance.lastHeadPosition = seatHeadPosition;
                }
                else if (GTPlayer.Instance != null)
                {
                    GTPlayer.Instance.transform.position = seatTransform.position;
                    GTPlayer.Instance.lastHeadPosition = seatTransform.position;
                }
                if (GTPlayer.Instance != null)
                {
                    GTPlayer.Instance.turnParent.transform.rotation = seatTransform.rotation;
                    GTPlayer.Instance.DoLaunch(Vector3.zero);
                }

                if (inputPoller != null)
                {
                    forward = inputPoller.rightControllerPrimary2DAxis.y;
                    turn = inputPoller.rightControllerPrimary2DAxis.x;
                }

                if (keyboard != null)
                {
                    if (keyboard.wKey.isPressed) forward += 1f;
                    if (keyboard.sKey.isPressed) forward -= 1f;
                    if (keyboard.aKey.isPressed) turn -= 1f;
                    if (keyboard.dKey.isPressed) turn += 1f;
                }

                steerInput = Mathf.Clamp(turn, -1f, 1f);
                motorInput = Mathf.Clamp(forward, -1f, 1f);

                ApplyWheelPhysics();

                if (engineAudio != null)
                {
                    currentSpeed = (frontLeftWheel.rpm + frontRightWheel.rpm + rearLeftWheel.rpm + rearRightWheel.rpm) / 4f;
                    engineAudio.pitch = Mathf.Lerp(0.7f, 1.7f, Mathf.Abs(currentSpeed) / 120f);
                    if (!engineAudio.isPlaying)
                        engineAudio.Play();
                }

                if (inputPoller != null && inputPoller.rightControllerSecondaryButton ||
                    keyboard != null && keyboard.mKey.wasPressedThisFrame)
                {
                    OnPlayerExit();
                }
            }
            else
            {

                if (!GPhysGorTag.isInVehicle)
                {
                    if (inputPoller != null && inputPoller.rightGrab ||
                        keyboard != null && keyboard.enterKey.wasPressedThisFrame)
                    {
                        if (GorillaTagger.Instance != null && GorillaTagger.Instance.bodyCollider != null &&
                            Vector3.Distance(GorillaTagger.Instance.bodyCollider.transform.position, transform.position) < 6f)
                        {
                            OnPlayerEnter();
                        }
                    }
                }
            }

            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 50f))
            {
                lastValidPosition = transform.position;
            }

            PreventFlipping();

            UpdateWheelVisuals();
        }

        private void ApplyWheelPhysics()
        {
            frontLeftWheel.steerAngle = steerInput * maxSteerAngle;
            frontRightWheel.steerAngle = steerInput * maxSteerAngle;

            rearLeftWheel.motorTorque = motorInput * motorTorque;
            rearRightWheel.motorTorque = motorInput * motorTorque;

            float brake = isPlayerControlling && Mathf.Abs(motorInput) < 0.1f ? 1000f : 0f;
            frontLeftWheel.brakeTorque = brake;
            frontRightWheel.brakeTorque = brake;
            rearLeftWheel.brakeTorque = 0f;
            rearRightWheel.brakeTorque = 0f;
        }

        public void SetupWheelCollider(WheelCollider wheel)
        {
            if (wheel == null) return;
            var spring = wheel.suspensionSpring;
            spring.spring = 35000f;
            spring.damper = 2500f;
            spring.targetPosition = 0.4f;
            wheel.suspensionSpring = spring;
            wheel.suspensionDistance = 0.35f;
            wheel.forceAppPointDistance = 0.1f;
            wheel.mass = 40f;
            wheel.wheelDampingRate = 1.5f;
            wheel.sidewaysFriction = SetupFriction(wheel.sidewaysFriction, 2.5f, 0.8f, 0.5f, 0.2f);
            wheel.forwardFriction = SetupFriction(wheel.forwardFriction, 2.0f, 0.7f, 0.5f, 0.2f);
        }

        private WheelFrictionCurve SetupFriction(WheelFrictionCurve friction, float extremum, float extremumSlip, float asymptote, float asymptoteSlip)
        {
            friction.extremumValue = extremum;
            friction.extremumSlip = extremumSlip;
            friction.asymptoteValue = asymptote;
            friction.asymptoteSlip = asymptoteSlip;
            friction.stiffness = 1.2f;
            return friction;
        }

        public Quaternion rotationLast;

        public void OnPlayerEnter()
        {
            GPhysGorTag.isInVehicle = true;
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

            if (engineAudio != null)
                engineAudio.Play();
        }

        public void OnPlayerExit()
        {
            GPhysGorTag.isInVehicle = false;
            isPlayerControlling = false;
            if (engineAudio != null)
                engineAudio.Stop();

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

            if (GTPlayer.Instance != null && seatTransform != null)
            {
                Camera mainCamera = Camera.main;
                Vector3 exitDirection = -seatTransform.right;
                if (mainCamera != null)
                {
                    Vector3 camRight = mainCamera.transform.right;
                    Vector3 toLeft = -seatTransform.right;
                    Vector3 toRight = seatTransform.right;

                    float leftDot = Vector3.Dot(camRight, toLeft);
                    float rightDot = Vector3.Dot(camRight, toRight);
                    exitDirection = leftDot > rightDot ? toLeft : toRight;
                }

                Vector3 exitOffset = exitDirection.normalized * 2f;
                Vector3 exitPosition = seatTransform.position + exitOffset + Vector3.up * 0.5f;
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
                var rb = GetComponent<Rigidbody>();
                if (rb != null)
                    rb.angularVelocity = Vector3.zero;
            }
        }

        private void UpdateWheelVisuals()
        {
            UpdateWheelVisual(frontLeftWheel, frontLeftWheelTransform);
            UpdateWheelVisual(frontRightWheel, frontRightWheelTransform);
            UpdateWheelVisual(rearLeftWheel, rearLeftWheelTransform);
            UpdateWheelVisual(rearRightWheel, rearRightWheelTransform);
        }

        private void UpdateWheelVisual(WheelCollider collider, Transform wheelTransform)
        {
            if (collider == null || wheelTransform == null)
                return;

            Vector3 pos;
            Quaternion quat;
            collider.GetWorldPose(out pos, out quat);

            wheelTransform.rotation = quat;

            if (collider == frontLeftWheel || collider == frontRightWheel)
            {
                var parent = wheelTransform.parent;
                if (parent != null)
                {
                    Vector3 localEuler = parent.localEulerAngles;
                    localEuler.y = steerInput * maxSteerAngle;
                    parent.localEulerAngles = localEuler;
                }
            }
        }
    }
}
