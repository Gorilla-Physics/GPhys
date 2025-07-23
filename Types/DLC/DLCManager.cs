using BepInEx;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace GPhys.Types.DLC
{
    public class DLCManager
    {
        private const string ServerUrl = "https://quantumleapstudios.org/gphys_dlc/dlc_api.php";
        private static readonly string DlcDirectory = Path.Combine(Paths.PluginPath, "GPhysDLC");
        private static HashSet<string> ownedDLCs = new HashSet<string>();

        public static async Task<bool> ValidateDLCAsync(string userId, string dlcId)
        {
            using (UnityWebRequest www = UnityWebRequest.Post(ServerUrl, $"action=validate&user={userId}&dlc={dlcId}"))
            {
                await www.SendWebRequest();
                if (www.result == UnityWebRequest.Result.Success && www.downloadHandler.text.Trim() == "OK")
                {
                    ownedDLCs.Add(dlcId);
                    return true;
                }
                Debug.LogWarning($"DLC validation failed: {www.downloadHandler.text}");
                return false;
            }
        }

        public static bool IsDLCOwned(string dlcId) => ownedDLCs.Contains(dlcId);

        public static async Task DownloadDLCAsync(string dlcId, string downloadUrl)
        {
            if (!Directory.Exists(DlcDirectory))
                Directory.CreateDirectory(DlcDirectory);

            string filePath = Path.Combine(DlcDirectory, $"{dlcId}.dll");
            using (UnityWebRequest www = UnityWebRequest.Get(downloadUrl))
            {
                await www.SendWebRequest();
                if (www.result == UnityWebRequest.Result.Success)
                {
                    File.WriteAllBytes(filePath, www.downloadHandler.data);
                    Debug.Log($"DLC {dlcId} downloaded.");
                }
                else
                {
                    Debug.LogError($"Failed to download DLC: {www.error}");
                }
            }
        }

        public static void LoadDLCs(Plugin gphysInstance)
        {
            if (!Directory.Exists(DlcDirectory))
                return;

            string[] dlcFiles = Directory.GetFiles(DlcDirectory, "*.dll");
            foreach (var file in dlcFiles)
            {
                PluginLoader.LoadPluginsFromDirectory(DlcDirectory, gphysInstance);
            }
        }
    }
}
