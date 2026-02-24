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
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.PSVR2
{
    public class PSVR2Lib : Singleton<PSVR2Lib>
    {
        #region Fields
        private IpcClient m_ipcClient;
        private bool m_isConnected = false;
        private bool m_eyeTrackingEnabled = false;

        // Eye tracking data cache
        private CommandDataServerGazeDataResult m_cachedGazeData;
        private bool m_hasValidGazeData = false;

        // Controller vibration state
        private Dictionary<EVRControllerType, bool> m_controllerEffectStates = new Dictionary<EVRControllerType, bool>();

        // Events
        public event Action OnConnected;
        public event Action OnDisconnected;
        public event Action<CommandDataServerGazeDataResult> OnEyeTrackingDataReceived;
        #endregion

        #region Properties
        /// <summary>
        /// Gets whether the PSVR2 client is connected and running
        /// </summary>
        public bool IsConnected => m_isConnected && m_ipcClient != null && !m_ipcClient.didFail;

        /// <summary>
        /// Gets whether eye tracking is currently enabled and providing data
        /// </summary>
        public bool IsEyeTrackingActive => m_eyeTrackingEnabled && IsConnected && m_hasValidGazeData;

        /// <summary>
        /// Gets the latest eye tracking data
        /// </summary>
        public CommandDataServerGazeDataResult LatestEyeTrackingData => m_cachedGazeData;

        /// <summary>
        /// Gets whether valid eye tracking data is available
        /// </summary>
        public bool HasValidEyeTrackingData => m_hasValidGazeData;
        #endregion

        #region Unity Lifecycle
        protected override void Awake()
        {
            base.Awake();
            InitializeControllerStates();
        }

        private void Start()
        {
            InitializePSVR2Connection();
        }

        private void Update()
        {
            if (m_eyeTrackingEnabled && IsConnected)
            {
                UpdateEyeTrackingData();
            }
        }

        private void OnDestroy()
        {
            DisconnectFromPSVR2();
        }
        #endregion

        #region Initialization
        private void InitializeControllerStates()
        {
            m_controllerEffectStates[EVRControllerType.Left] = false;
            m_controllerEffectStates[EVRControllerType.Right] = false;
            m_controllerEffectStates[EVRControllerType.Both] = false;
        }

        private void InitializePSVR2Connection()
        {
            try
            {
                m_ipcClient = IpcClient.Instance();
                ConnectToPSVR2();
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PSVR2Lib] Failed to initialize PSVR2 connection: {ex.Message}");
            }
        }
        #endregion

        #region Connection Management
        /// <summary>
        /// Attempts to connect to the PSVR2 IPC server
        /// </summary>
        /// <returns>True if connection was successful</returns>
        public bool ConnectToPSVR2()
        {
            if (m_ipcClient == null)
            {
                Debug.LogError("[PSVR2Lib] IPC client is null. Cannot connect.");
                return false;
            }

            bool success = m_ipcClient.Start();
            m_isConnected = success;

            if (success)
            {
                Debug.Log("[PSVR2Lib] Successfully connected to PSVR2");
                OnConnected?.Invoke();
            }
            else
            {
                Debug.LogWarning("[PSVR2Lib] Failed to connect to PSVR2");
            }

            return success;
        }

        /// <summary>
        /// Disconnects from the PSVR2 IPC server
        /// </summary>
        public void DisconnectFromPSVR2()
        {
            if (m_ipcClient != null)
            {
                m_ipcClient.Stop();
                m_isConnected = false;
                m_eyeTrackingEnabled = false;
                m_hasValidGazeData = false;

                Debug.Log("[PSVR2Lib] Disconnected from PSVR2");
                OnDisconnected?.Invoke();
            }
        }

        /// <summary>
        /// Attempts to reconnect to PSVR2 if disconnected
        /// </summary>
        public bool TryReconnect()
        {
            if (!IsConnected)
            {
                return ConnectToPSVR2();
            }
            return true;
        }
        #endregion

        #region Eye Tracking
        /// <summary>
        /// Enables eye tracking data collection
        /// </summary>
        public void EnableEyeTracking()
        {
            if (!IsConnected)
            {
                Debug.LogWarning("[PSVR2Lib] Cannot enable eye tracking - not connected to PSVR2");
                return;
            }

            m_eyeTrackingEnabled = true;
            Debug.Log("[PSVR2Lib] Eye tracking enabled");
        }

        /// <summary>
        /// Disables eye tracking data collection
        /// </summary>
        public void DisableEyeTracking()
        {
            m_eyeTrackingEnabled = false;
            m_hasValidGazeData = false;
            Debug.Log("[PSVR2Lib] Eye tracking disabled");
        }

        /// <summary>
        /// Updates eye tracking data from the IPC client
        /// </summary>
        private void UpdateEyeTrackingData()
        {
            var gazeData = m_ipcClient.RequestEyeTrackingData();

            // Check if we have valid data
            bool hasValidLeftEye = gazeData.leftEye.isGazeOriginValid || gazeData.leftEye.isGazeDirValid;
            bool hasValidRightEye = gazeData.rightEye.isGazeOriginValid || gazeData.rightEye.isGazeDirValid;

            if (hasValidLeftEye || hasValidRightEye)
            {
                m_cachedGazeData = gazeData;
                m_hasValidGazeData = true;
                OnEyeTrackingDataReceived?.Invoke(gazeData);
            }
        }

        /// <summary>
        /// Gets the combined gaze direction from both eyes
        /// </summary>
        /// <returns>Combined gaze direction as Unity Vector3</returns>
        public Vector3 GetCombinedGazeDirection()
        {
            if (!HasValidEyeTrackingData)
                return Vector3.forward;

            Vector3 leftGaze = Vector3.zero;
            Vector3 rightGaze = Vector3.zero;
            int validEyes = 0;

            if (m_cachedGazeData.leftEye.isGazeDirValid)
            {
                leftGaze = new Vector3(
                    m_cachedGazeData.leftEye.gazeDirNorm.x,
                    m_cachedGazeData.leftEye.gazeDirNorm.y,
                    m_cachedGazeData.leftEye.gazeDirNorm.z
                );
                validEyes++;
            }

            if (m_cachedGazeData.rightEye.isGazeDirValid)
            {
                rightGaze = new Vector3(
                    m_cachedGazeData.rightEye.gazeDirNorm.x,
                    m_cachedGazeData.rightEye.gazeDirNorm.y,
                    m_cachedGazeData.rightEye.gazeDirNorm.z
                );
                validEyes++;
            }

            if (validEyes == 0)
                return Vector3.forward;

            return ((leftGaze + rightGaze) / validEyes).normalized;
        }

        /// <summary>
        /// Gets the average pupil diameter from both eyes
        /// </summary>
        /// <returns>Average pupil diameter in millimeters</returns>
        public float GetAveragePupilDiameter()
        {
            if (!HasValidEyeTrackingData)
                return 0f;

            float totalDiameter = 0f;
            int validEyes = 0;

            if (m_cachedGazeData.leftEye.isPupilDiaValid)
            {
                totalDiameter += m_cachedGazeData.leftEye.pupilDiaMm;
                validEyes++;
            }

            if (m_cachedGazeData.rightEye.isPupilDiaValid)
            {
                totalDiameter += m_cachedGazeData.rightEye.pupilDiaMm;
                validEyes++;
            }

            return validEyes > 0 ? totalDiameter / validEyes : 0f;
        }

        /// <summary>
        /// Checks if either eye is blinking
        /// </summary>
        /// <returns>True if either eye is detected as blinking</returns>
        public bool IsBlinking()
        {
            if (!HasValidEyeTrackingData)
                return false;

            bool leftBlink = m_cachedGazeData.leftEye.isBlinkValid && m_cachedGazeData.leftEye.blink;
            bool rightBlink = m_cachedGazeData.rightEye.isBlinkValid && m_cachedGazeData.rightEye.blink;

            return leftBlink || rightBlink;
        }
        #endregion

        #region Controller Haptics and Trigger Effects
        /// <summary>
        /// Disables all trigger effects on the specified controller
        /// </summary>
        /// <param name="controllerType">Which controller(s) to disable effects on</param>
        public void DisableTriggerEffects(EVRControllerType controllerType)
        {
            if (!IsConnected) return;

            m_ipcClient.TriggerEffectDisable(controllerType);
            m_controllerEffectStates[controllerType] = false;

            Debug.Log($"[PSVR2Lib] Disabled trigger effects for {controllerType} controller");
        }

        /// <summary>
        /// Applies simple feedback effect to controller trigger
        /// </summary>
        /// <param name="controllerType">Which controller to apply effect to</param>
        /// <param name="position">Position on trigger (0-255)</param>
        /// <param name="strength">Strength of effect (0-255)</param>
        public void ApplyTriggerFeedback(EVRControllerType controllerType, byte position, byte strength)
        {
            if (!IsConnected) return;

            m_ipcClient.TriggerEffectFeedback(controllerType, position, strength);
            m_controllerEffectStates[controllerType] = strength > 0;
        }

        /// <summary>
        /// Applies weapon-style trigger effect (resistance between two positions)
        /// </summary>
        /// <param name="controllerType">Which controller to apply effect to</param>
        /// <param name="startPosition">Start position (0-255)</param>
        /// <param name="endPosition">End position (0-255)</param>
        /// <param name="strength">Strength of effect (0-255)</param>
        public void ApplyWeaponTriggerEffect(EVRControllerType controllerType, byte startPosition, byte endPosition, byte strength)
        {
            if (!IsConnected) return;

            m_ipcClient.TriggerEffectWeapon(controllerType, startPosition, endPosition, strength);
            m_controllerEffectStates[controllerType] = strength > 0;
        }

        /// <summary>
        /// Applies vibration effect to controller trigger
        /// </summary>
        /// <param name="controllerType">Which controller to apply effect to</param>
        /// <param name="position">Position on trigger (0-255)</param>
        /// <param name="amplitude">Vibration amplitude (0-255)</param>
        /// <param name="frequency">Vibration frequency (0-255)</param>
        public void ApplyTriggerVibration(EVRControllerType controllerType, byte position, byte amplitude, byte frequency)
        {
            if (!IsConnected) return;

            m_ipcClient.TriggerEffectVibration(controllerType, position, amplitude, frequency);
            m_controllerEffectStates[controllerType] = amplitude > 0;
        }

        /// <summary>
        /// Applies multiple position feedback effect
        /// </summary>
        /// <param name="controllerType">Which controller to apply effect to</param>
        /// <param name="strengthArray">Array of 10 strength values for different positions</param>
        public void ApplyMultiplePositionFeedback(EVRControllerType controllerType, byte[] strengthArray)
        {
            if (!IsConnected || strengthArray == null || strengthArray.Length != 10) return;

            m_ipcClient.TriggerEffectMultiplePositionFeedback(controllerType, strengthArray);
            m_controllerEffectStates[controllerType] = System.Array.Exists(strengthArray, s => s > 0);
        }

        /// <summary>
        /// Applies slope feedback effect (gradient between positions)
        /// </summary>
        /// <param name="controllerType">Which controller to apply effect to</param>
        /// <param name="startPosition">Start position (0-255)</param>
        /// <param name="endPosition">End position (0-255)</param>
        /// <param name="startStrength">Start strength (0-255)</param>
        /// <param name="endStrength">End strength (0-255)</param>
        public void ApplySlopeFeedback(EVRControllerType controllerType, byte startPosition, byte endPosition, byte startStrength, byte endStrength)
        {
            if (!IsConnected) return;

            m_ipcClient.TriggerEffectSlopeFeedback(controllerType, startPosition, endPosition, startStrength, endStrength);
            m_controllerEffectStates[controllerType] = startStrength > 0 || endStrength > 0;
        }

        /// <summary>
        /// Applies multiple position vibration effect
        /// </summary>
        /// <param name="controllerType">Which controller to apply effect to</param>
        /// <param name="frequency">Vibration frequency (0-255)</param>
        /// <param name="amplitudeArray">Array of 10 amplitude values for different positions</param>
        public void ApplyMultiplePositionVibration(EVRControllerType controllerType, byte frequency, byte[] amplitudeArray)
        {
            if (!IsConnected || amplitudeArray == null || amplitudeArray.Length != 10) return;

            m_ipcClient.TriggerEffectMultiplePositionVibration(controllerType, frequency, amplitudeArray);
            m_controllerEffectStates[controllerType] = System.Array.Exists(amplitudeArray, a => a > 0);
        }

        /// <summary>
        /// Checks if trigger effects are currently active on a controller
        /// </summary>
        /// <param name="controllerType">Controller to check</param>
        /// <returns>True if effects are active</returns>
        public bool IsTriggerEffectActive(EVRControllerType controllerType)
        {
            return m_controllerEffectStates.ContainsKey(controllerType) && m_controllerEffectStates[controllerType];
        }

        /// <summary>
        /// Disables all trigger effects on all controllers
        /// </summary>
        public void DisableAllTriggerEffects()
        {
            DisableTriggerEffects(EVRControllerType.Both);
        }
        #endregion

        #region Utility Methods
        /// <summary>
        /// Converts GazeVector3 to Unity Vector3
        /// </summary>
        /// <param name="gazeVector">PSVR2 gaze vector</param>
        /// <returns>Unity Vector3</returns>
        public static Vector3 GazeVectorToUnity(GazeVector3 gazeVector)
        {
            return new Vector3(gazeVector.x, gazeVector.y, gazeVector.z);
        }

        /// <summary>
        /// Gets a human-readable status string for debugging
        /// </summary>
        /// <returns>Status information string</returns>
        public string GetStatusString()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"PSVR2 Connected: {IsConnected}");
            sb.AppendLine($"Eye Tracking Enabled: {m_eyeTrackingEnabled}");
            sb.AppendLine($"Valid Gaze Data: {HasValidEyeTrackingData}");

            if (HasValidEyeTrackingData)
            {
                sb.AppendLine($"Left Eye Valid: {m_cachedGazeData.leftEye.isGazeDirValid}");
                sb.AppendLine($"Right Eye Valid: {m_cachedGazeData.rightEye.isGazeDirValid}");
                sb.AppendLine($"Blinking: {IsBlinking()}");
            }

            sb.AppendLine($"Left Controller Effects: {IsTriggerEffectActive(EVRControllerType.Left)}");
            sb.AppendLine($"Right Controller Effects: {IsTriggerEffectActive(EVRControllerType.Right)}");

            return sb.ToString();
        }
        #endregion
    }
}
