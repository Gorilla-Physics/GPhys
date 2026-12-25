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
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using GPhys.Types;
using HarmonyLib;
using UnityEngine;

internal static class UberShaderRuntimeCheck
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        int resultIndex = Array.IndexOf(args, "-uberRuntimeResult");
        if (resultIndex < 0) return;
        string output = args[resultIndex + 1];
        try
        {
            var bundle = AssetBundle.LoadFromFile(args[Array.IndexOf(args, "-uberBundle") + 1]);
            var replacement = bundle.LoadAsset<Shader>(UberShaderReplacement.AssetPath);
            var ministrider = bundle.LoadAsset<Shader>(UberShaderReplacement.MinistriderAssetPath);
            Require(replacement && ministrider, "The bundle must contain both shaders.");
            var source = LoadLegacy();
            Shader original = source.shader;
            Require(original.name == UberShaderReplacement.OriginalName, "Missing stock shader in player.");
            var miniOriginal = LoadMinistrider().shader;
            var owner = new GameObject("Lighting lifecycle");
            var dayNight = new GameObject("Day/night fixture").AddComponent<BetterDayNightManager>();
            var originalSun = new GameObject("Stock sun").AddComponent<Light>();
            originalSun.type = LightType.Directional;
            RenderSettings.sun = originalSun;
            BetterDayNightManager.instance = dayNight;
            var lookup = AccessTools.Method(typeof(Shader), nameof(Shader.Find), new[] { typeof(string) });
            var updateTime = AccessTools.Method(typeof(BetterDayNightManager), nameof(BetterDayNightManager.UpdateTimeOfDay));
            var type = typeof(UberShaderReplacement);
            var replacementField = type.GetField("replacement", BindingFlags.NonPublic | BindingFlags.Static);
            UberShaderReplacement.Install(owner);
            RtxLighting.Install(owner);
            var rtx = owner.GetComponent<RtxLighting>();
            Require(!rtx.enabled && !owner.GetComponent<UberShaderReplacement>() && replacementField.GetValue(null) == null,
                "Original mode initialized lighting or loaded the replacement bundle.");
            ExpectHooks(false, false);

            replacementField.SetValue(null, replacement);
            type.GetField("ministrider", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, ministrider);
            RtxLighting.rtx_mode.SetValue("1");
            var service = owner.GetComponent<UberShaderReplacement>();
            Require(service && service.enabled && !rtx.enabled, "Realtime-only mode started the RTX sun service.");
            ExpectHooks(true, false);
            Require(LookUp() == replacement, "Shader.Find bypassed the patched shader.");
            Require(LoadLegacy().shader == replacement, "Resources.Load did not upgrade its material.");
            Require(New(original).shader == replacement, "Material constructor did not upgrade its shader.");
            Require(Assign(original) == replacement, "The material shader setter bypassed the upgrade.");
            var miniMaterial = LoadMinistrider();
            var direct = New(LookUp());
            Require(miniMaterial.shader == ministrider && miniMaterial.GetFloat("_PhongBoost") == 7,
                "The legacy Ministrider material did not upgrade with its settings intact.");

            RtxLighting.rtx_mode.SetValue("3");
            Require(rtx.enabled && HEVFlashlight.UseSpotLight && dayNight.currentSetting == TimeSettings.Static,
                "RTX day did not start daylight control.");
            ExpectHooks(true, true);
            rtx.SendMessage("LateUpdate");
            Require(RenderSettings.sun && RenderSettings.sun != originalSun && !originalSun.enabled,
                "RTX did not replace the active scene sun.");

            RtxLighting.rtx_mode.Reset();
            Require(!service.enabled && !rtx.enabled && dayNight.currentSetting == TimeSettings.Normal &&
                originalSun.enabled && RenderSettings.sun == originalSun && !HEVFlashlight.UseSpotLight,
                "Original mode did not restore scene lighting.");
            ExpectHooks(false, false);
            Require(LookUp() == original && LoadLegacy().shader == original && direct.shader == original &&
                miniMaterial.shader == miniOriginal && New(original).shader == original,
                "Disabled UberShader still replaced shaders or failed to restore materials.");

            RtxLighting.rtx_mode.SetValue("1");
            ExpectHooks(true, false);
            Require(service.enabled && LookUp() == replacement && LoadMinistrider().shader == ministrider,
                "Re-enabling failed to restore the replacement hooks.");
            RtxLighting.rtx_mode.Reset();
            ExpectHooks(false, false);

            File.WriteAllText(output, "PASS");

            void ExpectHooks(bool uber, bool daylight)
            {
                Require((Harmony.GetPatchInfo(lookup)?.Owners.Contains("gphys.ubershader.active") ?? false) == uber,
                    "Unexpected UberShader hook state.");
                Require((Harmony.GetPatchInfo(updateTime)?.Owners.Contains("gphys.rtx.daynight.active") ?? false) == daylight,
                    "Unexpected RTX day/night hook state.");
            }
            Debug.Log("PASS lighting modes detach and reattach native hooks, restore stock materials and sunlight, and avoid bundle load while disabled");
            Application.Quit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            File.WriteAllText(output, error.ToString());
            Application.Quit(1);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Shader LookUp() => Shader.Find(UberShaderReplacement.OriginalName);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Material LoadLegacy() => Resources.Load<Material>("UberShaderLegacyMaterial");

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Material LoadMinistrider() => Resources.Load<Material>("LegacyMinistrider");

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Material New(Shader shader) => new(shader);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Shader Assign(Shader shader)
    {
        var material = new Material(Shader.Find("Hidden/InternalErrorShader"));
        material.shader = shader;
        return material.shader;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
