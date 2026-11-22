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

namespace GPhys.Types.Medal
{
    public class MedalManager : Singleton<MedalManager>
    {
        private static readonly HttpClient httpClient = new HttpClient();

        [Serializable]
        public class MedalRequest
        {
            public string Name { get; set; }
            public string EventId { get; set; }
            public List<MedalPlayerInfo> OtherPlayers { get; set; }
            public Dictionary<string, string> ContextTags { get; set; }
            public List<string> TriggerActions { get; set; }
            public ClipOptions ClipOptions { get; set; }
        }
        [Serializable]
        public class MedalPlayerInfo
        {
            public string PlayerId { get; set; }
            public string PlayerName { get; set; }
        }
        [Serializable]
        public class ClipOptions
        {
            public int Duration { get; set; }
            public int CaptureDelayMs { get; set; }
            public string AlertType { get; set; }
        }

        public void ExampleRequest()
        {
            MedalRequest request = new MedalRequest
            {
                EventId = "evt_example01",
                Name = "Example Medal",
                OtherPlayers = new List<MedalPlayerInfo>
                {
                    new MedalPlayerInfo { PlayerId = "player123", PlayerName = "PlayerOne" },
                    new MedalPlayerInfo { PlayerId = "player456", PlayerName = "PlayerTwo" }
                },
                ContextTags = new Dictionary<string, string>
                {
                    { "level", "1-1" },
                    { "difficulty", "hard" }
                },
                TriggerActions = new List<string> { "SaveClip", "SaveScreenshot" },
                ClipOptions = new ClipOptions
                {
                    Duration = 30,
                    CaptureDelayMs = 1000,
                    AlertType = "Disabled"
                }
            };
            SendRequest(request);
        }

        /// <summary>
        /// Synchronous wrapper for async request. Use this for convenience in non-async contexts.
        /// </summary>
        public void SendRequest(MedalRequest request)
        {
            // Fire and forget, log exceptions inside the async method
            Task.Run(() => SendRequestAsync(request)).ConfigureAwait(false);
        }

        /// <summary>
        /// Asynchronously sends the Medal request to the local Medal API.
        /// </summary>
        public async Task SendRequestAsync(MedalRequest request)
        {
            try
            {
                string json = JsonUtility.ToJson(request);
                using (var content = new StringContent(json, Encoding.UTF8, "application/json"))
                {
                    content.Headers.Add("publicKey", "pub_yGdrfGfowDvyZRb2NRD2fRwUlzKwELxE");
                    var response = await httpClient.PostAsync("http://localhost:12665/api/v1/event/invoke", content).ConfigureAwait(false);

                    if (response.IsSuccessStatusCode)
                    {
                        Debug.Log($"Medal request sent successfully: {response.StatusCode}");
                    }
                    else
                    {
                        Debug.LogError($"Medal request failed: {response.StatusCode} - {await response.Content.ReadAsStringAsync().ConfigureAwait(false)}");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"Exception during Medal request: {ex}");
            }
        }
    }
}
