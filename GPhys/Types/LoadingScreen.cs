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
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static GPhys.Types.CreditsManager;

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

    public static GameObject telemetryConsentScreen;
    public static Canvas telemetryConsentCanvas;

    public static GameObject LanguageSelectScreen;
    public static Canvas LanguageSelectCanvas;
    public static GameObject RotatingSelectScreen;
    public static AudioClip LanguageSelectSound;
    public static AudioClip RotateSound;
    public static Localization.Language selectedLanguage = Localization.Language.English;
    public static List<(Localization.Language language, string displayName)> availableLanguages = new List<(Localization.Language, string)>()
    {
        (Localization.Language.English, "English"),
        (Localization.Language.Spanish, "Spanish"),
        (Localization.Language.French, "French"),
        (Localization.Language.Welsh, "Welsh")
    };
    public static TextMeshProUGUI languageSelectText;

    public static async Task StartLanguageSelectScreen()
    {
        Console.WriteLine("[LoadingScreen] Starting language select screen...");
        LanguageSelectScreen = GameObject.Instantiate(PrecacheAsset<GameObject>("LanguageSelectScreen"));
        LanguageSelectScreen.transform.localPosition = Vector3.zero;
        LanguageSelectScreen.transform.localRotation = Quaternion.identity;
        LanguageSelectScreen.transform.position = GorillaTagger.Instance.bodyCollider.gameObject.transform.position;
        LanguageSelectScreen.transform.rotation = GorillaTagger.Instance.bodyCollider.gameObject.transform.rotation;

        LanguageSelectScreen.AddComponent<CreditsScreenFollower>().Init(GorillaTagger.Instance.bodyCollider.gameObject.transform);

        LanguageSelectCanvas = LanguageSelectScreen.transform.FindBone("Canvas")?.GetComponent<Canvas>();
        RotatingSelectScreen = LanguageSelectScreen.transform.FindBone("Languages")?.gameObject;
        languageSelectText = LanguageSelectScreen.transform.FindBone("LSS")?.GetComponent<TextMeshProUGUI>();

        Camera.main.cullingMask = 1 << LayerMask.NameToLayer("MetaReportScreen");

        LanguageSelectScreen.layer = LayerMask.NameToLayer("MetaReportScreen");
        LanguageSelectScreen.transform.GetComponentsInChildren<Transform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));
        LanguageSelectScreen.transform.GetComponentsInChildren<RectTransform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));

        UpdateLanguageSelectText();

        coroutineHost = GorillaTagger.Instance;
        coroutineHost.StartCoroutine(LanguageSelectRoutine());

        if(GameObject.Find("Miscellaneous Scripts/PrivateUIRoom_HandRays/UIRoot/") != null)
        {
            GameObject.Find("Miscellaneous Scripts/PrivateUIRoom_HandRays/UIRoot/").SetActive(false);
        }
    }
    private static IEnumerator LanguageSelectRoutine()
    {
        int langIndex = availableLanguages.FindIndex(l => l.language == selectedLanguage);
        float targetY = 0f;
        float currentY = 0f;
        float rotationSpeed = 360f; 
        bool wasJoyLeftPressed = false;
        bool wasJoyRightPressed = false;
        UpdateLanguageSelectText();

        while (true)
        {
            float JoystickLeft = ControllerInputPoller.instance.leftControllerPrimary2DAxis.x;
            float JoystickRight = ControllerInputPoller.instance.rightControllerPrimary2DAxis.x;
            bool joyLeftPressed = JoystickLeft < -0.5f && !wasJoyLeftPressed;
            bool joyRightPressed = JoystickRight > 0.5f && !wasJoyRightPressed;

            if (Keyboard.current.leftArrowKey.wasPressedThisFrame || joyLeftPressed)
            {
                langIndex = (langIndex - 1 + availableLanguages.Count) % availableLanguages.Count;
                selectedLanguage = availableLanguages[langIndex].language;
                targetY -= 90f;
                UpdateLanguageSelectText();
                if (RotateSound != null) loadingAudioSource.PlayOneShot(RotateSound);
                if (joyLeftPressed) wasJoyLeftPressed = true;
            }
            else if (Keyboard.current.rightArrowKey.wasPressedThisFrame || joyRightPressed)
            {
                langIndex = (langIndex + 1) % availableLanguages.Count;
                selectedLanguage = availableLanguages[langIndex].language;
                targetY += 90f;
                UpdateLanguageSelectText();
                if (RotateSound != null) loadingAudioSource.PlayOneShot(RotateSound);
                if (joyRightPressed) wasJoyRightPressed = true;
            }

            if (RotatingSelectScreen != null)
            {
                currentY = Mathf.MoveTowardsAngle(currentY, targetY, rotationSpeed * Time.deltaTime);
                RotatingSelectScreen.transform.localRotation = Quaternion.Euler(0, currentY, 0);
            }

            if (Keyboard.current.enterKey.wasPressedThisFrame || ControllerInputPoller.instance.rightControllerSecondaryButton)
            {
                PlayerPrefs.SetString("GPhys_SelectedLanguage", selectedLanguage.ToString());
                PlayerPrefs.Save();
                Localization.Instance.SetLanguage(selectedLanguage);
                break;
            }

            yield return null;
        }

        if (LanguageSelectScreen != null)
            GameObject.Destroy(LanguageSelectScreen);

        var task = StartEulaScreen();
        while (!task.IsCompleted) yield return null;
    }
    private static void UpdateLanguageSelectText()
    {
        if (languageSelectText == null) return;
        switch (selectedLanguage)
        {
            case Localization.Language.English:
                languageSelectText.text = "Select Your Language";
                break;
            case Localization.Language.Spanish:
                languageSelectText.text = "Seleccione su idioma\n<color=red>No se aplicará en todas partes.</color>";
                break;
            case Localization.Language.French:
                languageSelectText.text = "Sélectionnez votre langue\n<color=red>Cela ne sera pas appliqué partout.</color>";
                break;
            case Localization.Language.Welsh:
                languageSelectText.text = "Dewiswch eich iaith\n<color=red>Ni fydd yn cael ei gymhwyso ym mhobman.</color>";
                break;
            default:
                languageSelectText.text = "Select Your Language";
                break;
        }
    }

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
        loadingAudioSource.volume = 0.5f;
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
        if (PlayerPrefs.HasKey("GPhys_EulaAccepted_Updated"))
        {
            if (PlayerPrefs.GetInt("GPhys_EulaAccepted_Updated", 0) == 1)
            {
                Console.WriteLine("[LoadingScreen] EULA already accepted, skipping EULA screen.");
                StopEulaScreen();
                return;
            }
        }

        Console.WriteLine("[LoadingScreen] Starting EULA screen...");
        AssetBundle bundle = await LoadOrGetCachedAssetBundleAsync("GPhys.LocalRes.gpls", Assembly.GetExecutingAssembly());
        eulaScreen = GameObject.Instantiate(bundle.LoadAsset<GameObject>("eulaAcceptScreen"), GorillaTagger.Instance.bodyCollider.gameObject.transform);
        eulaScreen.transform.localPosition = new Vector3(0, 0, 0);
        eulaScreen.transform.localRotation = Quaternion.identity;

        eulaAudioSource = new GameObject("EULA_Mus_GPhys").AddComponent<AudioSource>();
        eulaAudioSource.clip = bundle.LoadAsset<AudioClip>("Vague Voices");
        eulaAudioSource.loop = true;
        eulaAudioSource.Play();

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
                    PlayerPrefs.SetInt("GPhys_EulaAccepted_Updated", 1);
                    PlayerPrefs.Save();

                    // Disable EULA Canvas
                    var eulaCanvas = eulaScreen.transform.FindBone("Canvas")?.GetComponent<Canvas>();
                    if (eulaCanvas != null)
                        eulaCanvas.enabled = false;

                    // Enable TelemetryConsent
                    telemetryConsentScreen = eulaScreen.transform.FindBone("TelementryConsent")?.gameObject;
                    if (telemetryConsentScreen != null)
                        telemetryConsentScreen.SetActive(true);

                    coroutineHost.StartCoroutine(WaitForTelemetryConsent());
                    Console.WriteLine("[LoadingScreen] EULA accepted, showing telemetry consent.");
                    break;
                }
            }
            yield return null;
        }
        Console.WriteLine("[LoadingScreen] Input processing complete.");
    }
    public static IEnumerator WaitForTelemetryConsent()
    {
        Console.WriteLine("[LoadingScreen] Waiting for telemetry consent...");
        bool consentGiven = false;
        bool wasAlreadyHoldingDownButton = ControllerInputPoller.instance.rightControllerPrimaryButton || Keyboard.current.aKey.isPressed;
        float holdTime = 0f;
        float requiredHoldTime = 5f;
        bool holdingAccept = false;
        bool holdingDeny = false;
        TextMeshProUGUI consentText = telemetryConsentScreen.transform.FindBone("Panel (1)").FindBone("Text (TMP)")?.GetComponent<TextMeshProUGUI>();
        TextMeshProUGUI noConsentText = telemetryConsentScreen.transform.FindBone("Panel (1)").FindBone("Text (TMP) (1)")?.GetComponent<TextMeshProUGUI>();
        string originalConsentText = consentText != null ? consentText.text : "";
        string originalNoConsentText = noConsentText != null ? noConsentText.text : "";

        eulaScreen.layer = LayerMask.NameToLayer("MetaReportScreen");
        eulaScreen.transform.GetComponentsInChildren<Transform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));
        eulaScreen.transform.GetComponentsInChildren<RectTransform>().ForEach(t => t.gameObject.layer = LayerMask.NameToLayer("MetaReportScreen"));


        while (!consentGiven)
        {
            if (wasAlreadyHoldingDownButton)
            {
                // Wait until they release the button before accepting input, to prevent accidental consent from holding down the button during EULA acceptance
                if (!ControllerInputPoller.instance.rightControllerPrimaryButton && !Keyboard.current.aKey.isPressed &&
                    !ControllerInputPoller.instance.rightControllerSecondaryButton && !Keyboard.current.bKey.isPressed)
                {
                    wasAlreadyHoldingDownButton = false;
                    Console.WriteLine("[LoadingScreen] Button released, now accepting telemetry consent input.");
                }
                yield return null;
                continue;
            }

            bool acceptPressed = ControllerInputPoller.instance.rightControllerPrimaryButton || Keyboard.current.aKey.isPressed;
            bool denyPressed = ControllerInputPoller.instance.rightControllerSecondaryButton || Keyboard.current.bKey.isPressed;

            if (acceptPressed)
            {
                if (!holdingAccept)
                {
                    holdingAccept = true;
                    holdTime = 0f;
                }
                consentText.text = $"Holding... {holdTime:F1}s";
                holdTime += Time.deltaTime;
                if (holdTime >= requiredHoldTime)
                {
                    PlayerPrefs.SetInt("GPhys_TelemetryConsent", 1);
                    PlayerPrefs.Save();
                    consentGiven = true;
                }
            }
            else if (denyPressed)
            {
                if (!holdingDeny)
                {
                    holdingDeny = true;
                    holdTime = 0f;
                }
                holdTime += Time.deltaTime;
                noConsentText.text = $"Holding... {holdTime:F1}s";
                if (holdTime >= requiredHoldTime)
                {
                    PlayerPrefs.SetInt("GPhys_TelemetryConsent", 0);
                    PlayerPrefs.Save();
                    consentGiven = true;
                }
            }
            else
            {
                holdingAccept = false;
                holdingDeny = false;
                holdTime = 0f;
                if (consentText != null)
                    consentText.text = originalConsentText;
                if (noConsentText != null)
                    noConsentText.text = originalNoConsentText;
            }

            yield return null;
        }

        if (telemetryConsentScreen != null)
            telemetryConsentScreen.SetActive(false);

        StopEulaScreen();
        Console.WriteLine("[LoadingScreen] Telemetry consent processed, proceeding to cleanup.");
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

        Camera.main.cullingMask = originalLayerMask;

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
                if (!PlayerPrefs.HasKey("GPhys_EulaAccepted_Updated") || PlayerPrefs.GetInt("GPhys_EulaAccepted_Updated", 0) == 0 || !PlayerPrefs.HasKey("GPhys_SelectedLanguage"))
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
        if (GameObject.Find("Miscellaneous Scripts/PrivateUIRoom_HandRays/UIRoot/") != null)
        {
            GameObject.Find("Miscellaneous Scripts/PrivateUIRoom_HandRays/UIRoot/").SetActive(false);
        }
    }

    public static IEnumerator waitForCleanupThenEula()
    {
        CleanupLoadingScreen();
        yield return new WaitForEndOfFrame();

        var task = StartLanguageSelectScreen();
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

        if (firstLoad && !((!PlayerPrefs.HasKey("GPhys_EulaAccepted_Updated") || PlayerPrefs.GetInt("GPhys_EulaAccepted_Updated", 0) == 0)))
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
