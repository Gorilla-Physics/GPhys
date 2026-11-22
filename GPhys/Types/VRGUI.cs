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

using GPhys.Types.Achievements;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.UIElements;
using UnityEngine.XR;
using Button = UnityEngine.UI.Button;

namespace GPhys.Types
{
    public class VRGUI : Singleton<VRGUI>
    {
        public class Caption
        {
            public string text;
            public Color color;
            public float visibleTime; // full opacity duration
            public float fadeTime;    // time to fade out
            private float timer;

            public Caption(string text, Color color, float visibleTime, float fadeTime)
            {
                this.text = text;
                this.color = color;
                this.visibleTime = visibleTime;
                this.fadeTime = fadeTime;
                this.timer = visibleTime + fadeTime;
            }

            public void UpdateTimer(float deltaTime)
            {
                timer -= deltaTime;
            }

            public bool IsExpired()
            {
                return timer <= 0f;
            }

            public Color GetCurrentColor()
            {
                if (timer > fadeTime)
                {
                    // Still in full visible time
                    return new Color(color.r, color.g, color.b, 1f);
                }
                else
                {
                    // Fading out
                    float alpha = Mathf.Clamp01(timer / fadeTime);
                    return new Color(color.r, color.g, color.b, alpha);
                }
            }

            public string GetColoredText()
            {
                Color currentColor = GetCurrentColor();
                string hex = ColorUtility.ToHtmlStringRGBA(currentColor);
                return $"<color=#{hex}>{text}</color>";
            }
        }

        private List<Caption> activeCaptions = new List<Caption>();
        private Queue<Caption> captionQueue = new Queue<Caption>();
        private Coroutine sequentialCaptionCoroutine;
        private bool isDisplayingSequentialCaptions = false;

        public GameObject vrGuiObject;
        public Canvas vrGuiCanvas;
        public TextMeshProUGUI healthMeter;
        public TextMeshProUGUI shieldMeter;

        public Canvas LoadingCanvas;

        public bool isVRGuiEnabled = true;
        public bool wasHealthJustChanged = false;
        public bool wasShieldJustChanged = false;

        private float healthChangedTimer = 0f;
        private const float healthChangedDuration = 5f;
        private float shieldChangedTimer = 0f;
        private const float shieldChangedDuration = 5f;

        private Coroutine fadeCoroutine;
        private bool lastIsVRGuiEnabled = true;
        private CanvasGroup canvasGroup;

        public Canvas chapterTextCanvas;
        public TextMeshProUGUI chapterText;

        public Canvas captionsCanvas;
        public TextMeshProUGUI captionsText;

        public Canvas achievementsCanvas;
        public TextMeshProUGUI achievementTitle;
        public TextMeshProUGUI achievementDesc;
        public RawImage achievementImage;
        public GameObject achievementRoot;

        // Chapter text state tracking
        private bool isChapterTextVisible = false;

        private bool lastIsChapterTextVisible = false;
        private CanvasGroup chapterCanvasGroup;
        private Coroutine chapterFadeCoroutine;
        private float chapterTextTimer = 0f;
        private const float chapterTextDuration = 3f;

        // caption stuff
        private bool isCaptionsVisible = false;

        private bool lastIsCaptionsVisible = false;
        private CanvasGroup captionsCanvasGroup;
        private Coroutine captionsFadeCoroutine;
        private float captionsTimer = 0f;
        private const float captionsDuration = 5f;

        private Transform introStage1;
        private Transform introStage2;
        private CanvasGroup introCanvasGroup;
        private Coroutine currentIntroCoroutine;
        internal bool IsHEVIntroReady { get; private set; }

        public Transform CameraTarget;
        public bool matchCameraFOV = false;

        public Plugin.HealthType healthType = Plugin.HealthType.ShowHealthOnHarmAndRequest;

        public Dictionary<GTHealth.DamageType, GameObject> healthDict;

        public Canvas NotificationsCanvas;
        public Transform NotificationParent;

        public Canvas ConsoleCanvas;
        public RectTransform ConsoleHoldPoint;
        public TextMeshProUGUI ConsoleText;
        public TMP_InputField ConsoleInput; // fuck you TMP i had to decompile unity just to find out what the name of the assembly was 
        public Button ConsoleEnterButton; // alternative to pressing enter because some people wanna be cool
        public bool isConsoleVisible = false;
        public TextMeshProUGUI AutoFillConsole;

        private void Awake()
        {
            CameraTarget = GorillaTagger.Instance.bodyCollider.transform;
            if (vrGuiCanvas != null)
            {
                canvasGroup = vrGuiCanvas.GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                {
                    canvasGroup = vrGuiCanvas.gameObject.AddComponent<CanvasGroup>();
                }
                canvasGroup.alpha = isVRGuiEnabled ? 1f : 0f;
            }

            // Initialize chapter text canvas group
            if (chapterTextCanvas != null)
            {
                chapterCanvasGroup = chapterTextCanvas.GetComponent<CanvasGroup>();
                if (chapterCanvasGroup == null)
                {
                    chapterCanvasGroup = chapterTextCanvas.gameObject.AddComponent<CanvasGroup>();
                }
                chapterCanvasGroup.alpha = 0f;
                chapterTextCanvas.gameObject.SetActive(false);
            }

            StartCoroutine(thingyfgdsg());

            // Set healthType from Plugin config if available
            if (Plugin.HealthDisplayType != null)
            {
                healthType = Plugin.HealthDisplayType.Value;
            }

            Debug.Log(vrGuiObject == null);
            Debug.Log(vrGuiCanvas == null);
            Debug.Log("higdfg");
        }
        private void InitializeIntroElements()
        {
            Transform introRoot = findBone("Intro");
            if (introRoot != null)
            {
                introStage1 = findBone("Stage1");
                introStage2 = findBone("Stage2");

                introCanvasGroup = introRoot.GetComponent<CanvasGroup>();
                if (introCanvasGroup == null)
                {
                    introCanvasGroup = introRoot.gameObject.AddComponent<CanvasGroup>();
                }
                introCanvasGroup.alpha = 0f;
                introRoot.gameObject.SetActive(false);
            }
        }
        internal void StartHEVIntro(bool fullIntro, float logonDuration)
        {
            if (introStage1 == null || introStage2 == null) return;

            if (currentIntroCoroutine != null)
                StopCoroutine(currentIntroCoroutine);

            introStage1.gameObject.SetActive(true);
            introStage2.gameObject.SetActive(false);
            introCanvasGroup.alpha = 1f;
            introCanvasGroup.gameObject.SetActive(true);

            // Animate title, description, and standby text
            StartCoroutine(TypewriteEffect(findBone("TitleHEV")?.GetComponent<TextMeshProUGUI>(), 0.03f));
            StartCoroutine(TypewriteEffect(findBone("DescHEV")?.GetComponent<TextMeshProUGUI>(), 0.02f));
            StartCoroutine(TypewriteEffect(findBone("Standby")?.GetComponent<TextMeshProUGUI>(), 0.1f));

            currentIntroCoroutine = fullIntro ? null : StartCoroutine(HideShortIntro(logonDuration));
        }

