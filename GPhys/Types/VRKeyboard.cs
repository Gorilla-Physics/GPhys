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
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Valve.VR;

namespace GPhys.Types
{
    public class VRKeyboard : Singleton<VRKeyboard>
    {
        #region Events and Delegates

        public event Action<VRKeyboardEventArgs> OnTextInput;

        public event Action<VRKeyboardSession> OnKeyboardShown;

        public event Action<VRKeyboardSession> OnKeyboardClosed;

        public event Action<VRKeyboardSession> OnTextSubmitted;

        #endregion

        #region Private Fields

        private VRKeyboardSession _currentSession;
        private readonly Dictionary<string, VRKeyboardSession> _activeSessions = new();
        private bool _isInitialized;

        #endregion

        #region Public Properties

        public bool IsKeyboardVisible => _currentSession != null;

        public VRKeyboardSession CurrentSession => _currentSession;

        public int ActiveSessionCount => _activeSessions.Count;

        #endregion

        #region Lifecycle Methods

        protected override void Awake()
        {
            base.Awake();
            InitializeKeyboard();
        }

        private void OnEnable()
        {
            RegisterSteamVREvents();
        }

        private void OnDisable()
        {
            UnregisterSteamVREvents();
        }

        #endregion

        #region Initialization

        private void InitializeKeyboard()
        {
            if (_isInitialized) return;

            try
            {
                RegisterSteamVREvents();
                _isInitialized = true;
                Debug.Log("[VRKeyboard] Initialized successfully");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VRKeyboard] Failed to initialize: {ex.Message}");
            }
        }

        private void RegisterSteamVREvents()
        {
            SteamVR_Events.System(EVREventType.VREvent_KeyboardCharInput).Listen(HandleKeyboardInput);
            SteamVR_Events.System(EVREventType.VREvent_KeyboardClosed).Listen(HandleKeyboardClosed);
        }

        private void UnregisterSteamVREvents()
        {
            SteamVR_Events.System(EVREventType.VREvent_KeyboardCharInput).Remove(HandleKeyboardInput);
            SteamVR_Events.System(EVREventType.VREvent_KeyboardClosed).Remove(HandleKeyboardClosed);
        }

        #endregion

        #region Public API

        public VRKeyboardSession ShowKeyboard(InputField targetField = null)
        {
            return ShowKeyboard(new VRKeyboardConfig
            {
                TargetInputField = targetField,
                InitialText = targetField?.text ?? string.Empty
            });
        }

