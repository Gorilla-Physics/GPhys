using System.IO;
using System.Reflection;
using System;
using TMPro;
using UnityEngine;
using GPhys;
using System.Collections.Generic;
using System.Collections;
using GorillaLocomotion;

public static class LoadingScreen
{
    public static GameObject loadingScreen;
    public static TextMeshProUGUI loadingText;
    public static AudioSource loadingAudioSource;
    public static LayerMask originalLayerMask;
    private static MonoBehaviour coroutineHost;
    public static int locoEnabledLayersOld;
    private static AssetBundle cachedBundle;

    public static void StartLoadingScreen()
    {
        Console.WriteLine("[LoadingScreen] Starting loading screen...");
        AssetBundle bundle = LoadOrGetCachedAssetBundle("GPhys.LocalRes.gpls", Assembly.GetExecutingAssembly());
        loadingScreen = GameObject.Instantiate(bundle.LoadAsset<GameObject>("loadScreen"), GorillaTagger.Instance.bodyCollider.gameObject.transform);
        loadingScreen.transform.localPosition = new Vector3(0, 0, 0);
        loadingScreen.transform.localRotation = Quaternion.identity;
        loadingText = loadingScreen.GetComponentsInChildren<TextMeshProUGUI>()[1];
        loadingAudioSource = new GameObject("IntroLoad_Mus_GPhys").AddComponent<AudioSource>();
        loadingAudioSource.clip = bundle.LoadAsset<AudioClip>("hl2_intro");
        loadingAudioSource.loop = true;
        loadingAudioSource.Play();
        originalLayerMask = Camera.main.cullingMask;
        Camera.main.cullingMask = 1 << LayerMask.NameToLayer("MetaReportScreen");

        loadingScreen.layer = LayerMask.NameToLayer("MetaReportScreen");
        loadingScreen.transform.GetComponentsInChildren<Transform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));
        loadingScreen.transform.GetComponentsInChildren<RectTransform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));

        coroutineHost = GorillaTagger.Instance;

        GTPlayer.Instance.disableMovement = true;
        locoEnabledLayersOld = GTPlayer.Instance.locomotionEnabledLayers;
        GTPlayer.Instance.locomotionEnabledLayers = 0;
    }

    private static AssetBundle LoadOrGetCachedAssetBundle(string path, Assembly assembly)
    {
        if (cachedBundle != null)
        {
            return cachedBundle;
        }
        cachedBundle = LoadAssetBundle(path, assembly);
        return cachedBundle;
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
            if (coroutineHost != null)
            {
                coroutineHost.StartCoroutine(FadeOutAndDestroy());
            }
            else
            {
                CleanupLoadingScreen();
            }
        }
        else
        {
            Debug.LogWarning($"[{PluginInfo.Name}] Loading screen is already null.");
        }
    }

    private static IEnumerator FadeOutAndDestroy()
    {
        float duration = 1.0f;
        float elapsed = 0f;

        CanvasGroup[] groups = loadingScreen.GetComponentsInChildren<CanvasGroup>(true);
        if (groups.Length == 0)
        {
            groups = new CanvasGroup[] { loadingScreen.AddComponent<CanvasGroup>() };
        }

        float audioStartVolume = loadingAudioSource != null ? loadingAudioSource.volume : 1f;

        while (elapsed < duration)
        {
            float t = elapsed / duration;
            float alpha = Mathf.Lerp(1f, 0f, t);
            foreach (var group in groups)
                group.alpha = alpha;

            if (loadingAudioSource != null)
                loadingAudioSource.volume = Mathf.Lerp(audioStartVolume, 0f, t);

            elapsed += Time.deltaTime;
            yield return null;
        }

        foreach (var group in groups)
            group.alpha = 0f;

        if (loadingAudioSource != null)
            loadingAudioSource.volume = 0f;

        CleanupLoadingScreen();
    }

    private static void CleanupLoadingScreen()
    {
        if (loadingAudioSource != null)
        {
            loadingAudioSource.Stop();
            GameObject.Destroy(loadingAudioSource);
            loadingAudioSource = null;
            Console.WriteLine("[LoadingScreen] Loading audio source stopped and destroyed.");
        }

        Camera.main.cullingMask = originalLayerMask;     
        loadingScreen.transform.GetComponentsInChildren<Transform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("Default"));      

        GameObject.Destroy(loadingScreen);
        loadingScreen = null;
        loadingText = null;

        GTPlayer.Instance.disableMovement = false; // Re-enable player movement after loading
        GTPlayer.Instance.locomotionEnabledLayers = locoEnabledLayersOld; // Restore locomotion layers

        Console.WriteLine("[LoadingScreen] Loading screen stopped and destroyed.");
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
