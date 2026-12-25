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
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GPhys.Types
{
    internal sealed class UberShaderReplacement : MonoBehaviour
    {

        internal const string OriginalName = "GorillaTag/UberShader";
        internal const string ReplacementName = "GPhys/GTUberShader";
        internal const string AssetPath = "Assets/GTUberShader.shader";
        internal const string MinistriderName = "Shader Graphs/ministrider_shader";
        internal const string MinistriderAssetPath = "Assets/BundledAssets/GPhys/Models/hunter/ministrider_shader.shadergraph";
        private static readonly int LightmapBoost = Shader.PropertyToID("_GPhysLightmapBoost");
        private static bool enableLightmaps = true;
        private static bool realtimeEnabled;
        private static GameObject host;
        // yes i know about Singleton. yes i made it. no
        private static UberShaderReplacement instance;
        private Harmony patches;
        private float previousLightmapBoost;
        private bool running;
        private static readonly HashSet<Material> replacedMaterials = new();
        private static readonly Dictionary<Shader, Shader> originalShaders = new();
        private static readonly Predicate<Material> DestroyedMaterial = material => !material;

        public static bool RealtimeEnabled
        {
            get => realtimeEnabled;
            set
            {
                if (realtimeEnabled == value) return;
                realtimeEnabled = value;
                if (value) StartReplacement();
                else if (instance) instance.enabled = false;
            }
        }
        private static float lightmapStrength = 1f;

        public static bool EnableLightmaps
        {
            get => enableLightmaps;
            set
            {
                if (enableLightmaps == value) return;
                enableLightmaps = value;
                if (instance && instance.running) ApplyLightmapSettings();
            }
        }

        public static float LightmapStrength
        {
            get => lightmapStrength;
            set
            {
                value = Mathf.Max(0f, value);
                if (lightmapStrength == value) return;
                lightmapStrength = value;
                if (instance && instance.running) ApplyLightmapSettings();
            }
        }

        private static void ApplyLightmapSettings() =>
            Shader.SetGlobalFloat(LightmapBoost, enableLightmaps ? lightmapStrength - 1f : -2f);

        private static readonly string[] Passes = { "UniversalForward", "ShadowCaster", "DepthOnly", "Meta" };
        private static AssetBundle bundle;
        private static Shader replacement;
        private static Shader ministrider;
        private UniversalRenderPipelineAsset pipeline;
        private readonly Dictionary<PropertyInfo, object> pipelineOriginals = new();
        private static readonly Dictionary<string, PropertyInfo> PipelineProperties = new();
        private static bool highQualityShadows;

        internal static bool HighQualityShadows
        {
            get => highQualityShadows;
            set => highQualityShadows = value;
        }
        private static readonly Predicate<UniversalAdditionalCameraData> DestroyedData = data => !data;
        private static readonly Predicate<Light> DestroyedLight = light => !light;
        private readonly HashSet<UniversalAdditionalCameraData> patchedCameras = new();
        private readonly HashSet<Light> managedShadows = new();
        private readonly Dictionary<Camera, ShadowView> views = new();
        private readonly List<Camera> staleViews = new();
        private Light[] lights = Array.Empty<Light>();
        private float lightsRefreshAt;
        private float viewsPruneAt;

        private sealed class ShadowView
        {
            public readonly Light[] Lights = new Light[3];
            public readonly Plane[] Frustum = new Plane[6];
            public float NextUpdate;
            public float LastRendered;
        }
        private Material[] pending = Array.Empty<Material>();
        private int cursor;
        private float scanAt;

        internal static void Install(GameObject owner)
        {
            host = owner;
            if (realtimeEnabled) StartReplacement();
        }

        private static void StartReplacement()
        {
            if (!host) return;
            if (instance)
            {
                instance.enabled = true;
                return;
            }
            if (!replacement && !LoadShaders())
            {
                realtimeEnabled = false;
                return;
            }
            instance = host.AddComponent<UberShaderReplacement>();
        }

        private static bool LoadShaders()
        {
            using var resource = typeof(UberShaderReplacement).Assembly.GetManifestResourceStream("GPhys.GTUberShader");
            if (resource != null)
            {
                using var bytes = new MemoryStream();
                resource.CopyTo(bytes);
                bundle = AssetBundle.LoadFromMemory(bytes.ToArray());
                if (bundle)
                {
                    replacement = bundle.LoadAsset<Shader>(AssetPath);
                    ministrider = bundle.LoadAsset<Shader>(MinistriderAssetPath);
                    if (ministrider && !ministrider.isSupported) ministrider = null;
                }
            }
            if (!replacement || !replacement.isSupported)
            {
                Log.Warn("The realtime UberShader is unavailable. Keeping the game's shader.");
                replacement = null;
                ministrider = null;
                return false;
            }
            return true;
        }

        internal static Shader LoadRigShader()
        {
            if (!replacement) LoadShaders();
            return replacement;
        }

        internal static Material CreateRigMaterial(Material original, Shader shader)
        {
            var copy = new Material(original);
            bool uberMaterial = original.HasProperty("_BaseMap_WH");
            Swap(copy, shader);
            if (!uberMaterial)
            {
                copy.SetColor("_BaseColor", original.color);
                if (original.mainTexture)
                {
                    copy.SetTexture("_BaseMap", original.mainTexture);
                    copy.SetTextureScale("_BaseMap", original.mainTextureScale);
                    copy.SetTextureOffset("_BaseMap", original.mainTextureOffset);
                    copy.EnableKeyword("_USE_TEXTURE");
                }
            }
            return copy;
        }

        private static void RestoreOriginalShaders()
        {
            foreach (var material in replacedMaterials)
            {
                if (!material || !material.shader ||
                    !originalShaders.TryGetValue(material.shader, out var original) || !original) continue;
                Swap(material, original);
            }
            replacedMaterials.Clear();
            originalShaders.Clear();
        }

        private void OnEnable()
        {
            if (!realtimeEnabled)
            {
                enabled = false;
                return;
            }
            running = true;
            if (replacement)
            {
                patches = new Harmony("gphys.ubershader.active");
                try
                {
                    patches.CreateClassProcessor(typeof(FindShader)).Patch();
                    patches.CreateClassProcessor(typeof(MaterialShader)).Patch();
                    patches.CreateClassProcessor(typeof(LoadObject)).Patch();
                    patches.CreateClassProcessor(typeof(LoadObjects)).Patch();
                }
                catch (Exception error)
                {
                    patches.UnpatchSelf();
                    patches = null;
                    Log.Warn($"Could not install UberShader load hooks: {error.Message}");
                }
            }
            previousLightmapBoost = Shader.GetGlobalFloat(LightmapBoost);
            ApplyLightmapSettings();
            SceneManager.sceneLoaded += SceneLoaded;
            RenderPipelineManager.beginCameraRendering += PrepareCamera;
            Sweep();
        }

        private void OnDisable()
        {
            if (!running) return;
            running = false;
            SceneManager.sceneLoaded -= SceneLoaded;
            RenderPipelineManager.beginCameraRendering -= PrepareCamera;
            patches?.UnpatchSelf();
            patches = null;
            RestoreOriginalShaders();
            Shader.SetGlobalFloat(LightmapBoost, previousLightmapBoost);
            RestoreCameras();
            RestorePipeline();
            views.Clear();
            lights = Array.Empty<Light>();
            foreach (var light in managedShadows) ReleaseShadow(light);
            managedShadows.Clear();
            pending = Array.Empty<Material>();
            cursor = 0;
            lightsRefreshAt = viewsPruneAt = 0f;
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            scanAt = 0f;
            lightsRefreshAt = 0f;
            foreach (var view in views.Values) view.NextUpdate = 0f;
        }

        private void LateUpdate()
        {
            EnsurePipeline();
            if (cursor == pending.Length && Time.unscaledTime >= scanAt) Sweep();
            int end = Mathf.Min(cursor + 512, pending.Length);
            for (; cursor < end; cursor++) Replace(pending[cursor]);
        }

        private void Sweep()
        {
            pending = Resources.FindObjectsOfTypeAll<Material>();
            replacedMaterials.RemoveWhere(DestroyedMaterial);
            cursor = 0;
            scanAt = Time.unscaledTime + 2f;
        }

        private void PrepareCamera(ScriptableRenderContext context, Camera camera)
        {
            var current = EnsurePipeline();
            if (!current) return;
            if (camera.cameraType is not (UnityEngine.CameraType.Game or UnityEngine.CameraType.VR)) return;

            if (camera.TryGetComponent<UniversalAdditionalCameraData>(out var cameraData) && !cameraData.renderShadows)
            {
                cameraData.renderShadows = true;
                patchedCameras.Add(cameraData);
            }
            float now = Time.unscaledTime;
            if (now >= lightsRefreshAt) RefreshLights();
            if (now >= viewsPruneAt) PruneViews(now);
            if (!views.TryGetValue(camera, out var shadowView)) views.Add(camera, shadowView = new ShadowView());
            shadowView.LastRendered = now;
            if (now >= shadowView.NextUpdate)
            {
                shadowView.NextUpdate = now + .25f;
                SelectShadows(camera, shadowView, current.shadowDistance);
            }
            ApplyShadows(shadowView);
        }

        private void PruneViews(float now)
        {
            viewsPruneAt = now + 1f;
            patchedCameras.RemoveWhere(DestroyedData);
            managedShadows.RemoveWhere(DestroyedLight);
            foreach (var (camera, view) in views)
                if (!camera || now - view.LastRendered > 5f) staleViews.Add(camera);
            foreach (var camera in staleViews) views.Remove(camera);
            staleViews.Clear();
        }

        private UniversalRenderPipelineAsset EnsurePipeline()
        {
            var current = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (!current) return null;
            if (current != pipeline || !PipelineConfigured(current)) ConfigurePipeline(current);
            return current;
        }

        private float DesiredShadowDistance() => highQualityShadows
            ? 80f
            : Mathf.Clamp(Original("shadowDistance", pipeline.shadowDistance), 25f, 60f);

        private int DesiredCascades() => highQualityShadows
            ? 4
            : Mathf.Min(Original("shadowCascadeCount", pipeline.shadowCascadeCount), 2);

        private int DesiredResolution() => highQualityShadows
            ? 4096
            : Original("mainLightShadowmapResolution", pipeline.mainLightShadowmapResolution);

        private bool PipelineConfigured(UniversalRenderPipelineAsset current) =>
            current == pipeline && current.supportsMainLightShadows && current.supportsAdditionalLightShadows &&
            current.shadowCascadeCount == DesiredCascades() && current.mainLightShadowmapResolution == DesiredResolution() &&
            Mathf.Approximately(current.shadowDistance, DesiredShadowDistance());

        private void ConfigurePipeline(UniversalRenderPipelineAsset current)
        {
            if (current != pipeline)
            {
                RestorePipeline();
                pipeline = current;
            }
            Set("mainLightRenderingMode", LightRenderingMode.PerPixel);
            Set("additionalLightsRenderingMode", LightRenderingMode.PerPixel);
            Set("supportsMainLightShadows", true);
            Set("supportsAdditionalLightShadows", true);
            Set("supportsSoftShadows", true);
            Set("maxAdditionalLightsCount", Mathf.Max(4, Original("maxAdditionalLightsCount", current.maxAdditionalLightsCount)));
            Set("additionalLightsShadowmapResolution",
                Mathf.Min(Original("additionalLightsShadowmapResolution", current.additionalLightsShadowmapResolution), 2048));
            Set("shadowDistance", DesiredShadowDistance());
            Set("shadowCascadeCount", DesiredCascades());
            Set("mainLightShadowmapResolution", DesiredResolution());
        }

        private static PropertyInfo Property(string name)
        {
            if (PipelineProperties.TryGetValue(name, out var property)) return property;
            property = typeof(UniversalRenderPipelineAsset).GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            PipelineProperties[name] = property;
            return property;
        }

        private void Set(string name, object value)
        {
            var property = Property(name);
            if (property == null || !property.CanWrite) return;
            try
            {
                if (!pipelineOriginals.ContainsKey(property)) pipelineOriginals[property] = property.GetValue(pipeline);
                property.SetValue(pipeline, value);
            }
            catch (Exception error)
            {
                Log.Warn($"Could not set pipeline {name}: {error.Message}");
            }
        }

        private T Original<T>(string name, T fallback)
        {
            var property = Property(name);
            return property != null && pipelineOriginals.TryGetValue(property, out var value) && value is T original
                ? original
                : fallback;
        }

        private void RestorePipeline()
        {
            if (pipeline)
                foreach (var (property, value) in pipelineOriginals)
                    property.SetValue(pipeline, value);
            pipelineOriginals.Clear();
            pipeline = null;
        }

        internal void UpdateAutomaticShadows(Camera camera, float distance)
        {
            RefreshLights();
            if (!views.TryGetValue(camera, out var view)) views.Add(camera, view = new ShadowView());
            view.LastRendered = Time.unscaledTime;
            view.NextUpdate = Time.unscaledTime + .25f;
            SelectShadows(camera, view, distance);
            ApplyShadows(view);
        }

        private void RefreshLights()
        {
            lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            lightsRefreshAt = Time.unscaledTime + 1f;
        }

        private void SelectShadows(Camera camera, ShadowView view, float distance)
        {
            GeometryUtility.CalculateFrustumPlanes(camera, view.Frustum);
            var position = camera.transform.position;
            int mask = camera.cullingMask;
            var sun = RenderSettings.sun;
            Light directional = null;
            Light nearest = null;
            Light second = null;
            float best = 0;
            float next = 0;

            foreach (var light in lights)
            {
                if (!light || !light.isActiveAndEnabled || light.intensity <= 0 ||
                    light.bakingOutput.lightmapBakeType == LightmapBakeType.Baked || (light.cullingMask & mask) == 0)
                    continue;
                if (light.type == LightType.Directional)
                {
                    if (light == sun || !directional || (directional != sun && light.intensity > directional.intensity))
                        directional = light;
                    continue;
                }
                if ((light.type != LightType.Point && light.type != LightType.Spot) || light.range <= 0 || !CanAssignShadow(light))
                    continue;

                var origin = light.transform.position;
                float distanceSquared = (origin - position).sqrMagnitude;
                float reach = distance + light.range;
                if (distanceSquared > reach * reach || !IntersectsFrustum(view.Frustum, origin, light.range)) continue;
                float score = light.intensity / (1f + distanceSquared);
                if (score > best)
                {
                    second = nearest;
                    next = best;
                    nearest = light;
                    best = score;
                }
                else if (score > next)
                {
                    second = light;
                    next = score;
                }
            }

            if (directional && !CanAssignShadow(directional)) directional = null;
            view.Lights[0] = directional;
            view.Lights[1] = nearest;
            view.Lights[2] = second;
        }

        private void ApplyShadows(ShadowView view)
        {
            var chosen = view.Lights;
            foreach (var light in managedShadows)
                if (light && light != chosen[0] && light != chosen[1] && light != chosen[2]) ReleaseShadow(light);
            foreach (var light in chosen)
            {
                if (!light || !CanAssignShadow(light)) continue;
                managedShadows.Add(light);
                if (light.shadows == LightShadows.None) light.shadows = LightShadows.Hard;
            }
        }

        private bool CanAssignShadow(Light light) => light.shadowStrength > 0 &&
            (light.shadows == LightShadows.None ||
             (light.shadows == LightShadows.Hard && managedShadows.Contains(light)));

        private static bool IntersectsFrustum(Plane[] frustum, Vector3 origin, float radius)
        {
            foreach (var plane in frustum)
                if (plane.GetDistanceToPoint(origin) < -radius) return false;
            return true;
        }

        private static void ReleaseShadow(Light light)
        {
            if (light && light.shadows == LightShadows.Hard) light.shadows = LightShadows.None;
        }

        private void RestoreCameras()
        {
            foreach (var data in patchedCameras)
                if (data) data.renderShadows = false;
            patchedCameras.Clear();
        }

        internal static void Replace(Material material)
        {
            if (!realtimeEnabled || !material) return;
            Shader current = material.shader;
            if (!current) return;
            if (originalShaders.ContainsKey(current))
            {
                replacedMaterials.Add(material);
                return;
            }
            Shader target = Resolve(current.name);
            if (!target || current == target) return;
            originalShaders[target] = current;
            Swap(material, target);
            replacedMaterials.Add(material);
        }

        private static void Swap(Material material, Shader target)
        {
            var keywords = material.shaderKeywords;
            string renderType = material.GetTag("RenderType", false);
            string ignoreProjector = material.GetTag("IgnoreProjector", false);
            int queue = material.rawRenderQueue;
            var illumination = material.globalIlluminationFlags;
            bool instancing = material.enableInstancing;
            bool doubleSidedGi = material.doubleSidedGI;
            int disabled = 0;
            for (int i = 0; i < Passes.Length; i++)
                if (!material.GetShaderPassEnabled(Passes[i])) disabled |= 1 << i;

            material.shader = target;
            material.shaderKeywords = keywords;
            material.renderQueue = queue;
            material.SetOverrideTag("RenderType", renderType);
            material.SetOverrideTag("IgnoreProjector", ignoreProjector);
            material.globalIlluminationFlags = illumination;
            material.enableInstancing = instancing;
            material.doubleSidedGI = doubleSidedGi;
            for (int i = 0; i < Passes.Length; i++)
                if ((disabled & (1 << i)) != 0) material.SetShaderPassEnabled(Passes[i], false);
        }

        private static void ReplaceLoaded(ref Object asset)
        {
            if (!realtimeEnabled || !asset) return;
            if (asset is Material material) Replace(material);
            else if (asset is Shader shader && Resolve(shader.name) is Shader target && target && shader != target)
            {
                originalShaders[target] = shader;
                asset = target;
            }
            else if (asset is GameObject root)
            {
                using (UnityEngine.Pool.ListPool<Renderer>.Get(out var renderers))
                using (UnityEngine.Pool.ListPool<Material>.Get(out var materials))
                {
                    root.GetComponentsInChildren(true, renderers);
                    foreach (var renderer in renderers)
                    {
                        renderer.GetSharedMaterials(materials);
                        foreach (var shared in materials) Replace(shared);
                    }
                }
            }
        }

        private static Shader Resolve(string name) => name switch
        {
            OriginalName => replacement,
            MinistriderName => ministrider,
            _ => null
        };

        [HarmonyPatch(typeof(Shader), nameof(Shader.Find))]
        private static class FindShader
        {
            private static void Postfix(string name, ref Shader __result)
            {
                if (!realtimeEnabled || !__result) return;
                var target = Resolve(name);
                if (!target || __result == target) return;
                originalShaders[target] = __result;
                __result = target;
            }
        }

        [HarmonyPatch]
        private static class MaterialShader
        {
            private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.PropertySetter(typeof(Material), nameof(Material.shader));
                yield return AccessTools.Constructor(typeof(Material), new[] { typeof(Shader) });
                yield return AccessTools.Constructor(typeof(Material), new[] { typeof(Material) });
            }

            private static void Postfix(Material __instance) => Replace(__instance);
        }

        [HarmonyPatch]
        private static class LoadObject
        {
            private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                var signature = new[] { typeof(string), typeof(Type) };
                yield return AccessTools.Method(typeof(AssetBundle), nameof(AssetBundle.LoadAsset), signature);
                yield return AccessTools.Method(typeof(Resources), nameof(Resources.Load), signature);
                yield return AccessTools.PropertyGetter(typeof(AssetBundleRequest), nameof(AssetBundleRequest.asset));
                yield return AccessTools.PropertyGetter(typeof(ResourceRequest), nameof(ResourceRequest.asset));
            }

            private static void Postfix(ref Object __result) => ReplaceLoaded(ref __result);
        }

        [HarmonyPatch]
        private static class LoadObjects
        {
            private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                var signature = new[] { typeof(string), typeof(Type) };
                yield return AccessTools.Method(typeof(AssetBundle), nameof(AssetBundle.LoadAssetWithSubAssets), signature);
                yield return AccessTools.Method(typeof(AssetBundle), nameof(AssetBundle.LoadAllAssets), new[] { typeof(Type) });
                yield return AccessTools.Method(typeof(Resources), nameof(Resources.LoadAll), signature);
                yield return AccessTools.PropertyGetter(typeof(AssetBundleRequest), nameof(AssetBundleRequest.allAssets));
            }

            private static void Postfix(Object[] __result)
            {
                if (!realtimeEnabled || __result == null) return;
                for (int i = 0; i < __result.Length; ++i) ReplaceLoaded(ref __result[i]);
            }
        }
    }
}
