using GorillaLocomotion;
using GPhys;
using GPhys.Types;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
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
