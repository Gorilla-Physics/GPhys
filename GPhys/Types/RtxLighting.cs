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
using System.Text;
using System.Reflection;
using GPhys.Types.Maps;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using Object = UnityEngine.Object;

namespace GPhys.Types
{
    public sealed class RtxLighting : MonoBehaviour
    {
        public static GConsole.ConVar rtx_mode = new GConsole.ConVar("rtx_mode", "0",
            "0 original UberShader, 1 realtime UberShader, 2 RTX dawn, 3 RTX day, 4 RTX noon");

        internal enum Mode { Original, Realtime, Dawn, Day, Noon }

        private const float SunIntensity = 3.5f;

        private static class DayNightAccess
        {
            internal static readonly AccessTools.FieldRef<BetterDayNightManager, double> CurrentTime =
                AccessTools.FieldRefAccess<BetterDayNightManager, double>("currentTime");
            internal static readonly Action<BetterDayNightManager, int, int> ChangeMaps =
                AccessTools.MethodDelegate<Action<BetterDayNightManager, int, int>>(
                    AccessTools.Method(typeof(BetterDayNightManager), "ChangeMaps"));
        }

        private static Mode active;
        private Harmony patches;
        private bool tracksMode, managesDaylight;
        private static BetterDayNightManager indexedManager;
        private static Mode indexedMode;
        private static int lockedIndex = -1;

        internal static bool Locked => active >= Mode.Dawn;

        private Light sun;
        private Light bakedSun;
        private bool sunActive;
        private float sunYaw = 150f;
        private float lightsRefreshAt;
        private readonly List<Light> disabledLights = new();
        private Light previousRenderSun;
        private AmbientState ambient;

        private struct AmbientState
        {
            public AmbientMode Mode;
            public Color Sky, Equator, Ground;
            public float Intensity;
        }

        private static (float Elevation, float Kelvin, Color Sky, Color Equator, Color Ground) Look(Mode mode) => mode switch
        {
            Mode.Dawn => (8f, 3000f, new Color(.40f, .36f, .42f), new Color(.52f, .37f, .28f), new Color(.11f, .09f, .08f)),
            Mode.Day => (42f, 5300f, new Color(.44f, .54f, .70f), new Color(.42f, .42f, .40f), new Color(.15f, .13f, .11f)),
            _ => (68f, 5800f, new Color(.50f, .60f, .76f), new Color(.48f, .48f, .46f), new Color(.17f, .15f, .12f)),
        };

        internal static void Install(GameObject owner)
        {
            if (owner.GetComponent<RtxLighting>()) return;
            var service = owner.AddComponent<RtxLighting>();
            service.enabled = false;
            service.tracksMode = true;
            rtx_mode.ValueChanged += service.Apply;
            service.Apply();
        }

        private void OnEnable()
        {
            if (!Locked)
            {
                enabled = false;
                return;
            }
            managesDaylight = true;
            patches = new Harmony("gphys.rtx.daynight.active");
            try
            {
                patches.CreateClassProcessor(typeof(HoldTimeOfDay)).Patch();
                patches.CreateClassProcessor(typeof(ClearWeather)).Patch();
            }
            catch (Exception error)
            {
                patches.UnpatchSelf();
                patches = null;
                Log.Warn($"Could not install RTX day/night hooks: {error.Message}");
            }
            SceneManager.sceneLoaded += SceneLoaded;
            ApplyDaylight(true);
        }

        private void OnDisable()
        {
            if (!managesDaylight) return;
            managesDaylight = false;
            SceneManager.sceneLoaded -= SceneLoaded;
            patches?.UnpatchSelf();
            patches = null;
            ApplyDaylight(false);
            StopSun();
        }

        private void OnDestroy()
        {
            if (!tracksMode) return;
            rtx_mode.ValueChanged -= Apply;
            active = Mode.Original;
            HEVFlashlight.UseSpotLight = false;
            UberShaderReplacement.HighQualityShadows = false;
            UberShaderReplacement.RealtimeEnabled = false;
            CancelProbe();
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            lightsRefreshAt = 0f;
            bakedSun = null;
        }

        private void LateUpdate()
        {
            bool wantSun = Locked && !MapManager.IsInAMap();
            if (wantSun != sunActive)
            {
                if (wantSun) StartSun();
                else StopSun();
            }
            if (sunActive) UpdateSun();
        }

