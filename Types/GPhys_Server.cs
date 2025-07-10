using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;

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
