using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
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
            // Set healthType from Plugin config if available
            if (Plugin.HealthDisplayType != null)
            {
                healthType = Plugin.HealthDisplayType.Value;
            }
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

            if (isVRGuiEnabled)
            {
                vrGuiObject.transform.position = GorillaTagger.Instance.bodyCollider.transform.position;
                vrGuiObject.transform.rotation = GorillaTagger.Instance.bodyCollider.transform.rotation;
                if (!vrGuiObject.activeSelf)
                {
                    vrGuiObject.SetActive(true);
                }
            }
            else
            {
                if (vrGuiObject.activeSelf)
                {
                    vrGuiObject.SetActive(false);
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
    }
}
