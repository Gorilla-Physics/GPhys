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
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace GPhys.Types
{
    public class PlayerCountManager
    {
        private static readonly HttpClient client = new HttpClient();
        private readonly string serverUrl;
        private readonly string playerId;

        private int currentCount = 0;
        private float lastUpdateTime = 0f;

        private bool running = false;

        public int CurrentCount => currentCount;

        public PlayerCountManager(string serverUrl)
        {
            this.serverUrl = serverUrl.TrimEnd('/');
            this.playerId = SystemInfo.deviceUniqueIdentifier;
        }

        /// <summary>
        /// Starts the manager: sends a join notification, begins pinging and fetching player count.
        /// </summary>
        public void Start()
        {
            if (running) return;
            running = true;

            _ = NotifyServerAsync("join");
            _ = KeepSessionAliveLoop();
            _ = UpdatePlayerCountLoop();
        }

        /// <summary>
        /// Stops the manager: sends a leave notification and halts background loops.
        /// </summary>
        public void Stop()
        {
            if (!running) return;
            running = false;

            _ = NotifyServerAsync("leave");
        }

        /// <summary>
        /// Pings the server every 30s to keep session alive.
        /// </summary>
        private async Task KeepSessionAliveLoop()
        {
            while (running)
            {
                try
                {
                    string url = $"{serverUrl}?action=ping&playerId={playerId}";
                    await client.GetAsync(url);
                }
                catch { /* Ignore network errors */ }

                await Task.Delay(30000);
            }
        }

        /// <summary>
        /// Updates player count every 10s from the server.
        /// </summary>
        private async Task UpdatePlayerCountLoop()
        {
            while (running)
            {
                if (Time.time - lastUpdateTime >= 10f)
                {
                    lastUpdateTime = Time.time;

                    try
                    {
                        string url = $"{serverUrl}?action=count";
                        var response = await client.GetStringAsync(url);
                        var data = JsonUtility.FromJson<PlayerCountResponse>(response);
                        currentCount = data.count;
                    }
                    catch
                    {
                        // Ignore errors; keep last known count
                    }
                }
                await Task.Delay(1000);
            }
        }

        /// <summary>
        /// Sends a one-time notification (join or leave) to the server.
        /// </summary>
        private async Task NotifyServerAsync(string action)
        {
            try
            {
                string url = $"{serverUrl}?action={action}&playerId={playerId}";
                await client.GetAsync(url);
            }
            catch { /* Ignore network errors */ }
        }

        [System.Serializable]
        private class PlayerCountResponse
        {
            public int count;
        }
    }
}
