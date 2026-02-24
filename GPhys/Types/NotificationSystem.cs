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

using GPhys.Types.Campaign;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace GPhys.Types
{
    public class NotificationSystem : Singleton<NotificationSystem>
    {
        public enum NotificationType
        {
            Generic,
            Hint,
            Cleanup,
            Undo,
            Error
        }

        public class Notification : IEquatable<Notification>
        {
            public NotificationType Type { get; set; }
            public string Message { get; set; }
            public float Duration { get; set; }
            public GameObject Instance { get; set; }
            public TextMeshProUGUI TextMeshProUGUI { get; set; }
            public CanvasGroup CanvasGroup { get; set; }
            private Coroutine fadeCoroutine;

            public Notification() { }
            public Notification(NotificationType type, string message, float duration, GameObject instance)
            {
                Type = type;
                Message = message;
                Duration = duration;
                Instance = instance;
                TextMeshProUGUI = Instance.GetComponentInChildren<TextMeshProUGUI>();
                CanvasGroup = Instance.GetComponent<CanvasGroup>();
                Initialize();
            }

            public void Initialize()
            {
                if (TextMeshProUGUI == null || CanvasGroup == null)
                {
                    Debug.LogError("Notification prefab missing required components.");
                    return;
                }
                TextMeshProUGUI.text = Message;
                CanvasGroup.gameObject.SetActive(true);
                CanvasGroup.alpha = 0f;
                fadeCoroutine = NotificationSystem.Instance.StartCoroutine(FadeRoutine());
            }

            private IEnumerator FadeRoutine()
            {
                float fadeInDuration = 0.5f;
                float elapsed = 0f;
                while (elapsed < fadeInDuration)
                {
                    elapsed += Time.deltaTime;
                    if (CanvasGroup != null)    
                        CanvasGroup.alpha = Mathf.Clamp01(elapsed / fadeInDuration);
                    yield return null;
                }
                if (CanvasGroup != null)
                    CanvasGroup.alpha = 1f;

                yield return new WaitForSeconds(Duration);

                float fadeOutDuration = 0.5f;
                elapsed = 0f;
                while (elapsed < fadeOutDuration)
                {
                    elapsed += Time.deltaTime;
                    if (CanvasGroup != null)    
                        CanvasGroup.alpha = Mathf.Clamp01(1f - (elapsed / fadeOutDuration));
                    yield return null;
                }

                if (CanvasGroup != null)
                {
                    CanvasGroup.alpha = 0f;
                    CanvasGroup.gameObject.SetActive(false);
                }

                if (Instance != null)
                    UnityEngine.Object.Destroy(Instance, 0.001f);

                NotificationSystem.Instance.activeNotifications.Remove(this);
            }

            public void StopFade()
            {
                if (fadeCoroutine != null)
                {
                    NotificationSystem.Instance.StopCoroutine(fadeCoroutine);
                    fadeCoroutine = null;
                }
            }

            public bool Equals(Notification other)
            {
                if (other == null) return false;
                return Type == other.Type && Message == other.Message && Duration == other.Duration;
            }
        }

        private List<Notification> activeNotifications = new List<Notification>();
        public Dictionary<NotificationType, GameObject> notificationPrefabs = new Dictionary<NotificationType, GameObject>();
        public GameObject notificationParent;

        public void SetupNotifPrefabs(GameObject genericPrefab, GameObject hintPrefab, GameObject cleanupPrefab, GameObject undoPrefab, GameObject errorPrefab)
        {
            notificationPrefabs[NotificationType.Generic] = genericPrefab;
            notificationPrefabs[NotificationType.Hint] = hintPrefab;
            notificationPrefabs[NotificationType.Cleanup] = cleanupPrefab;
            notificationPrefabs[NotificationType.Undo] = undoPrefab;
            notificationPrefabs[NotificationType.Error] = errorPrefab;
        }

        public void ShowNotification(NotificationType type, string message, float duration = 2f)
        {
            if(CampaignManager.Instance.isInCampaignMode)
            {
                Debug.Log($"[NotificationSystem] Skipping notification '{message}' of type {type} because we're in campaign mode.");
                return;
            }

            if (!notificationPrefabs.ContainsKey(type))
            {
                Debug.LogError($"No prefab assigned for notification type {type}");
                return;
            }

            if (notificationParent == null)
            {
                Debug.LogError("Notification parent is null!");
                return;
            }

            GameObject prefab = notificationPrefabs[type];
            GameObject instance = Instantiate(prefab, notificationParent.transform);

            Canvas.ForceUpdateCanvases();

            Notification newNotification = new Notification(type, message, duration, instance);
            activeNotifications.Add(newNotification);
        }

        private void OnDestroy()
        {
            foreach (var notification in activeNotifications)
            {
                notification.StopFade();
            }
            activeNotifications.Clear();
        }
    }
}
