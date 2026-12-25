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

        // last thing the eyes said
        private CommandDataServerGazeDataResult m_cachedGazeData;
        private bool m_hasValidGazeData = false;

        private Dictionary<EVRControllerType, bool> m_controllerEffectStates = new Dictionary<EVRControllerType, bool>();

        // events
        public event Action OnConnected;
        public event Action OnDisconnected;
        public event Action<CommandDataServerGazeDataResult> OnEyeTrackingDataReceived;
        #endregion

        #region Properties
        public bool IsConnected => m_isConnected && m_ipcClient != null && !m_ipcClient.didFail;

        public bool IsEyeTrackingActive => m_eyeTrackingEnabled && IsConnected && m_hasValidGazeData;

        public CommandDataServerGazeDataResult LatestEyeTrackingData => m_cachedGazeData;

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
                Log.Error($"[PSVR2Lib] Failed to initialize PSVR2 connection: {ex.Message}");
            }
        }
        #endregion

        #region Connection Management
        public bool ConnectToPSVR2()
        {
            if (m_ipcClient == null)
            {
                Log.Warn("[PSVR2Lib] No PSVR2 IPC client (PSVR2 Toolkit isn't running); skipping PSVR2.");
                return false;
            }

            bool success = m_ipcClient.Start();
            m_isConnected = success;

            if (success)
            {
                Log.Info("[PSVR2Lib] Successfully connected to PSVR2");
                OnConnected?.Invoke();
            }
            else
            {
                Log.Warn("[PSVR2Lib] Failed to connect to PSVR2");
            }

            return success;
        }

        public void DisconnectFromPSVR2()
        {
            if (m_ipcClient != null)
            {
                m_ipcClient.Stop();
                m_isConnected = false;
                m_eyeTrackingEnabled = false;
                m_hasValidGazeData = false;

                Log.Info("[PSVR2Lib] Disconnected from PSVR2");
                OnDisconnected?.Invoke();
            }
        }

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
        public void EnableEyeTracking()
        {
            if (!IsConnected)
            {
                Log.Warn("[PSVR2Lib] Cannot enable eye tracking - not connected to PSVR2");
                return;
            }

            m_eyeTrackingEnabled = true;
            Log.Info("[PSVR2Lib] Eye tracking enabled");
        }

        public void DisableEyeTracking()
        {
            m_eyeTrackingEnabled = false;
            m_hasValidGazeData = false;
            Log.Info("[PSVR2Lib] Eye tracking disabled");
        }

        private void UpdateEyeTrackingData()
        {
            var gazeData = m_ipcClient.RequestEyeTrackingData();

            // is any of this usable
            bool hasValidLeftEye = gazeData.leftEye.isGazeOriginValid || gazeData.leftEye.isGazeDirValid;
            bool hasValidRightEye = gazeData.rightEye.isGazeOriginValid || gazeData.rightEye.isGazeDirValid;

            if (hasValidLeftEye || hasValidRightEye)
            {
                m_cachedGazeData = gazeData;
                m_hasValidGazeData = true;
                OnEyeTrackingDataReceived?.Invoke(gazeData);
            }
        }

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
        public void DisableTriggerEffects(EVRControllerType controllerType)
        {
            if (!IsConnected) return;

            m_ipcClient.TriggerEffectDisable(controllerType);
            m_controllerEffectStates[controllerType] = false;

            Log.Info($"[PSVR2Lib] Disabled trigger effects for {controllerType} controller");
        }

        public void ApplyTriggerFeedback(EVRControllerType controllerType, byte position, byte strength)
        {
            if (!IsConnected) return;

            m_ipcClient.TriggerEffectFeedback(controllerType, position, strength);
            m_controllerEffectStates[controllerType] = strength > 0;
        }

        public void ApplyWeaponTriggerEffect(EVRControllerType controllerType, byte startPosition, byte endPosition, byte strength)
        {
            if (!IsConnected) return;

            m_ipcClient.TriggerEffectWeapon(controllerType, startPosition, endPosition, strength);
            m_controllerEffectStates[controllerType] = strength > 0;
        }

        public void ApplyTriggerVibration(EVRControllerType controllerType, byte position, byte amplitude, byte frequency)
        {
            if (!IsConnected) return;

            m_ipcClient.TriggerEffectVibration(controllerType, position, amplitude, frequency);
            m_controllerEffectStates[controllerType] = amplitude > 0;
        }

        public void ApplyMultiplePositionFeedback(EVRControllerType controllerType, byte[] strengthArray)
        {
            if (!IsConnected || strengthArray == null || strengthArray.Length != 10) return;

            m_ipcClient.TriggerEffectMultiplePositionFeedback(controllerType, strengthArray);
            m_controllerEffectStates[controllerType] = System.Array.Exists(strengthArray, s => s > 0);
        }

        public void ApplySlopeFeedback(EVRControllerType controllerType, byte startPosition, byte endPosition, byte startStrength, byte endStrength)
        {
            if (!IsConnected) return;

            m_ipcClient.TriggerEffectSlopeFeedback(controllerType, startPosition, endPosition, startStrength, endStrength);
            m_controllerEffectStates[controllerType] = startStrength > 0 || endStrength > 0;
        }

        public void ApplyMultiplePositionVibration(EVRControllerType controllerType, byte frequency, byte[] amplitudeArray)
        {
            if (!IsConnected || amplitudeArray == null || amplitudeArray.Length != 10) return;

            m_ipcClient.TriggerEffectMultiplePositionVibration(controllerType, frequency, amplitudeArray);
            m_controllerEffectStates[controllerType] = System.Array.Exists(amplitudeArray, a => a > 0);
        }

        public bool IsTriggerEffectActive(EVRControllerType controllerType)
        {
            return m_controllerEffectStates.ContainsKey(controllerType) && m_controllerEffectStates[controllerType];
        }

        public void DisableAllTriggerEffects()
        {
            DisableTriggerEffects(EVRControllerType.Both);
        }
        #endregion

        #region Utility Methods
        // claudes plan (sleepy version). who raised this api
        public static Vector3 GazeVectorToUnity(GazeVector3 gazeVector)
        {
            return new Vector3(gazeVector.x, gazeVector.y, gazeVector.z);
        }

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
