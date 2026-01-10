using GPhys.Types.Achievements;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;

namespace GPhys.Types
{
    public class VRGUI : Singleton<VRGUI>
    {
        public GameObject vrGuiObject;
        public Canvas vrGuiCanvas;
        public TextMeshProUGUI healthMeter;
        public TextMeshProUGUI shieldMeter;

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

        public Transform CameraTarget;
        public bool matchCameraFOV = false;

        public Plugin.HealthType healthType = Plugin.HealthType.ShowHealthOnHarmAndRequest;

        public Dictionary<GTHealth.DamageType, GameObject> healthDict;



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
                captionsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                achievementsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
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
            captionsText.text = "";
            StartCoroutine(FadeCaptionsText(0f, 0.1f));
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

        public void Update()
        {
            // Update healthType from Plugin config if it changes at runtime
            if (Plugin.HealthDisplayType != null)
            {
                healthType = Plugin.HealthDisplayType.Value;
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

        public void ShowCaptionsText(
            string token,
            Color color,
            float duration = 5f,
            bool isToken = true
        )
        {
            if (captionsText != null && Plugin.ShouldUseCaptions.Value)
            {
                string text = "";
                if (isToken)
                {
                    text = CaptionsManager.Instance.GetCaption(token);
                    if (text == null || text == "" || text.IsNullOrEmpty())
                    {
                        return;
                    }
                }
                else
                {
                    text = token;
                }

                string colorHex = ColorUtility.ToHtmlStringRGB(color);
                text = $"<color=#{colorHex}>{text}</color>";
                captionsText.text = captionsText.text + "\n" + text;
                isCaptionsVisible = true;
                // add the duration to the timer instead of resetting it, so multiple captions extend the time
                // if the timer isnt already running, set it to duration
                if (captionsTimer <= 0f)
                {
                    captionsTimer = duration;
                }
                else
                {
                    captionsTimer += duration;
                }
            }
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