        private IEnumerator HideShortIntro(float logonDuration)
        {
            yield return new WaitForSeconds(logonDuration);
            yield return FadeCanvasGroup(introCanvasGroup, 0f, 1f);
            introCanvasGroup.gameObject.SetActive(false);
            currentIntroCoroutine = null;
        }

        internal void CancelHEVIntro()
        {
            if (currentIntroCoroutine != null)
            {
                StopCoroutine(currentIntroCoroutine);
                currentIntroCoroutine = null;
            }

            if (introCanvasGroup != null)
                introCanvasGroup.gameObject.SetActive(false);
        }

        internal void ShowHEVIntroStage2()
        {
            if (introStage1 == null || introStage2 == null) return;

            // The prefab has all four panels enabled. Reveal them as their voice cues play.
            findBone("ReactiveArmorSys")?.gameObject.SetActive(false);
            findBone("ACS")?.gameObject.SetActive(false);
            findBone("AMSC")?.gameObject.SetActive(false);
            findBone("HEVWidget")?.gameObject.SetActive(false);
            introStage1.gameObject.SetActive(false);
            introStage2.gameObject.SetActive(true);
        }

        public IEnumerator ShowHEVWidget()
        {
            Transform hevWidget = findBone("HEVWidget");
            if (hevWidget == null) yield break;

            hevWidget.gameObject.SetActive(true);

            Transform hevCalc = findBone("HEVCalc");
            if (hevCalc != null)
            {
                // Show "Calculating..." for 5 seconds
                TextMeshProUGUI calculateHEV = findBone("CalculateHEV")?.GetComponent<TextMeshProUGUI>();
                findBone("CalculateHEVFinished").gameObject.SetActive(false);
                findBone("HeightHEV").gameObject.SetActive(false);
                findBone("WeightHEV").gameObject.SetActive(false);
                if (calculateHEV != null)
                {
                    yield return StartCoroutine(TypewriteEffect(calculateHEV, 0.05f));
                    yield return new WaitForSeconds(5f);

                    findBone("CalculateHEVFinished").gameObject.SetActive(true);
                    findBone("HeightHEV").gameObject.SetActive(true);
                    findBone("WeightHEV").gameObject.SetActive(true);

                    StartCoroutine(TypewriteEffect(findBone("CalculateHEVFinished")?.GetComponent<TextMeshProUGUI>(), 0.03f));
                    StartCoroutine(TypewriteEffect(findBone("HeightHEV")?.GetComponent<TextMeshProUGUI>(), 0.05f));
                    StartCoroutine(TypewriteEffect(findBone("WeightHEV")?.GetComponent<TextMeshProUGUI>(), 0.05f));
                }
            }
        }

        public IEnumerator ShowReactiveArmorSystem()
        {
            Transform rasSystem = findBone("ReactiveArmorSys");
            if (rasSystem == null) yield break;

            CanvasGroup rasGroup = rasSystem.GetComponent<CanvasGroup>();
            if (rasGroup == null) rasGroup = rasSystem.gameObject.AddComponent<CanvasGroup>();

            rasSystem.gameObject.SetActive(true);
            yield return StartCoroutine(FadeCanvasGroup(rasGroup, 1f, 0.5f));

            // Update status to READY with delays
            yield return StartCoroutine(UpdateStatusWithDelay(findBone("ReadyRAS1")?.GetComponent<TextMeshProUGUI>(), "READY", 0.5f));
            yield return StartCoroutine(UpdateStatusWithDelay(findBone("ReadyRAS2")?.GetComponent<TextMeshProUGUI>(), "READY", 0.5f));
            yield return StartCoroutine(UpdateStatusWithDelay(findBone("ReadyRAS3")?.GetComponent<TextMeshProUGUI>(), "READY", 0.5f));
        }

        public IEnumerator ShowAtmosphericControlSystem()
        {
            // Hide reactive armor first
            Transform rasSystem = findBone("ReactiveArmorSys");
            if (rasSystem != null)
            {
                CanvasGroup rasGroup = rasSystem.GetComponent<CanvasGroup>();
                if (rasGroup != null)
                {
                    yield return StartCoroutine(FadeCanvasGroup(rasGroup, 0f, 0.3f));
                }
                rasSystem.gameObject.SetActive(false);
            }

            Transform acsSystem = findBone("ACS");
            if (acsSystem == null) yield break;

            CanvasGroup acsGroup = acsSystem.GetComponent<CanvasGroup>();
            if (acsGroup == null) acsGroup = acsSystem.gameObject.AddComponent<CanvasGroup>();

            acsSystem.gameObject.SetActive(true);
            yield return StartCoroutine(FadeCanvasGroup(acsGroup, 1f, 0.5f));

            yield return StartCoroutine(UpdateStatusWithDelay(findBone("ActivatedACS1")?.GetComponent<TextMeshProUGUI>(), "ACTIVE", 0.5f));
            yield return StartCoroutine(UpdateStatusWithDelay(findBone("ActivatedACS2")?.GetComponent<TextMeshProUGUI>(), "ACTIVE", 0.5f));
        }

        public IEnumerator ShowAutoMedicSystem()
        {
            // Hide atmospheric system first
            Transform acsSystem = findBone("ACS");
            if (acsSystem != null)
            {
                CanvasGroup acsGroup = acsSystem.GetComponent<CanvasGroup>();
                if (acsGroup != null)
                {
                    yield return StartCoroutine(FadeCanvasGroup(acsGroup, 0f, 0.3f));
                }
                acsSystem.gameObject.SetActive(false);
            }

            Transform amscSystem = findBone("AMSC");
            if (amscSystem == null) yield break;

            CanvasGroup amscGroup = amscSystem.GetComponent<CanvasGroup>();
            if (amscGroup == null) amscGroup = amscSystem.gameObject.AddComponent<CanvasGroup>();

            amscSystem.gameObject.SetActive(true);
            yield return StartCoroutine(FadeCanvasGroup(amscGroup, 1f, 0.5f));

            yield return StartCoroutine(UpdateStatusWithDelay(findBone("ReadyAMSC1")?.GetComponent<TextMeshProUGUI>(), "READY", 0.5f));
            yield return StartCoroutine(UpdateStatusWithDelay(findBone("ReadyAMSC2")?.GetComponent<TextMeshProUGUI>(), "READY", 0.5f));
            yield return StartCoroutine(UpdateStatusWithDelay(findBone("ReadyAMSC3")?.GetComponent<TextMeshProUGUI>(), "READY", 0.5f));
        }

        public IEnumerator HideAllIntroElements()
        {
            Transform introRoot = findBone("Intro");
            if (introRoot != null && introCanvasGroup != null)
            {
                yield return StartCoroutine(FadeCanvasGroup(introCanvasGroup, 0f, 1f));
                introRoot.gameObject.SetActive(false);
            }
            yield return new WaitForSeconds(8f);
            if(PlayerPrefs.GetInt("GotNotifFirst") == 0)
            {
                NotificationSystem.Instance.ShowNotification(NotificationSystem.NotificationType.Hint, "You can equip the toolgun by holding Grip while putting your hand behind your back.", 5f);
                yield return new WaitForSeconds(1.5f);
                NotificationSystem.Instance.ShowNotification(NotificationSystem.NotificationType.Generic, "You can open the GPhys PC Menu by holding \"R\"", 5f);
                yield return new WaitForSeconds(1.5f);
                NotificationSystem.Instance.ShowNotification(NotificationSystem.NotificationType.Hint, "Thank you for using GPhys, Have fun!", 5f);
                PlayerPrefs.SetInt("GotNotifFirst", 1);
            }
        }

