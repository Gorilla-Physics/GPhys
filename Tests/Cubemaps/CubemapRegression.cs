using System;
using System.Collections;
using System.IO;
using GPhys.Types.Maps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class CubemapRegression : MonoBehaviour
{
    private const string SessionKey = "GPhys.CubemapRegression";
    private string result;
    private bool overlapped;

    public static void Run()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        EditorSceneManager.SaveScene(scene, "Assets/CubemapFixture.unity");
        SessionState.SetBool(SessionKey, true);
        Debug.Log("Starting cubemap regression.");
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(SessionKey, false)) return;
            SessionState.SetBool(SessionKey, false);
            new GameObject("Cubemap fixture").AddComponent<CubemapRegression>();
        };
    }

    private IEnumerator Start()
    {
        Application.logMessageReceived += OnLog;
        if (!CheckSteamBuilds()) { Fail("Steam build lookup or cache key mismatch."); yield break; }
        QualitySettings.realtimeReflectionProbes = false;
        var scene = SceneManager.CreateScene("GorillaTag");
        SceneManager.SetActiveScene(scene);
        for (int i = 0; i < 5; i++)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(45 * i, -0.5f, 0);
            floor.transform.localScale = new Vector3(14, 1, 14);
        }
        MapCubemapBaker.Install();
        var baker = MapCubemapBaker.Schedule(scene);
        MapCubemapBaker.ZoneChanged(scene, "CubemapFixture-" + Guid.NewGuid().ToString("N"));
        yield return WaitForResult(baker.transform);
        if (result == null || !result.EndsWith(", 0 loaded from cache.") || !overlapped)
        {
            Fail("Cold bake did not capture multiple probes concurrently.");
            yield break;
        }
        int total = baker.GetComponentsInChildren<ReflectionProbe>().Length;
        if (total < CubemapLayout.Minimum) { Fail("Too few probes were baked."); yield break; }

        result = null;
        BetterDayNightManager.instance.currentTimeIndex = 1;
        yield return WaitForResult(baker.transform);
        if (result == null || !result.EndsWith(", 0 loaded from cache."))
        {
            Fail("A different time of day did not trigger a fresh bake.");
            yield break;
        }

        result = null;
        overlapped = false;
        BetterDayNightManager.instance.currentTimeIndex = 0;
        yield return WaitForResult(baker.transform);
        if (result == null || !result.EndsWith($", {total} loaded from cache.") || overlapped)
        {
            Fail("Returning to the original time of day did not restore all probes from disk.");
            yield break;
        }
        Debug.Log("Cubemap regression passed.");
        EditorApplication.Exit(0);
    }

    private IEnumerator WaitForResult(Transform root)
    {
        float deadline = Time.realtimeSinceStartup + 30f;
        while (result == null && Time.realtimeSinceStartup < deadline)
        {
            int captures = 0;
            foreach (Transform child in root)
                if (child.name == "Cubemap capture" && child.gameObject.activeSelf) captures++;
            overlapped |= captures > 1;
            yield return null;
        }
    }

    private void OnLog(string message, string stack, LogType type)
    {
        if (message.StartsWith("[Cubemaps] GorillaTag:")) result = message;
    }

    private static bool CheckSteamBuilds()
    {
        string steamApps = Path.GetFullPath("SteamLibrary/steamapps");
        string dataPath = Path.Combine(steamApps, "common", "Gorilla Tag", "Gorilla Tag_Data");
        Directory.CreateDirectory(dataPath);
        string path = Path.Combine(steamApps, "appmanifest_1533390.acf");
        if (CubemapCache.InstalledSteamBuild(dataPath) != null) return false;
        File.WriteAllText(path, "\"installdir\" \"Gorilla Tag\"\n\"buildid\" \"123\"\n\"TargetBuildID\" \"456\"");
        string first = CubemapCache.InstalledSteamBuild(dataPath);
        File.WriteAllText(path, "\"installdir\" \"Gorilla Tag\"\n\"buildid\" \"456\"");
        string second = CubemapCache.InstalledSteamBuild(dataPath);
        return first == "123" && second == "456" &&
            CubemapCache.CacheKey("map", 0, first, 0, ColorSpace.Linear, true) !=
            CubemapCache.CacheKey("map", 0, second, 0, ColorSpace.Linear, true);
    }

    private static void Fail(string message)
    {
        Debug.LogError(message);
        EditorApplication.Exit(1);
    }
}

internal sealed class BetterDayNightManager
{
    internal static readonly BetterDayNightManager instance = new();
    internal int currentTimeIndex;
    public static implicit operator bool(BetterDayNightManager manager) => manager != null;
}

internal static class LoadingRoom
{
    internal static bool IsPresenting => false;
    internal static bool IsLoadingScene(Scene scene) => scene.name != "GorillaTag";
}

internal static class PathFinder
{
    internal static System.Collections.Generic.List<PathNode> Nodes => null;
    internal static string ActiveZoneKey() => null;

    internal sealed class PathNode
    {
        internal enum NodeType { Ground }
        internal NodeType Type => NodeType.Ground;
        internal Vector3 Position => Vector3.zero;
    }
}

internal static class Log
{
    internal static void Info(string message) => Debug.Log(message);
    internal static void Warn(string message) => Debug.LogWarning(message);
}

namespace GPhys.Abstracts
{
    internal sealed class GMap
    {
        internal static event Action<GMap, Scene> RoomReadyForReflections { add { } remove { } }
        internal bool HasBakedCubemaps => false;
        internal string RoomSceneName => "";
        internal readonly System.Collections.Generic.List<GameObject> _roomObjects = new();
    }
}