        private void Apply()
        {
            var mode = (Mode)Mathf.Clamp(rtx_mode.GetInt(), (int)Mode.Original, (int)Mode.Noon);
            if (mode == active) return;
            bool wasLocked = Locked;
            active = mode;
            lockedIndex = -1;
            HEVFlashlight.UseSpotLight = Locked;
            UberShaderReplacement.HighQualityShadows = Locked;
            UberShaderReplacement.RealtimeEnabled = mode != Mode.Original;
            if (mode == Mode.Original) CancelProbe();

            enabled = Locked;
            if (wasLocked && Locked && isActiveAndEnabled) ApplyDaylight(true);
        }

        private static void ApplyDaylight(bool locked)
        {
            var manager = BetterDayNightManager.instance;
            if (!manager || manager.timeOfDayRange == null || manager.timeOfDayRange.Length == 0) return;
            try
            {
                if (locked)
                {
                    manager.UpdateTimeOfDay(true);
                    int index = LockedIndex(manager);
                    DayNightAccess.ChangeMaps(manager, index, (index + 1) % manager.timeOfDayRange.Length);
                }
                else
                {
                    manager.ClearTimeOfDay(true);
                    DayNightAccess.ChangeMaps(manager, manager.currentTimeIndex, (manager.currentTimeIndex + 1) % manager.timeOfDayRange.Length);
                }
            }
            catch (Exception error)
            {
                Log.Warn($"rtx_mode could not update the time of day: {error.Message}");
            }
        }

        private static int LockedIndex(BetterDayNightManager manager)
        {
            if (lockedIndex >= 0 && indexedManager == manager && indexedMode == active) return lockedIndex;
            var names = manager.dayNightLightmapNames ?? Array.Empty<string>();
            int count = Mathf.Max(1, manager.timeOfDayRange.Length);
            (string[] keys, int fallback) = active switch
            {
                Mode.Dawn => (new[] { "dawn", "sunrise", "earlymorning" }, 1),
                Mode.Day => (new[] { "day", "10am", "morning" }, 3),
                _ => (new[] { "noon", "midday", "12pm", "day" }, 4),
            };
            int found = -1;
            foreach (var key in keys)
            {
                found = Array.FindIndex(names, name => string.Equals(name, key, StringComparison.OrdinalIgnoreCase));
                if (found < 0)
                    found = Array.FindIndex(names, name => name != null && name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0);
                if (found >= 0) break;
            }
            lockedIndex = Mathf.Clamp(found >= 0 ? found : fallback, 0, count - 1);
            indexedManager = manager;
            indexedMode = active;
            Log.Info($"rtx_mode {active} locked to time index {lockedIndex} " +
                $"({(lockedIndex < names.Length ? names[lockedIndex] : "?")}) of [{string.Join(", ", names)}].");
            return lockedIndex;
        }

        private static int ClearWeatherIndex(BetterDayNightManager manager)
        {
            var cycle = manager.weatherCycle;
            if (cycle == null || cycle.Length == 0) return manager.currentWeatherIndex;
            for (int i = 0; i < cycle.Length; i++)
                if (cycle[i] != BetterDayNightManager.WeatherType.Raining &&
                    cycle[(i + 1) % cycle.Length] != BetterDayNightManager.WeatherType.Raining)
                    return i;
            return manager.currentWeatherIndex;
        }

        [HarmonyPatch(typeof(BetterDayNightManager), nameof(BetterDayNightManager.UpdateTimeOfDay))]
        private static class HoldTimeOfDay
        {
            private static void Prefix(BetterDayNightManager __instance)
            {
                if (!Locked) return;
                var ranges = __instance.timeOfDayRange;
                if (ranges == null || ranges.Length == 0) return;
                int index = LockedIndex(__instance);
                double start = 0;
                for (int i = 0; i < index; i++) start += ranges[i];
                __instance.currentSetting = TimeSettings.Static;
                DayNightAccess.CurrentTime(__instance) = start * 3600.0 + 1.0;
            }
        }

        [HarmonyPatch(typeof(BetterDayNightManager), "ChangeMaps")]
        private static class ClearWeather
        {
            private static void Prefix(BetterDayNightManager __instance)
            {
                if (Locked) __instance.currentWeatherIndex = ClearWeatherIndex(__instance);
            }
        }

        private void StartSun()
        {
            if (!sun)
            {
                var obj = new GameObject("GPhys RTX Sun");
                obj.transform.SetParent(transform, false);
                sun = obj.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.renderMode = LightRenderMode.ForcePixel;
                sun.cullingMask = ~0;
            }
            sun.intensity = SunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .9f;
            sun.useColorTemperature = false;
            sun.enabled = true;
            previousRenderSun = RenderSettings.sun;
            ambient = new AmbientState
            {
                Mode = RenderSettings.ambientMode,
                Sky = RenderSettings.ambientSkyColor,
                Equator = RenderSettings.ambientEquatorColor,
                Ground = RenderSettings.ambientGroundColor,
                Intensity = RenderSettings.ambientIntensity,
            };
            lightsRefreshAt = 0f;
            sunActive = true;
        }