        // Helper methods
        private IEnumerator TypewriteEffect(TextMeshProUGUI textComponent, float charDelay)
        {
            if (textComponent == null) yield break;

            string fullText = textComponent.text;

            textComponent.text = "";
            textComponent.gameObject.SetActive(true);

            for (int i = 0; i <= fullText.Length; i++)
            {
                textComponent.text = fullText.Substring(0, i) + "..."; // example: someth...
                yield return new WaitForSeconds(charDelay);
            }
            textComponent.text = fullText; // ensure full text is shown at the end
        }

        private IEnumerator FadeCanvasGroup(CanvasGroup group, float targetAlpha, float duration)
        {
            if (group == null) yield break;

            float startAlpha = group.alpha;
            float time = 0f;

            while (time < duration)
            {
                time += Time.deltaTime;
                group.alpha = Mathf.Lerp(startAlpha, targetAlpha, time / duration);
                yield return null;
            }
            group.alpha = targetAlpha;
        }

        private IEnumerator FadeTextColor(TextMeshProUGUI text, Color targetColor, float duration)
        {
            if (text == null) yield break;

            Color startColor = text.color;
            float time = 0f;

            while (time < duration)
            {
                time += Time.deltaTime;
                text.color = Color.Lerp(startColor, targetColor, time / duration);
                yield return null;
            }
            text.color = targetColor;
        }

