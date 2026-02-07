using GorillaLocomotion;
using GPhys;
using GPhys.Types;
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public static class LoadingScreen
{
    public static GameObject loadingScreen;
    public static TextMeshProUGUI loadingText;
    public static AudioSource loadingAudioSource;
    public static LayerMask originalLayerMask;
    private static MonoBehaviour coroutineHost;
    public static int locoEnabledLayersOld;
    private static AssetBundle cachedBundle;

    public static GameObject eulaScreen;
    public static AudioSource eulaAudioSource;

    public static async Task StartLoadingScreen()
    {
        Console.WriteLine("[LoadingScreen] Starting loading screen...");
        AssetBundle bundle = await LoadOrGetCachedAssetBundleAsync("GPhys.LocalRes.gpls", Assembly.GetExecutingAssembly());
        loadingScreen = GameObject.Instantiate(bundle.LoadAsset<GameObject>("loadScreen"), GorillaTagger.Instance.bodyCollider.gameObject.transform);
        loadingScreen.transform.localPosition = new Vector3(0, 0, 0);
        loadingScreen.transform.localRotation = Quaternion.identity;
        loadingText = loadingScreen.GetComponentsInChildren<TextMeshProUGUI>()[0];
        loadingAudioSource = new GameObject("IntroLoad_Mus_GPhys").AddComponent<AudioSource>();
        loadingAudioSource.clip = bundle.LoadAsset<AudioClip>("hl2_intro");
        loadingAudioSource.loop = true;
        loadingAudioSource.Play();
        originalLayerMask = Camera.main.cullingMask;
        Camera.main.cullingMask = 1 << LayerMask.NameToLayer("MetaReportScreen");

        loadingScreen.layer = LayerMask.NameToLayer("MetaReportScreen");
        loadingScreen.transform.GetComponentsInChildren<Transform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));
        loadingScreen.transform.GetComponentsInChildren<RectTransform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));

        Plugin.Instance.didGameFinallyInit = true;

        coroutineHost = GorillaTagger.Instance;

        GTPlayer.Instance.disableMovement = true;
    }

    public static Slider eulaAcceptSlider;

    public static async Task StartEulaScreen()
    {
        Console.WriteLine("[LoadingScreen] Starting EULA screen...");
        AssetBundle bundle = await LoadOrGetCachedAssetBundleAsync("GPhys.LocalRes.gpls", Assembly.GetExecutingAssembly());
        eulaScreen = GameObject.Instantiate(bundle.LoadAsset<GameObject>("eulaAcceptScreen"), GorillaTagger.Instance.bodyCollider.gameObject.transform);
        eulaScreen.transform.localPosition = new Vector3(0, 0, 0);
        eulaScreen.transform.localRotation = Quaternion.identity;

        eulaAudioSource = new GameObject("EULA_Mus_GPhys").AddComponent<AudioSource>();
        eulaAudioSource.clip = bundle.LoadAsset<AudioClip>("Vague Voices");
        eulaAudioSource.loop = true;
        eulaAudioSource.Play();

        originalLayerMask = Camera.main.cullingMask;
        Camera.main.cullingMask = 1 << LayerMask.NameToLayer("MetaReportScreen");

        eulaScreen.layer = LayerMask.NameToLayer("MetaReportScreen");
        eulaScreen.transform.GetComponentsInChildren<Transform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));
        eulaScreen.transform.GetComponentsInChildren<RectTransform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));

        coroutineHost = GorillaTagger.Instance;

        GTPlayer.Instance.disableMovement = true;

        eulaAcceptSlider = eulaScreen.GetComponentInChildren<Slider>();
        coroutineHost.StartCoroutine(WaitForInputAndUpdateSlider());
    }

    public static IEnumerator WaitForInputAndUpdateSlider()
    {
        Console.WriteLine("[LoadingScreen] Waiting for input to update slider...");
        while (true)
        {
            if (ControllerInputPoller.instance.rightControllerPrimaryButton || Keyboard.current.aKey.isPressed)
            {
                eulaAcceptSlider.value = Mathf.Clamp01(eulaAcceptSlider.value + Time.deltaTime);
                var fillImage = eulaAcceptSlider.fillRect.gameObject.GetComponent<Image>();
                fillImage.enabled = eulaAcceptSlider.value >= 0f;
                if (eulaAcceptSlider.value >= 1f)
                {
                    PlayerPrefs.SetInt("GPhys_EulaAccepted", 1);
                    PlayerPrefs.Save();
                    StopEulaScreen();
                    Console.WriteLine("[LoadingScreen] EULA accepted, proceeding to cleanup.");
                    break;
                }
            }
            yield return null;
        }
        Console.WriteLine("[LoadingScreen] Input processing complete.");
    }

    public static void StopEulaScreen()
    {
        if (eulaScreen != null)
        {
            if (coroutineHost != null)
            {
                coroutineHost.StartCoroutine(FadeOutAndDestroyEula());
            }
            else
            {
                CleanupEulaScreen();
            }
        }
        else
        {
            Debug.LogWarning($"[{PluginInfo.Name}] EULA screen is already null.");
        }

        if (firstLoad)
        {
            IntroManager.StartCreditsScreen();
        }

        firstLoad = false;
    }

    private static IEnumerator FadeOutAndDestroyEula()
    {
        float duration = 1.0f;
        float elapsed = 0f;

        CanvasGroup[] groups = eulaScreen.GetComponentsInChildren<CanvasGroup>(true);
        if (groups.Length == 0)
        {
            groups = new CanvasGroup[] { eulaScreen.AddComponent<CanvasGroup>() };
        }

        float audioStartVolume = eulaAudioSource != null ? eulaAudioSource.volume : 1f;

        while (elapsed < duration)
        {
            float t = elapsed / duration;
            float alpha = Mathf.Lerp(1f, 0f, t);
            foreach (var group in groups)
                group.alpha = alpha;

            if (eulaAudioSource != null)
                eulaAudioSource.volume = Mathf.Lerp(audioStartVolume, 0f, t);

            elapsed += Time.deltaTime;
            yield return null;
        }

        foreach (var group in groups)
            group.alpha = 0f;

        if (eulaAudioSource != null)
            eulaAudioSource.volume = 0f;

        CleanupEulaScreen();
    }

    private static void CleanupEulaScreen()
    {
        if (eulaAudioSource != null)
        {
            eulaAudioSource.Stop();
            GameObject.Destroy(eulaAudioSource.gameObject);
            eulaAudioSource = null;
            Console.WriteLine("[LoadingScreen] EULA audio source stopped and destroyed.");
        }

        Camera.main.cullingMask = originalLayerMask;
        eulaScreen.transform.GetComponentsInChildren<Transform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("Default"));

        GameObject.Destroy(eulaScreen);
        eulaScreen = null;

        GTPlayer.Instance.disableMovement = false;

        Console.WriteLine("[LoadingScreen] EULA screen stopped and destroyed.");
    }

    private static async Task<AssetBundle> LoadOrGetCachedAssetBundleAsync(string path, Assembly assembly)
    {
        if (cachedBundle != null)
        {
            return cachedBundle;
        }

        var result = await ABUtilsServer_Memory.LoadAssetBundleFromServerAsync(
            "https://quantumleapstudios.org/gt_bundles/gpls");

        cachedBundle = result.bundle;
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
            loadingText.text = $"Downloading AssetBundle... {percent * 100f:F0}%\n Time Remaining: {estimatedSeconds}";
        }
        else
        {
            Debug.LogError($"Loading text is null. Make sure the loading screen is initialized.");
        }
    }

    public static void StopLoadingScreen()
    {
        if (loadingScreen != null)
        {
            if (coroutineHost != null)
            {
                if (!PlayerPrefs.HasKey("GPhys_EulaAccepted") || PlayerPrefs.GetInt("GPhys_EulaAccepted", 0) == 0)
                {
                    coroutineHost.StartCoroutine(waitForCleanupThenEula());
                    return;
                }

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

    public static IEnumerator waitForCleanupThenEula()
    {
        CleanupLoadingScreen();
        yield return new WaitForEndOfFrame();

        var task = StartEulaScreen();
        yield return new WaitUntil(() => task.IsCompleted);

        if (task.IsFaulted)
        {
            Debug.LogError($"[{PluginInfo.Name}] Error starting EULA screen: {task.Exception}");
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

    public static bool firstLoad = true;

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

        GTPlayer.Instance.disableMovement = false;

        if (firstLoad && !((!PlayerPrefs.HasKey("GPhys_EulaAccepted") || PlayerPrefs.GetInt("GPhys_EulaAccepted", 0) == 0)))
        {
            IntroManager.StartCreditsScreen();
        }

        firstLoad = false;

        Console.WriteLine("[LoadingScreen] Loading screen stopped and destroyed.");
    }

    public static AssetBundle LoadAssetBundle(string path, Assembly assembly)
    {
        Assembly tasm = assembly ?? Assembly.GetExecutingAssembly();

        try
        {
            using (Stream resourceStream = tasm.GetManifestResourceStream(path))
            {
                if (resourceStream == null)
                {
                    Debug.LogError($"[{PluginInfo.Name}] Failed to find the resource stream at: {path}");
                    return null;
                }

                byte[] data = new byte[resourceStream.Length];
                int bytesRead = resourceStream.Read(data, 0, data.Length);
                if (bytesRead != data.Length)
                {
                    Debug.LogError($"[{PluginInfo.Name}] Failed to read full resource stream");
                    return null;
                }

                using (MemoryStream readableStream = new MemoryStream(data, 0, data.Length, writable: false, publiclyVisible: true))
                {
                    AssetBundle bundle = AssetBundle.LoadFromStream(readableStream);
                    if (bundle == null)
                        Debug.LogError($"[{PluginInfo.Name}] Failed to load AssetBundle from MemoryStream");

                    return bundle;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[{PluginInfo.Name}] Error loading asset bundle: {ex.Message}");
            return null;
        }
    }
}