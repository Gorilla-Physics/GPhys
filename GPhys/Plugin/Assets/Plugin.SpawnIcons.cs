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

using GPhys.Types;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace GPhys
{
    public partial class Plugin
    {
        private const string SpawnIconFolder = "https://quantumleapstudios.org/gt_bundles/spawnable/";
        private const float IconVersionInterval = 60f;

        // null until the first version check finishes, empty when the server has no version.json
        private string spawnIconVersion;
        private bool checkingIconVersion;
        private float nextIconVersionCheck;

        private static string SpawnIconUrl(string name) => SpawnIconFolder + Uri.EscapeDataString(name) + ".png";

        // Reloads every spawn icon when version.json has changed. Icons wait for the first check.
        internal void CheckSpawnIconVersion()
        {
            if (checkingIconVersion || Time.unscaledTime < nextIconVersionCheck) return;
            checkingIconVersion = true;
            StartCoroutine(FetchSpawnIconVersion());
        }

        private IEnumerator FetchSpawnIconVersion()
        {
            // the query keeps the CDN from answering with an old version.json
            using var request = UnityWebRequest.Get(SpawnIconFolder + "version.json?t=" + DateTime.UtcNow.Ticks);
            request.timeout = 10;
            yield return request.SendWebRequest();

            string version = request.result == UnityWebRequest.Result.Success
                ? ParseIconVersion(request.downloadHandler.text)
                : null;
            checkingIconVersion = false;
            nextIconVersionCheck = Time.unscaledTime + IconVersionInterval;

            if (spawnIconVersion != null && (version == null || version == spawnIconVersion)) yield break;
            if (spawnIconVersion != null) Log.Info($"Spawn icons changed from version '{spawnIconVersion}' to '{version}', reloading them");
            spawnIconVersion = version ?? "";
            imageDownloads.ClearCache();
            foreach (var spawnable in allPrefabs)
                spawnable.ReloadIconFunc?.Invoke(null);
        }

        // Accepts { "version": 2 } or a bare value. The server sends an HTML page for missing files, which is not a version.
        private static string ParseIconVersion(string text)
        {
            try
            {
                var token = JToken.Parse(text);
                if (token is JObject body) token = body["version"];
                string version = token is JValue value ? value.ToString() : null;
                return string.IsNullOrWhiteSpace(version) ? null : version.Trim();
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private void DownloadSpawnIcon(GPhysObject spawnable, string url, Action<Texture2D> onComplete)
        {
            if (spawnIconVersion == null)
            {
                onComplete?.Invoke(spawnable.Icon);
                return;
            }

            // versioned so a new version also skips the CDN copy of the icon
            if (spawnIconVersion.Length > 0) url += "?v=" + Uri.EscapeDataString(spawnIconVersion);
            imageDownloads.Enqueue(this, url, texture =>
            {
                if (texture != null) spawnable.Icon = texture;
                onComplete?.Invoke(spawnable.Icon);
            }, maxRetries: 256, maxDimension: 256);
        }
    }
}