        private IEnumerator UpdateStatusWithDelay(TextMeshProUGUI statusText, string newText, float delay)
        {
            if (statusText == null) yield break;

            yield return new WaitForSeconds(delay);
            statusText.text = newText;
        }
        public IEnumerator thingyfgdsg()
        {
            yield return new WaitForSeconds(1f);

            if (vrGuiObject != null)
            {
                achievementRoot = findBone("Achievements")?.gameObject;
                if (achievementRoot != null)
                {
                    achievementTitle = findBone("Title")?.GetComponent<TextMeshProUGUI>();
                    achievementDesc = findBone("Desc")?.GetComponent<TextMeshProUGUI>();
                    achievementImage = findBone("Icon")?.GetComponent<RawImage>();
                }
            }
            else
            {
                Debug.LogError("[VRGUI] vrGuiObject is not assigned! Please assign it in the Inspector.");
            }
            if (achievementsCanvas != null)
            {
                Debug.Log("[VRGUI] achievementsCanvas found.");
                var canvasGroup = achievementsCanvas.AddComponent<CanvasGroup>();
                if (canvasGroup != null)
                {
                    canvasGroup.alpha = 0f;
                }
                achievementsCanvas.gameObject.SetActive(false);
            }
            LoadingCanvas = findBone("LoadingScreen").GetComponent<Canvas>();
            if (LoadingCanvas != null)
            {
                LoadingCanvas.gameObject.SetActive(false);
            }
            InitializeIntroElements();

            ConsoleCanvas = findBone("Console")?.GetComponent<Canvas>();
            ConsoleHoldPoint = findBone("Jew") as RectTransform;
            /*
             *         public Canvas ConsoleCanvas;
        public RectTransform ConsoleHoldPoint;
        public TextMeshProUGUI ConsoleText;
        public TMP_InputField ConsoleInput; // fuck you TMP i had to decompile unity just to find out what the name of the assembly was 
        public Button ConsoleEnterButton; // alternative to pressing enter because some people wanna be cool
        public bool isConsoleVisible = false;
        public TextMeshProUGUI AutoFillConsole;*/
            ConsoleText = findBone("ConsoleText").GetComponent<TextMeshProUGUI>();
            ConsoleInput = findBone("InputField (TMP)").GetComponent<TMP_InputField>();
            ConsoleEnterButton = findBone("Submit").GetComponent<Button>();
            AutoFillConsole = findBone("TheThing").GetChild(0).GetComponent<TextMeshProUGUI>();
            ConsoleEnterButton.onClick.AddListener(() => GConsole.Instance.OnCommandEntered(ConsoleInput.text));
            ConsoleInput.onSubmit.AddListener((s) => OnConsoleSubmit(s));
            ConsoleText.text = "";
            ConsoleInput.text = "";
            AutoFillConsole.text = "";
            AutoFillConsole.transform.parent.gameObject.SetActive(false);

            /// Current gameobject names:
            /// HeatDamage
            /// DrownDamage
            /// FallDamage
            /// ColdDamage
            /// PoisionDamage
            /// RadiationDamage
            /// ShockDamage
            healthDict = new Dictionary<GTHealth.DamageType, GameObject>();

            void AddDamageType(GTHealth.DamageType type, string name)
            {
                var bone = findBone(name);
                if (bone != null)
                    healthDict[type] = bone.gameObject;
                else
                    Debug.LogWarning($"Bone '{name}' not found for {type}");
            }

            NotificationParent = findBone("Array");
            NotificationSystem.Instance.notificationParent = NotificationParent.gameObject;

            AddDamageType(GTHealth.DamageType.Burn, "HeatDamage");
            AddDamageType(GTHealth.DamageType.Drown, "DrownDamage");
            AddDamageType(GTHealth.DamageType.Fall, "FallDamage");
            AddDamageType(GTHealth.DamageType.Freeze, "ColdDamage");
            AddDamageType(GTHealth.DamageType.Poison, "PoisonDamage");
            AddDamageType(GTHealth.DamageType.Radiation, "RadiationDamage");
            AddDamageType(GTHealth.DamageType.Shock, "ShockDamage");
            AddDamageType(GTHealth.DamageType.Acid, "RadiationDamage");
            AddDamageType(GTHealth.DamageType.Sonic, "ShockDamage");

            if (!XRSettings.isDeviceActive)
            {
                vrGuiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                chapterTextCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                LoadingCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                captionsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                achievementsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                introCanvasGroup.gameObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                NotificationsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                ConsoleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;

                RectTransform consoleRect = ConsoleCanvas.transform as RectTransform;
                if (consoleRect != null)
                {
                    consoleRect.anchorMin = new Vector2(0.5f, 0.5f);
                    consoleRect.anchorMax = new Vector2(0.5f, 0.5f);
                    consoleRect.pivot = new Vector2(0.5f, 0.5f);
                    consoleRect.anchoredPosition = Vector2.zero;
                    float referenceWidth = 1920f;
                    float referenceHeight = 1080f;
                    float scaleX = Screen.width / referenceWidth;
                    float scaleY = Screen.height / referenceHeight;
                    float scale = Mathf.Min(scaleX, scaleY) * 2.1f;
                    consoleRect.localScale = new Vector3(scale, scale, 1f);
                    ConsoleCanvas.gameObject.GetComponent<CanvasScaler>().scaleFactor = 3f;
                }

                RectTransform loadRect = LoadingCanvas.transform as RectTransform;
                // just centre of the screen.
                if (loadRect != null)
                {
                    loadRect.anchorMin = new Vector2(0.5f, 0.5f);
                    loadRect.anchorMax = new Vector2(0.5f, 0.5f);
                    loadRect.pivot = new Vector2(0.5f, 0.5f);
                    loadRect.anchoredPosition = Vector2.zero;

                    float referenceWidth = 1920f;
                    float referenceHeight = 1080f;
                    float scaleX = Screen.width / referenceWidth;
                    float scaleY = Screen.height / referenceHeight;
                    float scale = Mathf.Min(scaleX, scaleY) * 2.1f;

                    loadRect.localScale = new Vector3(scale, scale, 1f);
                }

                // make some PC adjustments, for example : the health bar should be in the bottom left corner of the screen
                // normally the rect pos is -239.6871, -181.5249, but we should calculate it based on screen size and get the bottom left corner
                // so it doesn’t just look like I lazily put it directly in the corner
                RectTransform healthRect = healthMeter.transform.parent as RectTransform;

                if (healthRect != null)
                {
                    // Set anchor to bottom-left
                    healthRect.anchorMin = new Vector2(0f, 0f);
                    healthRect.anchorMax = new Vector2(0f, 0f);
                    healthRect.pivot = new Vector2(0f, 0f);

                    // Offset from screen edges
                    float offsetX = 30f;
                    float offsetY = 30f;

                    // Apply position relative to screen size
                    healthRect.anchoredPosition = new Vector2(offsetX, offsetY);

                    // Dynamic scaling based on screen size, 4x bigger than before
                    float referenceWidth = 1920f;
                    float referenceHeight = 1080f;
                    float scaleX = Screen.width / referenceWidth;
                    float scaleY = Screen.height / referenceHeight;
                    float scale = Mathf.Min(scaleX, scaleY) * 2.1f;

                    healthRect.localScale = new Vector3(scale, scale, 1f);
                }

                // shield is the exact same as healthrect, just moved -170.71696 in X axis (-239.6871 (health meter parent x) minus -68.97014 (shield meter parent x))
                RectTransform shieldRect = shieldMeter.transform.parent as RectTransform;
                if (shieldRect != null)
                {
                    // be right next to health rect (which would be -170.71696 change in x axis, and the end result normally (on vr) is -68.97014)
                    // now lets make that work on PC

                    // Set anchor to bottom-left
                    shieldRect.anchorMin = new Vector2(0f, 0f);
                    shieldRect.anchorMax = new Vector2(0f, 0f);

                    shieldRect.pivot = new Vector2(0f, 0f);
                    // Offset from screen edges
                    float offsetX = 30f + (310.71696f * (Screen.width / 1920f));
                    float offsetY = 30f;
                    // Apply position relative to screen size
                    shieldRect.anchoredPosition = new Vector2(offsetX, offsetY);
                    // Dynamic scaling based on screen size, 4x bigger than before
                    float referenceWidth = 1920f;
                    float referenceHeight = 1080f;
                    float scaleX = Screen.width / referenceWidth;
                    float scaleY = Screen.height / referenceHeight;
                    float scale = Mathf.Min(scaleX, scaleY) * 2.1f;
                    shieldRect.localScale = new Vector3(scale, scale, 1f);
                }

                // exactly the same as healthbar, but its on the right instead of the left
                RectTransform achievementRect = findBone("Achived") as RectTransform;
                Debug.Log("[VRGUI] achievementRect: " + achievementRect);

                if (achievementRect != null)
                {
                    // Set anchor to bottom-right
                    achievementRect.anchorMin = new Vector2(1f, 0f);
                    achievementRect.anchorMax = new Vector2(1f, 0f);
                    achievementRect.pivot = new Vector2(1f, 0f);
                    // Offset from screen edges
                    float offsetX = -30f;
                    float offsetY = 30f;
                    // Apply position relative to screen size
                    achievementRect.anchoredPosition = new Vector2(offsetX, offsetY);
                    // Dynamic scaling based on screen size, 4x bigger than before
                    float referenceWidth = 1920f;
                    float referenceHeight = 1080f;
                    float scaleX = Screen.width / referenceWidth;
                    float scaleY = Screen.height / referenceHeight;
                    float scale = Mathf.Min(scaleX, scaleY) * 2.1f;
                    achievementRect.localScale = new Vector3(scale, scale, 1f);
                }

                RectTransform sexRect = findBone("Notifications") as RectTransform;

                if (sexRect != null)
                {
                    // Set anchor to bottom-left
                    sexRect.anchorMin = new Vector2(0f, 0f);
                    sexRect.anchorMax = new Vector2(0f, 0f);
                    sexRect.pivot = new Vector2(0f, 0f);

                    // Offset from screen edges
                    float offsetX = 30f;
                    float offsetY = 30f;

                    // Apply position relative to screen size
                    sexRect.anchoredPosition = new Vector2(offsetX, offsetY);

                    // Dynamic scaling based on screen size, 4x bigger than before
                    float referenceWidth = 1920f;
                    float referenceHeight = 1080f;
                    float scaleX = Screen.width / referenceWidth;
                    float scaleY = Screen.height / referenceHeight;
                    float scale = Mathf.Min(scaleX, scaleY) * 2.1f;

                    sexRect.localScale = new Vector3(scale, scale, 1f);
                }

                // Warning setup above health bar
                RectTransform goonRect = findBone("Warnings") as RectTransform;
                // Warning setup
                RectTransform goonRect2 = findBone("Warning") as RectTransform;

                if (goonRect2 != null && healthRect != null)
                {
                    // Ensure canvas overlay
                    Canvas canvas = goonRect2.GetComponentInParent<Canvas>();
                    if (canvas != null) canvas.renderMode = RenderMode.ScreenSpaceOverlay;

                    // Anchor bottom-left
                    goonRect2.anchorMin = new Vector2(0f, 0f);
                    goonRect2.anchorMax = new Vector2(0f, 0f);
                    goonRect2.pivot = new Vector2(0f, 0f);

                    // Calculate offsets based on your manual placement
                    // Your editor local position: (-616.8593, -191.619) at 1920x1080
                    float manualX = -516.8593f;
                    float manualY = -191.619f;

                    // Convert to bottom-left anchored position
                    // Health bar offset is already 30,30, so we offset relative to that
                    float scaleX = Screen.width / 1920f;
                    float scaleY = Screen.height / 1080f;

                    goonRect2.anchoredPosition = new Vector2(manualX * scaleX + 30f, manualY * scaleY + 30f);

                    // Match scaling
                    float scale = Mathf.Min(scaleX, scaleY);
                    goonRect2.localScale = new Vector3(scale, scale, 1f);
                }
                // Calculate NotificationParent anchoredPosition based on screen size
                float referenceWidth67 = 1920f;
                float referenceHeight67 = 1080f;
                float scaleX67 = Screen.width / referenceWidth67;
                float scaleY67 = Screen.height / referenceHeight67;
                float scale67 = Mathf.Min(scaleX67, scaleY67);

                // Original position at 1920x1080: (816.5002f, -481.7444f)
                Vector2 referencePosition = new Vector2(816.5002f, -481.7444f);

                // Cast to RectTransform
                RectTransform rect = NotificationParent.GetComponent<RectTransform>();

                rect.anchoredPosition = referencePosition * scale67;

                // Adjust scale based on screen size
                Vector3 referenceScale = new Vector3(2.1f, 2.1f, 1f);
                rect.localScale = new Vector3(
                    referenceScale.x * scale67,
                    referenceScale.y * scale67,
                    referenceScale.z
                );

                // do the same for chapter text, but just make it larger and dont change the position unless its scaling related
                RectTransform chapterRect = chapterText.rectTransform as RectTransform;

                if (chapterRect != null)
                {
                    // Keep existing anchors, pivot, and position
                    Vector2 originalAnchoredPos = chapterRect.anchoredPosition;

                    // Move captions down 2x
                    float moveDownAmount = 1.5f * Mathf.Abs(originalAnchoredPos.y);
                    Vector2 newAnchoredPos = new Vector2(
                        originalAnchoredPos.x,
                        originalAnchoredPos.y - moveDownAmount
                    );

                    // Dynamic scaling based on screen size, 1.8x bigger
                    float referenceWidth = 1920f;
                    float referenceHeight = 1080f;
                    float scaleX = Screen.width / referenceWidth;
                    float scaleY = Screen.height / referenceHeight;
                    float scale = Mathf.Min(scaleX, scaleY) * 1.2f;

                    chapterRect.localScale = new Vector3(scale, scale, 1f);

                    // Reapply original position in case scaling affects layout
                    chapterRect.anchoredPosition = newAnchoredPos;
                }

                // and captions... do the same as chapter text, but move them down 2x
                RectTransform captionsRect =
                    captionsText.rectTransform.parent.parent as RectTransform;

                if (captionsRect != null)
                {
                    // Keep existing anchors and pivot
                    Vector2 originalAnchoredPos = captionsRect.anchoredPosition;

                    // Move captions down 2x
                    float moveDownAmount = 2f * Mathf.Abs(originalAnchoredPos.y);
                    Vector2 newAnchoredPos = new Vector2(
                        originalAnchoredPos.x,
                        originalAnchoredPos.y - moveDownAmount
                    );

                    // Dynamic scaling based on screen size, 3x bigger
                    float referenceWidth = 1920f;
                    float referenceHeight = 1080f;
                    float scaleX = Screen.width / referenceWidth;
                    float scaleY = Screen.height / referenceHeight;
                    float scale = Mathf.Min(scaleX, scaleY) * 3f;

                    captionsRect.localScale = new Vector3(scale, scale, 1f);

                    // Apply new position
                    captionsRect.anchoredPosition = newAnchoredPos;
                }

                RectTransform introRect = introCanvasGroup.gameObject.GetComponent<RectTransform>();
                if (introRect != null)
                {
                    // Dynamic scaling based on screen size, 2x bigger
                    float referenceWidth = 1920f;
                    float referenceHeight = 1080f;
                    float scaleX = Screen.width / referenceWidth;
                    float scaleY = Screen.height / referenceHeight;
                    float scale = Mathf.Min(scaleX, scaleY) * 6f;
                    introRect.localScale = new Vector3(scale, scale, 1f);
                }
            }

            yield return new WaitForSeconds(1f);
            if (captionsCanvas != null)
            {
                captionsCanvasGroup = captionsCanvas.GetComponent<CanvasGroup>();
                if (captionsCanvasGroup == null)
                {
                    captionsCanvasGroup = captionsCanvas.gameObject.AddComponent<CanvasGroup>();
                }
                captionsCanvasGroup.alpha = 0f;
                captionsCanvas.gameObject.SetActive(false);
            }
            ConsoleHoldPoint.gameObject.SetActive(false);
            captionsText.text = "";
            StartCoroutine(FadeCaptionsText(0f, 0.1f));
            IsHEVIntroReady = true;
        }