        private void StopSun()
        {
            if (!sunActive) return;
            sunActive = false;
            if (sun) sun.enabled = false;
            foreach (var light in disabledLights)
                if (light) light.enabled = true;
            disabledLights.Clear();
            if (RenderSettings.sun == sun) RenderSettings.sun = previousRenderSun;
            previousRenderSun = null;
            RenderSettings.ambientMode = ambient.Mode;
            RenderSettings.ambientSkyColor = ambient.Sky;
            RenderSettings.ambientEquatorColor = ambient.Equator;
            RenderSettings.ambientGroundColor = ambient.Ground;
            RenderSettings.ambientIntensity = ambient.Intensity;
        }

        private void UpdateSun()
        {
            if (Time.unscaledTime >= lightsRefreshAt) RefreshSceneLights();
            var look = Look(active);
            sun.transform.rotation = Quaternion.Euler(look.Elevation, sunYaw, 0f);
            sun.color = SunColor(look.Kelvin);
            sun.intensity = SunIntensity;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = look.Sky;
            RenderSettings.ambientEquatorColor = look.Equator;
            RenderSettings.ambientGroundColor = look.Ground;
            RenderSettings.ambientIntensity = 1f;
        }

        private void RefreshSceneLights()
        {
            lightsRefreshAt = Time.unscaledTime + 2f;
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (light == sun || light.type != LightType.Directional) continue;
                if (light == previousRenderSun) bakedSun = light;
                else if (bakedSun != previousRenderSun && (!bakedSun || light.intensity > bakedSun.intensity)) bakedSun = light;
                if (!light.enabled) continue;
                light.enabled = false;
                disabledLights.Add(light);
            }
            if (bakedSun) sunYaw = bakedSun.transform.eulerAngles.y;
            disabledLights.RemoveAll(light => !light);
        }

        private static Color SunColor(float kelvin)
        {
            var color = Mathf.CorrelatedColorTemperatureToRGB(kelvin);
            float peak = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            return peak > 0 ? new Color(color.r / peak, color.g / peak, color.b / peak) : Color.white;
        }



        private static StringBuilder probeText;
        private static int probeUntilFrame;

        public static string ProbeShadows()
        {
            if (active == Mode.Original) return "Realtime lighting is off.";
            if (probeText != null) return "A probe is already running; try again in a second.";
            probeText = new StringBuilder();
            probeUntilFrame = Time.frameCount + 2;
            RenderPipelineManager.beginCameraRendering += ProbeBegin;
            RenderPipelineManager.endCameraRendering += ProbeEnd;
            return "Probing for one frame. Read BepInEx/config/gphys-rtx-probe.txt in a second.";
        }

        private static void ProbeBegin(ScriptableRenderContext context, Camera camera) => ProbeRecord("begin", camera);

