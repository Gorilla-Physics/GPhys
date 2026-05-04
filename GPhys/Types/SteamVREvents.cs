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
using Valve.VR;

namespace GPhys.Types
{
    public class SteamVREvents : MonoBehaviour
    {
        public static SteamVREvents Instance { get; private set; }

        public event Action OnInitialized;
        public event Action<int, bool> OnDeviceConnected;
        public event Action<bool> OnInputFocusChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            SteamVR_Events.Initialized.Listen(HandleInitialized);
            SteamVR_Events.DeviceConnected.Listen(HandleDeviceConnected);
            SteamVR_Events.InputFocus.Listen(HandleInputFocus);
        }

        private void OnDestroy()
        {
            SteamVR_Events.Initialized.Remove(HandleInitialized);
            SteamVR_Events.DeviceConnected.Remove(HandleDeviceConnected);
            SteamVR_Events.InputFocus.Remove(HandleInputFocus);
        }
        public static float GetHMDBattery()
        {
            if (OpenVR.System == null)
                return -1f;

            uint hmd = OpenVR.k_unTrackedDeviceIndex_Hmd;

            ETrackedPropertyError error = ETrackedPropertyError.TrackedProp_Success;

            float battery = OpenVR.System.GetFloatTrackedDeviceProperty(
                hmd,
                ETrackedDeviceProperty.Prop_DeviceBatteryPercentage_Float,
                ref error
            );

            if (error != ETrackedPropertyError.TrackedProp_Success)
                return -1f;

            return battery; 
        }
        private void HandleInitialized(bool ok)
        {
            OnInitialized?.Invoke();
            Debug.Log($"SteamVR Initialized: success={ok}");
        }

        private void HandleDeviceConnected(int index, bool connected)
        {
            OnDeviceConnected?.Invoke(index, connected);
            Debug.Log($"Device {index} connected={connected}");
        }

        private void HandleInputFocus(bool hasFocus)
        {
            OnInputFocusChanged?.Invoke(hasFocus);
            Debug.Log($"Input focus changed: {hasFocus}");
        }

        public void TriggerInitialized() => OnInitialized?.Invoke();
        public void TriggerDeviceConnected(int index, bool connected) => OnDeviceConnected?.Invoke(index, connected);
        public void TriggerInputFocusChanged(bool hasFocus) => OnInputFocusChanged?.Invoke(hasFocus);
    }
}
