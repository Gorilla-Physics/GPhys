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
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace GPhys.Types.Networking
{
    public class GPhysNetworkWS : Singleton<GPhysNetworkWS>
    {
        private ClientWebSocket ws;
        private CancellationTokenSource cts;
        private Uri serverUri;
        public Action<string> onMessage;
        private string serverUrl = "wss://gphysnetworking.quantumleapstudios.org";
        public bool debugLogs = true;
        public bool includeUpdateLogs = false;

        public async Task Connect()
        {
            try
            {
                ws = new ClientWebSocket();
                cts = new CancellationTokenSource();
                serverUri = new Uri(serverUrl);

                Debug.Log($"[NETW] Connecting to {serverUrl}");
                await ws.ConnectAsync(serverUri, cts.Token);

                Debug.Log("[NETW] Connected.");
                _ = ReceiveLoop();
            }
            catch (Exception e)
            {
                Debug.LogError($"[NETW] [ERR] {e.Message}");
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
                        Debug.Log("[NETW] Server shut down!");
                        break;
                    }

                    string msg = Encoding.UTF8.GetString(buffer, 0, result.Count);
                    onMessage?.Invoke(msg);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[NETW] [ERR] {e.Message}");
            }
        }

        public async void SendMessage(string str)
        {
            if (ws == null || ws.State != WebSocketState.Open)
            {
                Debug.LogWarning("WebSocket not connected.");
                // open it then
                Connect();
                return;
            }

            if (debugLogs)
            {
                if (includeUpdateLogs && str.Contains("update"))
                {
                    Debug.Log($"[NETW] Sending: {str}");
                }
                else if (!str.Contains("update"))
                {
                    Debug.Log($"[NETW] Sending: {str}");
                }
            }

            var bytes = Encoding.UTF8.GetBytes(str);
            await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cts.Token);

            //if (debugLogs)
            //Debug.Log("[NETW] Message sent.");
        }

        public void ConnectToChannel(string channel)
        {
            if (string.IsNullOrEmpty(channel))
            {
                Debug.LogWarning("Channel name cannot be null or empty.");
                return;
            }
            if (debugLogs)
                Debug.Log($"[NETW] Connecting to channel: {channel}");
            SendMessage($"connect;{channel}");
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