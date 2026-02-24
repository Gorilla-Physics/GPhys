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

using Newtonsoft.Json;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace GPhys.Types
{
    public static class GPhys_Server
    {
        private static readonly HttpClient httpClient = new HttpClient();

        public static async Task<bool> IsDeveloperAsync(string userId)
        {
            var postData = new
            {
                userId = userId.ToUpper()
            };

            var json = JsonConvert.SerializeObject(postData);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await httpClient.PostAsync("https://quantumleapstudios.org/gphys_serv/dev_check.php", content);
            if (!response.IsSuccessStatusCode)
                return false;

            var responseString = await response.Content.ReadAsStringAsync();
            var result = JsonConvert.DeserializeObject<DeveloperResponse>(responseString);

            return result.isDeveloper;
        }

        private class DeveloperResponse
        {
            public bool isDeveloper { get; set; }
        }
    }
}