        public void FixedUpdate()
        {
            if (vrGuiObject == null)
            {
                Debug.LogError("[VRGUI] vrGuiObject is not assigned.");
                return;
            }
            if (!isVRGuiEnabled)
                return;
            vrGuiObject.transform.position = CameraTarget.position;
            vrGuiObject.transform.rotation = CameraTarget.rotation;
        }

        private bool isDraggingConsole;
        private Vector2 dragOffset;
        private string lastAutofillInput = "";
        private List<string> lastAutofillSuggestions = new List<string>();
        private int autofillIndex = 0;
        public void Update()
        {
            // Update healthType from Plugin config if it changes at runtime
            if (Plugin.HealthDisplayType != null)
            {
                healthType = Plugin.HealthDisplayType.Value;
            }

            if (Keyboard.current.backquoteKey.wasPressedThisFrame)
            {
                isConsoleVisible = !isConsoleVisible;
                ConsoleCanvas.gameObject.SetActive(isConsoleVisible);
                ConsoleHoldPoint.gameObject.SetActive(isConsoleVisible);
            }
            if (isConsoleVisible)
            {
                if (Mouse.current == null)
                    return;

                Vector2 mousePos = Mouse.current.position.ReadValue();
                RectTransform parentRect = ConsoleHoldPoint.parent as RectTransform;

                if (Mouse.current.leftButton.wasPressedThisFrame)
                {
                    if (RectTransformUtility.RectangleContainsScreenPoint(ConsoleHoldPoint, mousePos, null))
                    {
                        isDraggingConsole = true;
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(
                            parentRect,       
                            mousePos,
                            null,
                            out Vector2 pointerLocalPoint
                        );
                        dragOffset = ConsoleHoldPoint.anchoredPosition - pointerLocalPoint;
                    }
                }

                if (Mouse.current.leftButton.isPressed && isDraggingConsole)
                {
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                        parentRect,             
                        mousePos,
                        null,
                        out Vector2 pointerLocalPoint
                    ))
                    {
                        ConsoleHoldPoint.anchoredPosition = pointerLocalPoint + dragOffset;
                    }
                }

                if (Mouse.current.leftButton.wasReleasedThisFrame)
                {
                    isDraggingConsole = false;
                }