        private static void ProbeEnd(ScriptableRenderContext context, Camera camera)
        {
            ProbeRecord("end  ", camera);
            if (probeText == null || Time.frameCount < probeUntilFrame) return;
            string report = probeText.ToString();
            CancelProbe();
            Log.Info(report);
            try
            {
                System.IO.File.WriteAllText(System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "gphys-rtx-probe.txt"), report);
            }
            catch (Exception error)
            {
                Log.Warn($"Could not write the probe file: {error.Message}");
            }
        }

        private static void CancelProbe()
        {
            if (probeText == null) return;
            RenderPipelineManager.beginCameraRendering -= ProbeBegin;
            RenderPipelineManager.endCameraRendering -= ProbeEnd;
            probeText = null;
        }

        private static void ProbeRecord(string phase, Camera camera)
        {
            if (probeText == null) return;
            var size = Shader.GetGlobalVector("_MainLightShadowmapSize");
            var shadowParams = Shader.GetGlobalVector("_MainLightShadowParams");
            var sphere = Shader.GetGlobalVector("_CascadeShadowSplitSpheres0");
            probeText.AppendLine($"f{Time.frameCount} {phase} '{camera.name}' stereo={camera.stereoEnabled} " +
                $"CASCADE={Shader.IsKeywordEnabled("_MAIN_LIGHT_SHADOWS_CASCADE")} " +
                $"MAIN={Shader.IsKeywordEnabled("_MAIN_LIGHT_SHADOWS")} " +
                $"shadowmap={size.z}x{size.w} strength={shadowParams.x} soft={shadowParams.y} " +
                $"fadeScale={shadowParams.z:F4} fadeBias={shadowParams.w:F4} " +
                $"cascade0=({sphere.x:F1},{sphere.y:F1},{sphere.z:F1}) r2={sphere.w:F1}");
        }

        public static string LogDiagnostics()
        {
            var text = new StringBuilder();
            text.AppendLine("[GPhys] ===== rtx_debug =====");
            text.AppendLine($"mode={active} locked={Locked} inMap={MapManager.IsInAMap()} " +
                $"highQualityShadows={UberShaderReplacement.HighQualityShadows} realtimeShader={UberShaderReplacement.RealtimeEnabled}");
            text.AppendLine($"XR: active={XRSettings.isDeviceActive} enabled={XRSettings.enabled} " +
                $"stereoMode={XRSettings.stereoRenderingMode} eyeTex={XRSettings.eyeTextureWidth}x{XRSettings.eyeTextureHeight} " +
                $"dimension={XRSettings.eyeTextureDesc.dimension} device={XRSettings.loadedDeviceName}");
            text.AppendLine($"quality: level={QualitySettings.GetQualityLevel()} " +
                $"name={(QualitySettings.names.Length > QualitySettings.GetQualityLevel() ? QualitySettings.names[QualitySettings.GetQualityLevel()] : "?")} " +
                $"shadowmaskMode={QualitySettings.shadowmaskMode} pixelLights={QualitySettings.pixelLightCount}");

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                text.AppendLine($"URP '{urp.name}': mainShadows={urp.supportsMainLightShadows} addShadows={urp.supportsAdditionalLightShadows} " +
                    $"soft={urp.supportsSoftShadows} distance={urp.shadowDistance} cascades={urp.shadowCascadeCount} " +
                    $"mainRes={urp.mainLightShadowmapResolution} addRes={urp.additionalLightsShadowmapResolution} " +
                    $"maxAddLights={urp.maxAdditionalLightsCount} msaa={urp.msaaSampleCount} renderScale={urp.renderScale}");
            else
                text.AppendLine($"URP: the active pipeline is {GraphicsSettings.currentRenderPipeline?.GetType().Name ?? "null"}.");

            text.Append("keywords:");
            foreach (var keyword in new[]
                     {
                         "_MAIN_LIGHT_SHADOWS", "_MAIN_LIGHT_SHADOWS_CASCADE", "_MAIN_LIGHT_SHADOWS_SCREEN",
                         "_ADDITIONAL_LIGHT_SHADOWS", "_SHADOWS_SOFT", "_FORWARD_PLUS",
                         "STEREO_INSTANCING_ON", "STEREO_MULTIVIEW_ON", "UNITY_SINGLE_PASS_STEREO", "LIGHTMAP_ON",
                     })
                text.Append($" {keyword}={Shader.IsKeywordEnabled(keyword)}");
            text.AppendLine();

            foreach (var camera in Camera.allCameras)
            {
                var data = camera.GetComponent<UniversalAdditionalCameraData>();
                text.AppendLine($"camera '{camera.name}': type={camera.cameraType} stereo={camera.stereoEnabled} " +
                    $"targetEye={camera.stereoTargetEye} target={(camera.targetTexture ? camera.targetTexture.name : "screen")} " +
                    $"depth={camera.depth} near={camera.nearClipPlane} far={camera.farClipPlane} mask=0x{camera.cullingMask:X} " +
                    (data == null
                        ? "noUrpData=true"
                        : $"renderType={data.renderType} renderShadows={data.renderShadows} xrRendering={data.allowXRRendering} " +
                          $"stack={(data.cameraStack != null ? data.cameraStack.Count : 0)} renderer={data.scriptableRenderer?.GetType().Name ?? "null"}"));
            }

            text.AppendLine($"RenderSettings.sun={(RenderSettings.sun ? RenderSettings.sun.name : "null")} ambientMode={RenderSettings.ambientMode}");
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!light.isActiveAndEnabled || light.shadows == LightShadows.None) continue;
                text.AppendLine($"shadow light '{light.name}': type={light.type} intensity={light.intensity} " +
                    $"shadows={light.shadows} strength={light.shadowStrength} range={light.range} " +
                    $"mask=0x{light.cullingMask:X} bake={light.bakingOutput.lightmapBakeType}");
            }
            text.Append("[GPhys] ===== end rtx_debug =====");
            string report = text.ToString();
            Log.Info(report);
            try
            {
                string path = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "gphys-rtx-debug.txt");
                System.IO.File.WriteAllText(path, report);
                Log.Info($"rtx_debug written to {path}");
            }
            catch (Exception error)
            {
                Log.Warn($"Could not write the rtx_debug file: {error.Message}");
            }
            return report;
        }
    }
}
