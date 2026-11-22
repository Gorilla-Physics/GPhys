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

using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine.SceneManagement;

namespace GPhys.Types.Patches
{
    public class ScenePatches
    {
        public static void OnSceneStartLoading()
        {
            if (GPhys.Types.Maps.LoadingRoom.IsPresenting) return;
            VRGUI.Instance.SetLoading(true);
        }

        // all unity engine scene load calls, async too

        [HarmonyPatch]
        public class LoadScenePatch
        {
            public static IEnumerable<MethodBase> TargetMethods()
            {
                var sceneManager = typeof(UnityEngine.SceneManagement.SceneManager);

                yield return AccessTools.Method(sceneManager, "LoadScene", new Type[] { typeof(string) });
                yield return AccessTools.Method(sceneManager, "LoadScene", new Type[] { typeof(string), typeof(LoadSceneMode) });
                yield return AccessTools.Method(sceneManager, "LoadScene", new Type[] { typeof(int) });
                yield return AccessTools.Method(sceneManager, "LoadScene", new Type[] { typeof(int), typeof(LoadSceneMode) });
                yield return AccessTools.Method(sceneManager, "LoadSceneAsync", new Type[] { typeof(string) });
                yield return AccessTools.Method(sceneManager, "LoadSceneAsync", new Type[] { typeof(string), typeof(LoadSceneMode) });
                yield return AccessTools.Method(sceneManager, "LoadSceneAsync", new Type[] { typeof(int) });
                yield return AccessTools.Method(sceneManager, "LoadSceneAsync", new Type[] { typeof(int), typeof(LoadSceneMode) });
            }

            public static void Prefix() => ScenePatches.OnSceneStartLoading();
        }
    }
}
