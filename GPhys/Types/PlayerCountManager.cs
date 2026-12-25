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

        public void Start()
        {
            if (running) return;
            running = true;

            _ = NotifyServerAsync("join");
            _ = KeepSessionAliveLoop();
            _ = UpdatePlayerCountLoop();
        }

        public void Stop()
        {
            if (!running) return;
            running = false;

            _ = NotifyServerAsync("leave");
        }

        private async Task KeepSessionAliveLoop()
        {
            while (running)
            {
                try
                {
                    string url = $"{serverUrl}?action=ping&playerId={playerId}";
                    await client.GetAsync(url);
                }
                catch (System.Exception swallowed) { Log.Chatty($"PlayerCountManager.KeepSessionAliveLoop shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }

                await Task.Delay(30000);
            }
        }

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
                    catch (System.Exception swallowed)
                    {
                        Log.Chatty($"PlayerCountManager.UpdatePlayerCountLoop shrugged off {swallowed.GetType().Name}: {swallowed.Message}");
                    }
                }
                await Task.Delay(1000);
            }
        }

        private async Task NotifyServerAsync(string action)
        {
            try
            {
                string url = $"{serverUrl}?action={action}&playerId={playerId}";
                await client.GetAsync(url);
            }
            catch (System.Exception swallowed) { Log.Chatty($"PlayerCountManager.NotifyServerAsync shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }

        [System.Serializable]
        private class PlayerCountResponse
        {
            public int count;
        }
    }
}
