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

using GorillaLocomotion;
using GPhys;
using GPhys.Types;
using GPhys.Types.Maps;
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
    // renamed credits manager lol, very similar to credits manager
    public static class IntroManager
    {
        public static GameObject creditsScreen;
        public static LayerMask originalLayerMask;
        private static MonoBehaviour coroutineHost;
        public static Animator creditsText;

        public static async Task StartCreditsScreen()
        {
            if(!MapManager.IsInAMap() && PlayerPrefs.GetInt("GPhys_FirstImpression_Entered", 0) == 0)
            {
                FirstImpression.EnterIfWeCan();
                return;
            }
            if (MapManager.IsInAMap()) return;
            Console.WriteLine("[CreditsManager] Starting credits screen...");
            creditsScreen = GameObject.Instantiate(Plugin.Instance.IntroScreen, GorillaTagger.Instance.bodyCollider.gameObject.transform);
            creditsScreen.transform.localPosition = new Vector3(0, 0, 0);
            creditsScreen.transform.localRotation = Quaternion.Euler(0, 90.00005f, 0f);

            originalLayerMask = Camera.main.cullingMask;
            Camera.main.cullingMask = 1 << LayerMask.NameToLayer("MetaReportScreen");

            creditsScreen.layer = LayerMask.NameToLayer("MetaReportScreen");
            creditsScreen.transform.GetComponentsInChildren<Transform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));
            creditsScreen.transform.GetComponentsInChildren<RectTransform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));

            coroutineHost = GorillaTagger.Instance;
            GTPlayer.Instance.disableMovement = true;

            MusicPlayer.PlayMusic(15);

            coroutineHost.StartCoroutine(StartCredits2());
        }

        private static IEnumerator StartCredits2()
        {
            MusicPlayer.PlayMusic(15);

            creditsText = creditsScreen.GetComponentInChildren<Animator>(true);
            creditsText.speed = 0f;

            yield return new WaitForSeconds(3f);

            Debug.Log("[CreditsManager] Playing intro animation.");

            creditsText.Play("introanim");
            creditsText.speed = 1f;

            yield return coroutineHost.StartCoroutine(waitUntilCreditsEnded());
        }

        public static IEnumerator waitUntilCreditsEnded()
        {
            yield return new WaitForSeconds(7f);
            StopCreditsScreen();
            if (PlayerPrefs.GetInt("GotNotifFirst") == 0)
            {
                NotificationSystem.Instance.ShowNotification(NotificationSystem.NotificationType.Hint, "Welcome to GPhys! Please equip the HEV Suit.", 5f);
            }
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
