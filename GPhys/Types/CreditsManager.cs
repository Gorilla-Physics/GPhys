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
using UnityEngine.UI;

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
        public static RawImage gphysIcon;
        private static Vector3 creditsTextStartPosition;
        private static float scrollSpeed = 0f;
        private static float fadeOutPosition = 27114.18f; // Position where text starts fading out

        public static async Task StartCreditsScreen()
        {
            Console.WriteLine("[CreditsManager] Starting credits screen...");
            creditsScreen = GameObject.Instantiate(Plugin.Instance.CreditScreen);
            // Remove parenting to bodyCollider
            // creditsScreen.transform.SetParent(GorillaTagger.Instance.bodyCollider.gameObject.transform);

            creditsScreen.transform.position = GorillaTagger.Instance.bodyCollider.gameObject.transform.position;
            creditsScreen.transform.rotation = GorillaTagger.Instance.bodyCollider.gameObject.transform.rotation;

            // Attach updater component
            creditsScreen.AddComponent<CreditsScreenFollower>().Init(GorillaTagger.Instance.bodyCollider.gameObject.transform);

            originalLayerMask = Camera.main.cullingMask;
            Camera.main.cullingMask = 1 << LayerMask.NameToLayer("MetaReportScreen");

            creditsScreen.layer = LayerMask.NameToLayer("MetaReportScreen");
            creditsScreen.transform.GetComponentsInChildren<Transform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));
            creditsScreen.transform.GetComponentsInChildren<RectTransform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));

            coroutineHost = GorillaTagger.Instance;
            GTPlayer.Instance.disableMovement = true;

            MusicPlayer.PlayMusic(137);

            creditsText = creditsScreen.GetComponentInChildren<TextMeshProUGUI>();
            gphysIcon = creditsScreen.transform.FindBone("gphys").GetComponent<RawImage>();

            // Store initial position and set up initial states
            creditsTextStartPosition = creditsText.transform.localPosition;

            float duration = 231f;
            scrollSpeed = (fadeOutPosition - creditsTextStartPosition.y) / duration;

            gphysIcon.color = new Color(gphysIcon.color.r, gphysIcon.color.g, gphysIcon.color.b, 0.6431373f);

            coroutineHost.StartCoroutine(ScrollingCreditsSequence());
        }

        private static IEnumerator ScrollingCreditsSequence()
        {
            // Phase 1: Scroll credits upward
            float elapsedTime = 0f;
            Vector3 currentPosition = creditsTextStartPosition;

            while (currentPosition.y < fadeOutPosition)
            {
                elapsedTime += Time.deltaTime;
                currentPosition.y = creditsTextStartPosition.y + (scrollSpeed * elapsedTime);
                creditsText.transform.localPosition = currentPosition;
                yield return null;
            }

            coroutineHost.StartCoroutine(FadeOutCreditsText());
            coroutineHost.StartCoroutine(FadeInGPhysIcon());
            coroutineHost.StartCoroutine(ChangeSphereColor());

            yield return new WaitForSeconds(8f);

            coroutineHost.StartCoroutine(fadeOuteverything());
        }

        private static IEnumerator FadeOutCreditsText()
        {
            float duration = 2f;
            float elapsed = 0f;
            Color startColor = creditsText.color;
            Color endColor = new Color(startColor.r, startColor.g, startColor.b, 0f);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                creditsText.color = Color.Lerp(startColor, endColor, t);
                yield return null;
            }

            creditsText.color = endColor;
        }

        private static IEnumerator FadeInGPhysIcon()
        {
            float duration = 2f;
            float elapsed = 0f;
            Color startColor = gphysIcon.color;
            Color endColor = new Color(startColor.r, startColor.g, startColor.b, 1f);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                gphysIcon.color = Color.Lerp(startColor, endColor, t);
                yield return null;
            }

            gphysIcon.color = endColor;
        }

        public static IEnumerator fadeOuteverything()
        {
            // Fades out all visible elements to black, then stops credits screen
            float duration = 15f;
            float elapsed = 0f;

            GameObject sphere = creditsScreen.transform.FindBone("Sphere").gameObject;

            // Ensure CanvasGroup exists for full-screen fade
            CanvasGroup canvasGroup = creditsScreen.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = creditsScreen.AddComponent<CanvasGroup>();

            // Optionally fade out individual elements (creditsText, gphysIcon)
            Color creditsStart = creditsText.color;
            Color creditsEnd = new Color(creditsStart.r, creditsStart.g, creditsStart.b, 0f);

            Color iconStart = gphysIcon.color;
            Color iconEnd = new Color(iconStart.r, iconStart.g, iconStart.b, 0f);

            Color SphereStart = new Color(0.3215686f, 0.4431373f, 1f); // #5271FF
            Color SphereEnd = new Color(SphereStart.r, SphereStart.g, SphereStart.b, 0f);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                // Fade out everything
                canvasGroup.alpha = Mathf.Lerp(1f, 0f, t);
                creditsText.color = Color.Lerp(creditsStart, creditsEnd, t);
                gphysIcon.color = Color.Lerp(iconStart, iconEnd, t);
                sphere.GetComponent<MeshRenderer>().material.color = Color.Lerp(SphereStart, SphereEnd, t);

                yield return null;
            }

            canvasGroup.alpha = 0f;
            creditsText.color = creditsEnd;
            gphysIcon.color = iconEnd;
            StopCreditsScreen();
        }


        private static IEnumerator ChangeSphereColor()
        {
            // Find the Sphere GameObject
            GameObject sphere = creditsScreen.transform.FindBone("Sphere").gameObject;
            if (sphere == null)
            {
                Debug.LogWarning("[CreditsManager] Could not find GameObject named 'Sphere'");
                yield break;
            }

            MeshRenderer sphereRenderer = sphere.GetComponent<MeshRenderer>();
            if (sphereRenderer == null)
            {
                Debug.LogWarning("[CreditsManager] Sphere GameObject does not have a MeshRenderer component");
                yield break;
            }

            float duration = 2f;
            float elapsed = 0f;
            Color startColor = sphereRenderer.material.color;
            Color targetColor = new Color(0.3215686f, 0.4431373f, 1f); // #5271FF

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                sphereRenderer.material.color = Color.Lerp(startColor, targetColor, t);
                yield return null;
            }

            sphereRenderer.material.color = targetColor;
        }

        private class CreditsScreenFollower : MonoBehaviour
        {
            private Transform target;

            public void Init(Transform followTarget)
            {
                target = followTarget;
            }

            void FixedUpdate()
            {
                if (target != null)
                {
                    transform.position = target.position;
                    //transform.rotation = target.rotation;
                }
            }

            void LateUpdate()
            {
                if (target != null)
                {
                    transform.position = target.position;
                    //  transform.rotation = target.rotation;
                }
            }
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
