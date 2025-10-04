using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types
{
    public class VRGUI : MonoBehaviour
    {
        public static VRGUI Instance;

        public GameObject vrGuiObject;
        public Canvas vrGuiCanvas;
        public TextMeshProUGUI healthMeter;

        public bool isVRGuiEnabled = true;
        public bool wasHealthJustChanged = false;

        private float healthChangedTimer = 0f;
        private const float healthChangedDuration = 5f;

        private Coroutine fadeCoroutine;
        private bool lastIsVRGuiEnabled = true;
        private CanvasGroup canvasGroup;

        public Canvas chapterTextCanvas;
        public TextMeshProUGUI chapterText;

        public Canvas captionsCanvas;
        public TextMeshProUGUI captionsText;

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

        public Plugin.HealthType healthType = Plugin.HealthType.ShowHealthOnHarmAndRequest;

        private void Awake()
        {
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
            yield return new WaitForSeconds(2f);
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
            vrGuiObject.transform.position = GorillaTagger.Instance.bodyCollider.transform.position;
            vrGuiObject.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;
        }

        public void Update()
        {
            // Update healthType from Plugin config if it changes at runtime
            if (Plugin.HealthDisplayType != null)
            {
                healthType = Plugin.HealthDisplayType.Value;
            }

            // Determine isVRGuiEnabled based on healthType
            switch (healthType)
            {
                case Plugin.HealthType.NeverShowHealth:
                    isVRGuiEnabled = false;
                    break;
                case Plugin.HealthType.OnlyShowHealthOnHarm:
                    isVRGuiEnabled = wasHealthJustChanged;
                    break;
                case Plugin.HealthType.OnlyShowHealthWhenRequested:
                    isVRGuiEnabled = Plugin.GetJoystickDown_NTS(false) || Keyboard.current.semicolonKey.isPressed;
                    break;
                case Plugin.HealthType.ShowHealthOnHarmAndRequest:
                    isVRGuiEnabled = Plugin.GetJoystickDown_NTS(false) || wasHealthJustChanged || Keyboard.current.semicolonKey.isPressed;
                    break;
                case Plugin.HealthType.AlwaysShowHealth:
                    isVRGuiEnabled = true;
                    break;
                default:
                    isVRGuiEnabled = Plugin.GetJoystickDown_NTS(false) || wasHealthJustChanged || Keyboard.current.semicolonKey.isPressed;
                    break;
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

            if(isCaptionsVisible && captionsTimer > 0f)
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
                chapterFadeCoroutine = StartCoroutine(FadeChapterText(isChapterTextVisible ? 1f : 0f, 0.5f));
                lastIsChapterTextVisible = isChapterTextVisible;
            }

            // Detect change in captions visibility and start fade
            if (isCaptionsVisible != lastIsCaptionsVisible)
            {
                if (captionsFadeCoroutine != null)
                {
                    StopCoroutine(captionsFadeCoroutine);
                }
                captionsFadeCoroutine = StartCoroutine(FadeCaptionsText(isCaptionsVisible ? 1f : 0f, 0.5f));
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

            vrGuiObject.transform.position = GorillaTagger.Instance.bodyCollider.transform.position;
            vrGuiObject.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;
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

        public void UpdateHealth(int health)
        {
            healthMeter.text = health.ToString();
            wasHealthJustChanged = true;
            healthChangedTimer = healthChangedDuration;
        }

        public void UpdateHealth(float health)
        {
            healthMeter.text = ((int)health).ToString();
            wasHealthJustChanged = true;
            healthChangedTimer = healthChangedDuration;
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

        public void ShowCaptionsText(string token, Color color, float duration = 5f, bool isToken = true)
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