                // autofill
                if (ConsoleInput.isFocused)
                {
                    string currentText = ConsoleInput.text;
                    string[] parts = currentText.Split(' ');
                    string commandPart = parts[0];

                    if (lastAutofillInput != commandPart)
                    {
                        lastAutofillInput = commandPart;
                        lastAutofillSuggestions = GConsole.Instance.GetAutofillTextAndValues(commandPart)
                            .OrderBy(s => !s.StartsWith(commandPart))
                            .ThenBy(s => LevenshteinDistance(s, commandPart))
                            .ToList();
                        autofillIndex = 0;
                    }

                    if (Keyboard.current.tabKey.wasPressedThisFrame && lastAutofillSuggestions.Count > 0)
                    {
                        string suggestion = lastAutofillSuggestions[autofillIndex];
                        autofillIndex = (autofillIndex + 1) % lastAutofillSuggestions.Count;
                        ConsoleInput.text = suggestion + (parts.Length > 1 ? " " + string.Join(" ", parts.Skip(1)) : "");

                        ConsoleInput.caretPosition = ConsoleInput.text.Length;
                        AutoFillConsole.text = "";
                    }
                    else if (lastAutofillSuggestions.Count > 0)
                    {
                        AutoFillConsole.text = lastAutofillSuggestions[autofillIndex];
                        if (!AutoFillConsole.transform.parent.gameObject.activeSelf)
                            AutoFillConsole.transform.parent.gameObject.SetActive(true);
                    }
                    else
                    {
                        AutoFillConsole.text = "";
                        if (AutoFillConsole.transform.parent.gameObject.activeSelf)
                            AutoFillConsole.transform.parent.gameObject.SetActive(false);
                    }
                }
            }

            // Determine isVRGuiEnabled based on healthType
            if (HEVSuit.Instance.hevEquiped)
            {
                if (
                    HEVSuit.Instance.currentIntroStage == HEVSuit.SuitIntroStage.VitalSign
                    || HEVSuit.Instance.currentIntroStage == HEVSuit.SuitIntroStage.None
                )
                {
                    if (HEVSuit.Instance.currentIntroStage == HEVSuit.SuitIntroStage.VitalSign)
                    {
                        isVRGuiEnabled = true;
                    }
                    else
                    {
                        switch (healthType)
                        {
                            case Plugin.HealthType.NeverShowHealth:
                                isVRGuiEnabled = false;
                                break;

                            case Plugin.HealthType.OnlyShowHealthOnHarm:
                                isVRGuiEnabled = wasHealthJustChanged;
                                break;

                            case Plugin.HealthType.OnlyShowHealthWhenRequested:
                                isVRGuiEnabled =
                                    Plugin.GetJoystickDown_NTS(false)
                                    || Keyboard.current.semicolonKey.isPressed;
                                break;

                            case Plugin.HealthType.ShowHealthOnHarmAndRequest:
                                isVRGuiEnabled =
                                    Plugin.GetJoystickDown_NTS(false)
                                    || wasHealthJustChanged
                                    || Keyboard.current.semicolonKey.isPressed;
                                break;

                            case Plugin.HealthType.AlwaysShowHealth:
                                isVRGuiEnabled = true;
                                break;

                            default:
                                isVRGuiEnabled =
                                    Plugin.GetJoystickDown_NTS(false)
                                    || wasHealthJustChanged
                                    || Keyboard.current.semicolonKey.isPressed;
                                break;
                        }
                    }
                }
            }
            else
            {
                // If HEV suit is not equipped, dont show health
                isVRGuiEnabled = false;
            }

            if (vrGuiObject == null)
            {
                Debug.LogError("[VRGUI] vrGuiObject is not assigned.");
                return;
            }

            // Handle chapter text timer
            if (isChapterTextVisible && chapterTextTimer > 0f)
            {
                chapterTextTimer -= Time.deltaTime;
                if (chapterTextTimer <= 0f)
                {
                    isChapterTextVisible = false;
                }
            }

            if (isCaptionsVisible && captionsTimer > 0f)
            {
                captionsTimer -= Time.deltaTime;
                if (captionsTimer <= 0f)
                {
                    isCaptionsVisible = false;
                }
            }

            // Detect change in isVRGuiEnabled and start fade
            if (isVRGuiEnabled != lastIsVRGuiEnabled)
            {
                if (fadeCoroutine != null)
                {
                    StopCoroutine(fadeCoroutine);
                }
                fadeCoroutine = StartCoroutine(FadeCanvas(isVRGuiEnabled ? 1f : 0f, 0.3f));
                lastIsVRGuiEnabled = isVRGuiEnabled;
            }

            // Detect change in chapter text visibility and start fade
            if (isChapterTextVisible != lastIsChapterTextVisible)
            {
                if (chapterFadeCoroutine != null)
                {
                    StopCoroutine(chapterFadeCoroutine);
                }
                chapterFadeCoroutine = StartCoroutine(
                    FadeChapterText(isChapterTextVisible ? 1f : 0f, 0.5f)
                );
                lastIsChapterTextVisible = isChapterTextVisible;
            }

            // Detect change in captions visibility and start fade
            if (isCaptionsVisible != lastIsCaptionsVisible)
            {
                if (captionsFadeCoroutine != null)
                {
                    StopCoroutine(captionsFadeCoroutine);
                }
                captionsFadeCoroutine = StartCoroutine(
                    FadeCaptionsText(isCaptionsVisible ? 1f : 0f, 0.5f)
                );
                lastIsCaptionsVisible = isCaptionsVisible;
            }

            vrGuiObject.transform.position = GorillaTagger.Instance.bodyCollider.transform.position;
            vrGuiObject.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;

