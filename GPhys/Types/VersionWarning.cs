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
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace GPhys.Types
{
    // Stops GPhys from loading when BuildNumber is not the version in the build type's version.json,
    // or when that version can't be checked.
    internal sealed class VersionWarning : MonoBehaviour
    {
        private const float Distance = 1.3f;
        private const float FollowSpeed = 6f;
        private const int Attempts = 3;

        private Camera view;
        private Material overlay;
        private int layer;
        private bool addedLayer;

        // true means GPhys must not load. The warning stays up until the game is closed.
        internal static async Task<bool> MustBlockAsync(GPhysBuildType build)
        {
            if (TestMode.Skips("loading") || string.IsNullOrEmpty(build.bundleURL)) return false;

            int? latest = null;
            for (int attempt = 1; attempt <= Attempts && latest == null; attempt++)
            {
                if (attempt > 1) await Task.Delay(1000);
                latest = await FetchLatestAsync(build.bundleURL);
            }
            if (latest == build.BuildNumber) return false;

            string title, message, instructions;
            if (latest == null)
            {
                title = "Can't reach the servers";
                message = "The GPhys servers are probably down.\nGPhys will not load until they are back.";
                instructions = "Check your internet, or close the game and try again later";
            }
            else
            {
                title = "GPhys is out of date";
                message = $"You have build {build.BuildNumber}. The latest build is {latest}.\nGPhys will not load until you update.";
                instructions = "Close the game, update GPhys, then start it again";
            }

            Log.Error($"[VersionWarning] {title}. Build {build.BuildNumber}, latest {build.buildVersion} build {latest?.ToString() ?? "unknown"}. GPhys will not load.");
            Plugin.Run(() =>
            {
                var warning = new GameObject("GPhys Version Warning").AddComponent<VersionWarning>();
                DontDestroyOnLoad(warning.gameObject);
                warning.Build(title, message, instructions);
            }, "Failed to show the version warning");
            return true;
        }

        // null when the server can't be reached or has no usable version.json
        private static async Task<int?> FetchLatestAsync(string bundleURL)
        {
            try
            {
                // the query keeps the CDN from answering with an old version.json
                using var request = UnityWebRequest.Get(bundleURL + "version.json?t=" + DateTime.UtcNow.Ticks);
                request.timeout = 5;
                await request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                    throw new InvalidOperationException(request.error);
                return (int?)JObject.Parse(request.downloadHandler.text)["version"];
            }
            catch (Exception ex)
            {
                Log.Warn($"[VersionWarning] Could not check for updates: {ex.Message}");
                return null;
            }
        }

        private void Build(string title, string message, string instructions)
        {
            view = Camera.main;
            layer = Mathf.Max(0, LayerMask.NameToLayer("MetaReportScreen"));
            addedLayer = (view.cullingMask & (1 << layer)) == 0;
            gameObject.layer = layer;

            // drawn over the world, so a nearby wall can't hide it
            overlay = new Material(Graphic.defaultGraphicMaterial);
            overlay.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = short.MaxValue;
            gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            var root = (RectTransform)transform;
            root.sizeDelta = new Vector2(900f, 440f);
            root.localScale = Vector3.one * .001f;

            var background = Rect("Background", 0f, 0f, 1f, 1f).gameObject.AddComponent<Image>();
            background.material = overlay;
            background.color = new Color(.06f, .06f, .07f, .96f);

            Label("Title", .74f, .94f, title, 60, new Color(1f, .7f, .2f));
            Label("Message", .27f, .72f, message, 36, Color.white);
            Label("Instructions", .06f, .22f, instructions, 30, new Color(.7f, .7f, .7f));

            Follow(1f);
        }

        private RectTransform Rect(string name, float left, float bottom, float right, float top)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = layer;
            rect.SetParent(transform, false);
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private void Label(string name, float bottom, float top, string content, int size, Color color)
        {
            var label = Rect(name, .05f, bottom, .95f, top).gameObject.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.material = overlay;
            label.text = content;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAnchor.MiddleCenter;
        }

        private void LateUpdate() => Follow(1f - Mathf.Exp(-FollowSpeed * Time.unscaledDeltaTime));

        private void Follow(float amount)
        {
            if (view == null) return;
            if (addedLayer) view.cullingMask |= 1 << layer;
            var head = view.transform;
            transform.position = Vector3.Lerp(transform.position, head.position + head.forward * Distance, amount);
            transform.rotation = Quaternion.Slerp(transform.rotation, head.rotation, amount);
        }

        private void OnDestroy()
        {
            if (addedLayer && view != null) view.cullingMask &= ~(1 << layer);
            if (overlay != null) Destroy(overlay);
        }
    }
}
