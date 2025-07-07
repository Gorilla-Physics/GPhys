using System.IO;
using System.Reflection;
using System;
using TMPro;
using UnityEngine;
using GPhys;

public static class LoadingScreen
{
    public static GameObject loadingScreen;
    public static TextMeshProUGUI loadingText;

    public static void StartLoadingScreen()
    {
        Console.WriteLine("[LoadingScreen] Starting loading screen...");
        AssetBundle bundle = LoadAssetBundle("GPhys.LocalRes.gpls", Assembly.GetExecutingAssembly());
        loadingScreen = GameObject.Instantiate(bundle.LoadAsset<GameObject>("loadScreen"), GorillaTagger.Instance.bodyCollider.gameObject.transform);
        loadingScreen.transform.localPosition = new Vector3(0, 0, 0);
        loadingScreen.transform.localRotation = Quaternion.identity;
        loadingText = loadingScreen.GetComponentsInChildren<TextMeshProUGUI>()[1];
    }

    public static void UpdateLoadingText(string text)
    {
        if (loadingText != null)
        {
            loadingText.text = text;
        }
        else
        {
            Debug.LogError($"[{PluginInfo.Name}] Loading text is null. Make sure the loading screen is initialized.");
        }
    }

    public static void UpdateLoadingProgress(float percent, float estimatedSeconds)
    {
        if (loadingText != null)
        {
            loadingText.text = $"[GPhys] Downloading AssetBundle... {percent * 100f:F0}% | Est. time left: {estimatedSeconds:F1}s";
        }
        else
        {
            Debug.LogError($"[{PluginInfo.Name}] Loading text is null. Make sure the loading screen is initialized.");
        }
    }

    public static void StopLoadingScreen()
    {
        if (loadingScreen != null)
        {
            GameObject.Destroy(loadingScreen);
            loadingScreen = null;
            loadingText = null;
            Console.WriteLine("[LoadingScreen] Loading screen stopped.");
        }
        else
        {
            Debug.LogWarning($"[{PluginInfo.Name}] Loading screen is already null.");
        }
    }

    public static AssetBundle LoadAssetBundle(string path, Assembly assembly)
    {
        Assembly tasm = assembly ?? Assembly.GetExecutingAssembly();
        try
        {
            using (Stream stream = tasm.GetManifestResourceStream(path))
            {
                if (stream == null)
                {
                    Debug.LogError($"[{PluginInfo.Name}] Failed to find the resource stream at: {path}");
                    return null;
                }

                return AssetBundle.LoadFromStream(stream);
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[{PluginInfo.Name}] Error loading asset bundle: {ex.Message}");
            return null;
        }
    }
}