            if (isVRGuiEnabled)
            {
                if (!vrGuiCanvas.gameObject.activeSelf)
                {
                    vrGuiCanvas.gameObject.SetActive(true);
                }
            }
            else
            {
                if (vrGuiCanvas.gameObject.activeSelf)
                {
                    vrGuiCanvas.gameObject.SetActive(false);
                }
            }
        }
        private void OnConsoleSubmit(string text)
        {
            if (!isDraggingConsole && !string.IsNullOrWhiteSpace(text))
            {
                GConsole.Instance.OnCommandEntered(text);
                ConsoleInput.text = "";
                ConsoleInput.ActivateInputField(); 
            }
        }
        public void ShowAchievement(string title, string desc, Texture2D texture, float duration = 3f)
        {
            if (achievementRoot == null) return;

            achievementTitle.text = title;
            achievementDesc.text = desc;
            achievementImage.texture = texture;
            achievementsCanvas.gameObject.SetActive(true);

            Plugin.Instance.gameObject.GetComponent<AudioSource>().PlayOneShot(
                Plugin.Instance.achiveGotten
            );

            StartCoroutine(FadeAchievement(1f, 0.5f));
            StartCoroutine(HideAchievementAfterDelay(duration));
        }

        private IEnumerator HideAchievementAfterDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            StartCoroutine(FadeAchievement(0f, 0.5f));
        }

        private IEnumerator FadeAchievement(float targetAlpha, float duration)
        {
            var group = achievementsCanvas.GetComponent<CanvasGroup>();
            if (group == null) yield break;
            float startAlpha = group.alpha;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                group.alpha = Mathf.Lerp(startAlpha, targetAlpha, t / duration);
                yield return null;
            }
            group.alpha = targetAlpha;
            if (targetAlpha == 0f)
                achievementsCanvas.gameObject.SetActive(false);

            AchievementsManager.Instance.SaveAchievementsToFile(Application.persistentDataPath + "/player.acha");
        }

        private void LateUpdate()
        {
            if (wasHealthJustChanged)
            {
                healthChangedTimer -= Time.deltaTime;
                if (healthChangedTimer <= 0f)
                {
                    wasHealthJustChanged = false;
                    healthChangedTimer = 0f;
                }
            }

            vrGuiObject.transform.position = CameraTarget.position;
            vrGuiObject.transform.rotation = CameraTarget.rotation;

            if (activeCaptions.Count == 0)
            {
                captionsText.enabled = false;
                return;
            }

            for (int i = activeCaptions.Count - 1; i >= 0; i--)
            {
                activeCaptions[i].UpdateTimer(Time.deltaTime);
                if (activeCaptions[i].IsExpired())
                    activeCaptions.RemoveAt(i);
            }

            captionsText.text = "";
            foreach (var cap in activeCaptions)
            {
                captionsText.text += cap.GetColoredText() + "\n";
            }

            captionsText.enabled = activeCaptions.Count > 0;
            isCaptionsVisible = activeCaptions.Count > 0;
        }

        public Transform findBone(string name)
        {
            var stack = new Stack<Transform>();
            stack.Push(vrGuiObject.transform);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name == name)
                    return current;

                for (int i = 0; i < current.childCount; i++)
                {
                    stack.Push(current.GetChild(i));
                }
            }
            return null;
        }

        public void SetLoading(bool isLoading)
        {
            if (LoadingCanvas != null)
            {
                LoadingCanvas.gameObject.SetActive(isLoading);
            }
        }

        public void UpdateHealth(int health) => UpdateHealth((float)health);

        public void UpdateHealth(float health)
        {
            healthMeter.text = ((int)health).ToString();
            wasHealthJustChanged = true;
            healthChangedTimer = healthChangedDuration;

            // Clamp health between 0 and 100
            float t = Mathf.Clamp01(health / 100f);

            // Blend color: red at 0 health, yellow at full health
            Color normalColor = new Color(245f / 255f, 221f / 255f, 54f / 255f);
            Color lowHealthColor = Color.red;
            healthMeter.color = Color.Lerp(lowHealthColor, normalColor, t);
            findBone("HealthText").gameObject.GetComponent<TextMeshProUGUI>().color =
                healthMeter.color;
        }

        public void UpdateShield(int shield) => UpdateShield((float)shield);

        public void UpdateShield(float shield)
        {
            shieldMeter.text = ((int)shield).ToString();
            wasShieldJustChanged = true;
            shieldChangedTimer = shieldChangedDuration;

            // Clamp shield between 0 and 100
            float t = Mathf.Clamp01(shield / 100f);
            // EXACTLY the same as health
            Color normalColor = new Color(245f / 255f, 221f / 255f, 54f / 255f);
            Color lowShieldColor = Color.red;
            shieldMeter.color = Color.Lerp(lowShieldColor, normalColor, t);
            findBone("ShieldText").gameObject.GetComponent<TextMeshProUGUI>().color =
                shieldMeter.color;

            if (shield <= 0f)
            {
                shieldMeter.text = "0";
                shieldMeter.transform.parent.gameObject.SetActive(false);
            }
            else
            {
                shieldMeter.transform.parent.gameObject.SetActive(true);
            }
        }

        public IEnumerator SmoothHealth(
            float currentHealth,
            float targetHealth,
            float time,
            float delay = 0f
        )
        {
            UpdateHealth(currentHealth);
            UpdateShield(currentHealth);
            yield return new WaitForSeconds(delay);
            float elapsedTime = 0f;
            while (elapsedTime < time)
            {
                elapsedTime += Time.deltaTime;
                float newHealth = Mathf.Lerp(currentHealth, targetHealth, elapsedTime / time);
                UpdateHealth(newHealth);
                UpdateShield(newHealth);
                yield return null;
            }
            UpdateHealth(targetHealth);
            UpdateShield(targetHealth);
        }

        public void ShowChapterText(string text, float duration = 3f)
        {
            if (chapterText != null)
            {
                chapterText.text = text;
                isChapterTextVisible = true;
                chapterTextTimer = duration;
            }
        }

        public void HideChapterText()
        {
            isChapterTextVisible = false;
            chapterTextTimer = 0f;
        }

        public void UpdateChapterText(string text)
        {
            if (chapterText != null)
            {
                chapterText.text = text;
            }
        }

        public void ShowDamageType(GTHealth.DamageType damageType)
        {
            if (healthDict.ContainsKey(damageType))
            {
                GameObject damageObj = healthDict[damageType];
                if (damageObj != null && !damageObj.activeSelf)
                {
                    damageObj.SetActive(true);
                    StartCoroutine(FadeInDamageType(damageType));
                    StartCoroutine(HideDamageTypeAfterDelay(damageType, 2f));
                }
            }
        }

        public IEnumerator FadeInDamageType(GTHealth.DamageType damageType)
        {
            if (!healthDict.ContainsKey(damageType)) yield break;

            GameObject damageObj = healthDict[damageType];
            if (damageObj == null) yield break;

            RawImage img = damageObj.GetComponent<RawImage>();
            float fadeDuration = 0.5f;
            float elapsedTime = 0f;
            Color originalColor = img.color;
            img.color = new Color(originalColor.r, originalColor.g, originalColor.b, 0f);

            while (elapsedTime < fadeDuration)
            {
                elapsedTime += Time.deltaTime;
                float alpha = Mathf.Lerp(0f, 1f, elapsedTime / fadeDuration);
                img.color = new Color(originalColor.r, originalColor.g, originalColor.b, alpha);
                yield return null;
            }

            img.color = new Color(originalColor.r, originalColor.g, originalColor.b, 1f);
        }

        public IEnumerator HideDamageTypeAfterDelay(GTHealth.DamageType damageType, float delay = 2f)
        {
            yield return new WaitForSeconds(delay);

            if (!healthDict.ContainsKey(damageType)) yield break;

            GameObject damageObj = healthDict[damageType];
            if (damageObj == null) yield break;

            RawImage img = damageObj.GetComponent<RawImage>();
            float fadeDuration = 0.5f;
            float elapsedTime = 0f;
            Color originalColor = img.color;

            while (elapsedTime < fadeDuration)
            {
                elapsedTime += Time.deltaTime;
                float alpha = Mathf.Lerp(1f, 0f, elapsedTime / fadeDuration);
                img.color = new Color(originalColor.r, originalColor.g, originalColor.b, alpha);
                yield return null;
            }

            damageObj.SetActive(false);
            img.color = new Color(originalColor.r, originalColor.g, originalColor.b, 0f);
        }

        public IEnumerator ShowAllDamageTypesSequentially(float interval = 0.1f)
        {
            foreach (GTHealth.DamageType damageType in healthDict.Keys)
            {
                ShowDamageType(damageType);
                yield return new WaitForSeconds(interval);
            }
        }
        public void ShowCaptionsText(string token, Color color, float duration = 5f, bool isToken = true)
        {
            string text = isToken ? CaptionsManager.Instance.GetCaption(token) : token;
            if (string.IsNullOrEmpty(text) || !Plugin.ShouldUseCaptions.Value) return;

            // Split caption if it exceeds 3 lines
            var captionParts = SplitCaptionIfTooLong(text, duration);

            if (captionParts.Count > 1)
            {
                // Queue sequential captions
                foreach (var part in captionParts)
                {
                    captionQueue.Enqueue(new Caption(part.text, color, part.duration, 0.4f));
                }

                // Start sequential display if not already running
                if (!isDisplayingSequentialCaptions)
                {
                    if (sequentialCaptionCoroutine != null)
                        StopCoroutine(sequentialCaptionCoroutine);
                    sequentialCaptionCoroutine = StartCoroutine(DisplaySequentialCaptions());
                }
            }
            else
            {
                // Single caption, add directly
                activeCaptions.Add(new Caption(text, color, duration, 0.4f));
            }
        }

        public void ShowCaptionsText_VTime(string token, Color color, float visibleTime = 3f, float fadeTime = 2f, bool isToken = true)
        {
            if (!Plugin.ShouldUseCaptions.Value) return;

            string text = isToken ? CaptionsManager.Instance.GetCaption(token) : token;
            if (string.IsNullOrEmpty(text)) return;

            // Split caption if it exceeds 3 lines
            var captionParts = SplitCaptionIfTooLong(text, visibleTime);

            if (captionParts.Count > 1)
            {
                // Queue sequential captions
                foreach (var part in captionParts)
                {
                    captionQueue.Enqueue(new Caption(part.text, color, part.duration, fadeTime));
                }

                // Start sequential display if not already running
                if (!isDisplayingSequentialCaptions)
                {
                    if (sequentialCaptionCoroutine != null)
                        StopCoroutine(sequentialCaptionCoroutine);
                    sequentialCaptionCoroutine = StartCoroutine(DisplaySequentialCaptions());
                }
            }
            else
            {
                // Single caption, add directly
                activeCaptions.Add(new Caption(text, color, visibleTime, fadeTime));
            }
        }

        private IEnumerator DisplaySequentialCaptions()
        {
            isDisplayingSequentialCaptions = true;

            while (captionQueue.Count > 0)
            {
                Caption currentCaption = captionQueue.Dequeue();
                activeCaptions.Add(currentCaption);

                // Wait for this caption to finish (visible time + fade time)
                float totalTime = currentCaption.visibleTime + currentCaption.fadeTime;
                yield return new WaitForSeconds(totalTime);

                // Remove the caption (it should already be expired, but ensure it's removed)
                activeCaptions.Remove(currentCaption);
            }

            isDisplayingSequentialCaptions = false;
            sequentialCaptionCoroutine = null;
        }

        private List<(string text, float duration)> SplitCaptionIfTooLong(string text, float originalDuration)
        {
            var result = new List<(string text, float duration)>();

            // Split text into lines by \n, then further split each line into 72-char chunks without cutting words
            List<string> allLines = new List<string>();
            string[] lines = text.Split('\n');
            foreach (var line in lines)
            {
                int start = 0;
                while (start < line.Length)
                {
                    int maxLen = Mathf.Min(72, line.Length - start);
                    string chunk = line.Substring(start, maxLen);

                    // If chunk is not the end of the line and doesn't end with whitespace, avoid splitting a word
                    if (start + maxLen < line.Length && !char.IsWhiteSpace(line[start + maxLen]))
                    {
                        int lastSpace = chunk.LastIndexOf(' ');
                        if (lastSpace > 0)
                        {
                            chunk = chunk.Substring(0, lastSpace);
                            // Move start to after the last space
                            start += lastSpace + 1;
                        }
                        else
                        {
                            // No space found, just take the chunk as is
                            start += maxLen;
                        }
                    }
                    else
                    {
                        start += maxLen;
                    }

                    allLines.Add(chunk);
                }
            }

            // Group lines into chunks of 3
            var captionParts = new List<string>();
            for (int i = 0; i < allLines.Count; i += 3)
            {
                var chunk = new List<string>();
                for (int j = 0; j < 3 && i + j < allLines.Count; j++)
                {
                    chunk.Add(allLines[i + j]);
                }
                captionParts.Add(string.Join("\n", chunk));
            }

            // Calculate duration for each part
            float totalParts = captionParts.Count;
            float baseDurationPerPart = originalDuration / totalParts;
            float minimumDuration = 2f;
            float durationPerPart = Mathf.Max(baseDurationPerPart, minimumDuration);

            foreach (var part in captionParts)
            {
                result.Add((part, durationPerPart));
            }

            return result;
        }

        private int CountLines(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;

            int count = 1;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                    count++;
            }
            return count;
        }
        public void HideCaptionsText()
        {
            isCaptionsVisible = false;
            captionsTimer = 0f;
        }

        public void UpdateCaptionsText(string text)
        {
            if (captionsText != null)
            {
                captionsText.text = text;
            }
        }

        private IEnumerator FadeCanvas(float targetAlpha, float duration)
        {
            if (vrGuiCanvas == null)
                yield break;

            if (canvasGroup == null)
            {
                canvasGroup = vrGuiCanvas.GetComponent<CanvasGroup>();
                if (canvasGroup == null)
                {
                    canvasGroup = vrGuiCanvas.gameObject.AddComponent<CanvasGroup>();
                }
            }

            float startAlpha = canvasGroup.alpha;
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, time / duration);
                yield return null;
            }
            canvasGroup.alpha = targetAlpha;
        }

        private IEnumerator FadeChapterText(float targetAlpha, float duration)
        {
            if (chapterTextCanvas == null)
                yield break;

            if (chapterCanvasGroup == null)
            {
                chapterCanvasGroup = chapterTextCanvas.GetComponent<CanvasGroup>();
                if (chapterCanvasGroup == null)
                {
                    chapterCanvasGroup = chapterTextCanvas.gameObject.AddComponent<CanvasGroup>();
                }
            }

            // Activate canvas when fading in
            if (targetAlpha > 0f && !chapterTextCanvas.gameObject.activeSelf)
            {
                chapterTextCanvas.gameObject.SetActive(true);
            }

            float startAlpha = chapterCanvasGroup.alpha;
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                chapterCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, time / duration);
                yield return null;
            }
            chapterCanvasGroup.alpha = targetAlpha;

            // Deactivate canvas when fully faded out
            if (targetAlpha <= 0f)
            {
                chapterTextCanvas.gameObject.SetActive(false);
            }
        }

        private IEnumerator FadeCaptionsText(float targetAlpha, float duration)
        {
            if (captionsCanvas == null)
                yield break;
            if (captionsCanvasGroup == null)
            {
                captionsCanvasGroup = captionsCanvas.GetComponent<CanvasGroup>();
                if (captionsCanvasGroup == null)
                {
                    captionsCanvasGroup = captionsCanvas.gameObject.AddComponent<CanvasGroup>();
                }
            }
            // Activate canvas when fading in
            if (targetAlpha > 0f && !captionsCanvas.gameObject.activeSelf)
            {
                captionsCanvas.gameObject.SetActive(true);
            }
            float startAlpha = captionsCanvasGroup.alpha;
            float time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                captionsCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, time / duration);
                yield return null;
            }
            captionsCanvasGroup.alpha = targetAlpha;
            // Deactivate canvas when fully faded out
            if (targetAlpha <= 0f)
            {
                captionsCanvas.gameObject.SetActive(false);
            }
        }
    }
}
