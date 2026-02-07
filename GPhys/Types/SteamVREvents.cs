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
