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
using System.Linq;
using System.Text;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace GPhys.Types
{
    public class Overwatch : Singleton<Overwatch>
    {
        private ClientWebSocket ws;
        private CancellationTokenSource cts;
        private Uri serverUri;
        public string serverUrl = "wss://quantumleapstudios.org/gt_bundles/overwatch";
        public Dictionary<string, AudioClip> soundEffects { get; private set; }
        public AudioSource soundPlayer;

        protected override void Awake()
        {
            soundEffects = new Dictionary<string, AudioClip>();
            soundPlayer = gameObject.AddComponent<AudioSource>();
            base.Awake();
            _ = Connect();
        }

        private async Task Connect()
        {
            try
            {
                ws = new ClientWebSocket();
                cts = new CancellationTokenSource();
                serverUri = new Uri(serverUrl);

                Debug.Log($"[Overwatch] Connecting to {serverUrl}");
                await ws.ConnectAsync(serverUri, cts.Token);

                Debug.Log("[Overwatch] Connected.");
                _ = ReceiveLoop();
            }
            catch (Exception e)
            {
                Debug.LogError($"[Overwatch] [ERR] {e.Message}");
            }
        }

        private async Task ReceiveLoop()
        {
            var buffer = new byte[4096];

            try
            {
                while (ws.State == WebSocketState.Open)
                {
                    var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
                        Debug.Log("[Overwatch] Server shut down!");
                        break;
                    }

                    string msg = Encoding.UTF8.GetString(buffer, 0, result.Count);
                    HandleMessage(msg);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[Overwatch] [ERR] {e.Message}");
            }
        }

        private void HandleMessage(string msg)
        {
            try
            {
                var data = JsonUtility.FromJson<PlaySoundMsg>(msg);
                if (data != null && data.action == "play" && !string.IsNullOrEmpty(data.sound))
                {
                    PlaySound(data.sound, 1f, true);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Overwatch] Failed to parse message: {msg} ({e.Message})");
            }
        }

        [Serializable]
        private class PlaySoundMsg
        {
            public string action;
            public string sound;
        }

        public void PlaySound(string name, float pitch = 1f, bool showCaption = false)
        {
            if (soundEffects.TryGetValue(name, out AudioClip clip))
            {
                soundPlayer.pitch = pitch;
                soundPlayer.clip = clip;
                soundPlayer.Play();
                if (showCaption)
                {
                    VRGUI.Instance.ShowCaptionsText(name, Color.white, clip.length);
                }
            }
            else
            {
                Debug.LogWarning($"Sound '{name}' not found in HEVSuit sound effects.");
            }
        }

        public void PlaySound(int index, float pitch = 1f)
        {
            if (index < 0 || index >= soundEffects.Count)
            {
                Debug.LogWarning($"Sound index '{index}' is out of range.");
                return;
            }

            soundPlayer.pitch = pitch;
            var clip = soundEffects.ElementAt(index).Value;
            soundPlayer.clip = clip;
            soundPlayer.Play();
            VRGUI.Instance.ShowCaptionsText(clip.name, Color.white, clip.length);
        }

        public void PlaySound(AudioClip clip, float pitch = 1f)
        {
            soundPlayer.pitch = pitch;
            soundPlayer.PlayOneShot(clip);
            VRGUI.Instance.ShowCaptionsText(clip.name, Color.white, clip.length);
        }

        private async void OnApplicationQuit()
        {
            if (ws != null)
            {
                if (ws.State == WebSocketState.Open)
                    await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "App closing", CancellationToken.None);

                ws.Dispose();
            }
        }
    }
}
