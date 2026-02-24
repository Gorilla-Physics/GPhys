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

using GorillaLocomotion;
using GPhys;
using GPhys.Types;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;

namespace GPhys.Types
{
    // scrolling credits (prefab, scrolling is animations)
    public static class CreditsManager
    {
        public static GameObject creditsScreen;
        public static LayerMask originalLayerMask;
        private static MonoBehaviour coroutineHost;
        private static AssetBundle cachedBundle;
        public static TextMeshProUGUI creditsText;

        public static async Task StartCreditsScreen()
        {
            Console.WriteLine("[CreditsManager] Starting credits screen...");
            creditsScreen = GameObject.Instantiate(Plugin.Instance.CreditScreen, GorillaTagger.Instance.bodyCollider.gameObject.transform);
            creditsScreen.transform.localPosition = new Vector3(0, 0, 0);
            creditsScreen.transform.localRotation = Quaternion.identity;

            originalLayerMask = Camera.main.cullingMask;
            Camera.main.cullingMask = 1 << LayerMask.NameToLayer("MetaReportScreen");

            creditsScreen.layer = LayerMask.NameToLayer("MetaReportScreen");
            creditsScreen.transform.GetComponentsInChildren<Transform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));
            creditsScreen.transform.GetComponentsInChildren<RectTransform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));

            coroutineHost = GorillaTagger.Instance;
            GTPlayer.Instance.disableMovement = true;

            MusicPlayer.PlayMusic(7);

            coroutineHost.StartCoroutine(waitUntilCreditsEnded());

            creditsText = creditsScreen.GetComponentInChildren<TextMeshProUGUI>(true);

            string users = "Loading credits...";
            using (var httpClient = new System.Net.Http.HttpClient())
            {
                try
                {
                    users = await httpClient.GetStringAsync("http://srv836644.hstgr.cloud:5000/1387505193687584879/1394939180395659294?return=nickname");
                }
                catch (Exception ex)
                {
                    users = "Error loading credits.";
                    Debug.LogError($"[{PluginInfo.Name}] Error fetching credits: {ex}");
                }
            }

            // Original credits block as a verbatim string
            string originalCredits = @"†NitriX†
LUCA LUCA VZ GT
foggyie
Tree
ZLOTHY
☆UNKNOWN☆
MonsterMonk
Mellow
B135
Bubbles
MattxDragon
King_Noob
Industry
0Opium
kaiju
M1ztyk
RaiseEvent200
Nugget
Rusty
Vlact
Sunny dee
Rose
Cumslut FYS <color=blue><3</color>
menker
chris
-Ｃzangilos-
Gummy
SigmaBobGaming36
✿✮Saber✮✿
chubby cuh
Gtag Mods
Orange
pBv
shavine
† JUst daT TyYt GuY †
bing
Official Idiot
ღ Tyy ღ
skellon
some kid";

            // Replace the original credits with the fetched users
            creditsText.text = creditsText.text.Replace(originalCredits, users);
        }

        public static IEnumerator waitUntilCreditsEnded()
        {
            // 1 minute 40 seconds
            yield return new WaitForSeconds(100f);
            StopCreditsScreen();
            yield break;
        }

        public static void ShowCredits()
        {
            if (coroutineHost != null)
            {
                coroutineHost.StartCoroutine(ShowCreditsCoroutine());
            }
            else
            {
                var task = StartCreditsScreen();
            }
        }

        private static IEnumerator ShowCreditsCoroutine()
        {
            var task = StartCreditsScreen();
            yield return new WaitUntil(() => task.IsCompleted);

            if (task.IsFaulted)
            {
                Debug.LogError($"[{PluginInfo.Name}] Error starting credits screen: {task.Exception}");
            }
        }

        public static void StopCreditsScreen()
        {
            if (creditsScreen != null)
            {
                if (coroutineHost != null)
                {
                    coroutineHost.StartCoroutine(FadeOutAndDestroy());
                }
                else
                {
                    CleanupCreditsScreen();
                }
            }
            else
            {
                Debug.LogWarning($"[{PluginInfo.Name}] Credits screen is already null.");
            }
        }

        private static IEnumerator FadeOutAndDestroy()
        {
            float duration = 1.0f;
            float elapsed = 0f;

            CanvasGroup[] groups = creditsScreen.GetComponentsInChildren<CanvasGroup>(true);
            if (groups.Length == 0)
            {
                groups = new CanvasGroup[] { creditsScreen.AddComponent<CanvasGroup>() };
            }

            while (elapsed < duration)
            {
                float t = elapsed / duration;
                float alpha = Mathf.Lerp(1f, 0f, t);
                foreach (var group in groups)
                    group.alpha = alpha;

                elapsed += Time.deltaTime;
                yield return null;
            }

            foreach (var group in groups)
                group.alpha = 0f;

            CleanupCreditsScreen();
        }

        private static void CleanupCreditsScreen()
        {
            Camera.main.cullingMask = originalLayerMask;
            creditsScreen.transform.GetComponentsInChildren<Transform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("Default"));

            GameObject.Destroy(creditsScreen);
            creditsScreen = null;

            GTPlayer.Instance.disableMovement = false;

            Console.WriteLine("[CreditsManager] Credits screen stopped and destroyed.");
        }
    }
}