        public VRKeyboardSession ShowKeyboard(VRKeyboardConfig config)
        {
            if (!_isInitialized)
            {
                Debug.LogError("[VRKeyboard] Not initialized. Cannot show keyboard.");
                return null;
            }

            try
            {
                var session = new VRKeyboardSession(config);
                _activeSessions[session.SessionId] = session;
                _currentSession = session;

                var overlay = SteamVR.instance?.overlay;
                if (overlay != null)
                {
                    overlay.ShowKeyboard(
                        (int)config.InputMode,             
                        (int)config.LineMode,              
                        0,                                     
                        config.Description,                
                        (uint)config.MaxLength,            
                        config.InitialText,                
                        config.UserValue                   
                    );

                    OnKeyboardShown?.Invoke(session);
                    Debug.Log($"[VRKeyboard] Keyboard shown for session: {session.SessionId}");
                }
                else
                {
                    Debug.LogError("[VRKeyboard] SteamVR overlay not available");
                }

                return session;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VRKeyboard] Failed to show keyboard: {ex.Message}");
                return null;
            }
        }

        public void HideKeyboard()
        {
            if (_currentSession == null) return;

            try
            {
                var overlay = SteamVR.instance?.overlay;
                overlay?.HideKeyboard();

                CloseCurrentSession();
                Debug.Log("[VRKeyboard] Keyboard hidden");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VRKeyboard] Failed to hide keyboard: {ex.Message}");
            }
        }

        public async Task<string> ShowKeyboardAsync(VRKeyboardConfig config)
        {
            var tcs = new TaskCompletionSource<string>();

            var session = ShowKeyboard(config);
            if (session == null)
            {
                tcs.SetException(new InvalidOperationException("Failed to show keyboard"));
                return await tcs.Task;
            }

            void OnSubmitted(VRKeyboardSession s)
            {
                if (s.SessionId == session.SessionId)
                {
                    OnTextSubmitted -= OnSubmitted;
                    OnKeyboardClosed -= OnClosed;
                    tcs.SetResult(s.CurrentText);
                }
            }

            void OnClosed(VRKeyboardSession s)
            {
                if (s.SessionId == session.SessionId)
                {
                    OnTextSubmitted -= OnSubmitted;
                    OnKeyboardClosed -= OnClosed;
                    tcs.SetResult(s.CurrentText);
                }
            }

            OnTextSubmitted += OnSubmitted;
            OnKeyboardClosed += OnClosed;

            return await tcs.Task;
        }

        public VRKeyboardSession GetSession(string sessionId)
        {
            return _activeSessions.TryGetValue(sessionId, out var session) ? session : null;
        }

        public void CloseSession(string sessionId)
        {
            if (_activeSessions.TryGetValue(sessionId, out var session))
            {
                if (_currentSession?.SessionId == sessionId)
                {
                    HideKeyboard();
                }

                _activeSessions.Remove(sessionId);
                session.Dispose();
            }
        }

        #endregion

        #region Event Handlers

        private void HandleKeyboardInput(VREvent_t args)
        {
            if (_currentSession == null) return;

            try
            {
                var keyboardData = args.data.keyboard;
                string input = ExtractKeyboardInput(keyboardData);

                var eventArgs = new VRKeyboardEventArgs
                {
                    Session = _currentSession,
                    Input = input,
                    RawKeyboardData = keyboardData,
                    Timestamp = DateTime.Now
                };

                ProcessKeyboardInput(eventArgs);
                OnTextInput?.Invoke(eventArgs);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VRKeyboard] Error processing keyboard input: {ex.Message}");
            }
        }

        private void HandleKeyboardClosed(VREvent_t args)
        {
            if (_currentSession == null) return;

            try
            {
                OnKeyboardClosed?.Invoke(_currentSession);
                CloseCurrentSession();
                Debug.Log("[VRKeyboard] Keyboard closed by system");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[VRKeyboard] Error handling keyboard close: {ex.Message}");
            }
        }

        #endregion

        #region Private Methods

        private string ExtractKeyboardInput(VREvent_Keyboard_t keyboardData)
        {
            var inputBytes = new byte[]
            {
                keyboardData.cNewInput0, keyboardData.cNewInput1, keyboardData.cNewInput2, keyboardData.cNewInput3,
                keyboardData.cNewInput4, keyboardData.cNewInput5, keyboardData.cNewInput6, keyboardData.cNewInput7
            };

            int length = Array.IndexOf(inputBytes, (byte)0);
            if (length == -1) length = Math.Min(inputBytes.Length, 7);

            return length > 0 ? Encoding.UTF8.GetString(inputBytes, 0, length) : string.Empty;
        }

        private void ProcessKeyboardInput(VRKeyboardEventArgs eventArgs)
        {
            var session = eventArgs.Session;
            var input = eventArgs.Input;

            if (session.Config.MinimalMode)
            {
                ProcessMinimalModeInput(session, input);
            }
            else
            {
                ProcessFullModeInput(session);
            }
        }

        private void ProcessMinimalModeInput(VRKeyboardSession session, string input)
        {
            switch (input)
            {
                case "\b":  
                    if (session.CurrentText.Length > 0)
                    {
                        session.CurrentText = session.CurrentText.Substring(0, session.CurrentText.Length - 1);
                    }
                    break;

                case "\x1b":  
                    HideKeyboard();
                    return;

                case "\r":
                case "\n":  
                    OnTextSubmitted?.Invoke(session);
                    return;

                default:
                    if (!string.IsNullOrEmpty(input))
                    {
                        session.CurrentText += input;
                    }
                    break;
            }

            session.UpdateTargetField();
        }

        private void ProcessFullModeInput(VRKeyboardSession session)
        {
            var overlay = SteamVR.instance?.overlay;
            if (overlay == null) return;

            var textBuilder = new StringBuilder(session.Config.MaxLength);
            overlay.GetKeyboardText(textBuilder, (uint)session.Config.MaxLength);

            var newText = textBuilder.ToString();
            if (session.CurrentText != newText)
            {
                session.CurrentText = newText;
                session.UpdateTargetField();
            }
        }

        private void CloseCurrentSession()
        {
            if (_currentSession != null)
            {
                _activeSessions.Remove(_currentSession.SessionId);
                _currentSession.Dispose();
                _currentSession = null;
            }
        }

        #endregion
    }

    #region Supporting Classes

    [Serializable]
    public class VRKeyboardConfig
    {
        public InputField TargetInputField { get; set; }
        public string InitialText { get; set; } = string.Empty;
        public string Description { get; set; } = "Enter text";
        public int MaxLength { get; set; } = 256;
        public bool MinimalMode { get; set; } = false;
        public EGamepadTextInputMode InputMode { get; set; } = EGamepadTextInputMode.k_EGamepadTextInputModeNormal;
        public EGamepadTextInputLineMode LineMode { get; set; } = EGamepadTextInputLineMode.k_EGamepadTextInputLineModeSingleLine;
        public ulong UserValue { get; set; } = 0;
        public bool AutoSubmitOnEnter { get; set; } = true;
        public bool CloseOnEscape { get; set; } = true;
        public bool UpdateFieldRealtime { get; set; } = true;
    }

    public class VRKeyboardSession : IDisposable
    {
        public string SessionId { get; }
        public VRKeyboardConfig Config { get; }
        public string CurrentText { get; set; }
        public DateTime CreatedAt { get; }
        public bool IsDisposed { get; private set; }

        public VRKeyboardSession(VRKeyboardConfig config)
        {
            SessionId = Guid.NewGuid().ToString();
            Config = config ?? throw new ArgumentNullException(nameof(config));
            CurrentText = config.InitialText ?? string.Empty;
            CreatedAt = DateTime.Now;
        }

        public void UpdateTargetField()
        {
            if (Config?.TargetInputField != null && Config.UpdateFieldRealtime)
            {
                Config.TargetInputField.text = CurrentText;
            }
        }

        public void Dispose()
        {
            if (IsDisposed) return;

            UpdateTargetField();
            IsDisposed = true;
        }
    }

    public class VRKeyboardEventArgs
    {
        public VRKeyboardSession Session { get; set; }
        public string Input { get; set; }
        public VREvent_Keyboard_t RawKeyboardData { get; set; }
        public DateTime Timestamp { get; set; }
    }

    #endregion
}
