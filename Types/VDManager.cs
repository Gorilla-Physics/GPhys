using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Windows.Speech;

namespace GPhys.Types
{
    public class VDManager : MonoBehaviour
    {
        #region Singleton

        private static VDManager _instance;

        public static VDManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindObjectOfType<VDManager>();
                    if (_instance == null)
                    {
                        GameObject go = new GameObject("VDManager");
                        _instance = go.AddComponent<VDManager>();
                    }
                }
                return _instance;
            }
        }

        #endregion Singleton

        #region Variables

        private KeywordRecognizer keywordRecognizer;
        private List<VDKeyword> VDKeywords = new List<VDKeyword>();
        private Dictionary<string, Action> keywordActions = new Dictionary<string, Action>();
        private ConcurrentQueue<Action> mainThreadActions = new ConcurrentQueue<Action>();
        private bool needsRecognizerRebuild = false;
        private bool isRegistrationBatchActive = false;

        public bool IsListening { get; private set; } = false;

        #region Events

        public event Action<string> OnPhraseRecognized;

        #endregion Events

        #endregion Variables

        #region Base Methods

        private void Start()
        {
            if (_instance == null)
            {
                _instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Destroy(gameObject);
                return;
            }

            StartCoroutine(DeferredStart());
        }

        private IEnumerator DeferredStart()
        {
            yield return new WaitForEndOfFrame();
            if (VDKeywords.Count > 0)
            {
                StartListening();
            }
        }

        private void Update()
        {
            while (mainThreadActions.TryDequeue(out Action action))
            {
                action?.Invoke();
            }

            if (needsRecognizerRebuild && !isRegistrationBatchActive)
            {
                RebuildRecognizer();
            }
        }

        private void OnDestroy()
        {
            StopListening();
            ClearAllKeywords();
        }

        public void OnPhraseRecognizedHandler(PhraseRecognizedEventArgs args)
        {
            mainThreadActions.Enqueue(() =>
            {
                Debug.Log($"[VDManager] Heard ur word: '{args.text}' with confydence {args.confidence}");
                OnPhraseRecognized?.Invoke(args.text);
            });

            if (keywordActions.TryGetValue(args.text, out Action action))
            {
                if (action != null)
                {
                    mainThreadActions.Enqueue(() => action.Invoke());
                }
            }
        }

        #endregion Base Methods

        #region Public Methods

        public void BeginBatchRegistration()
        {
            isRegistrationBatchActive = true;
        }

        public void EndBatchRegistration()
        {
            isRegistrationBatchActive = false;
            if (needsRecognizerRebuild)
            {
                RebuildRecognizer();
            }
        }

        public void RegisterKeyword(VDKeyword keyword)
        {
            if (string.IsNullOrEmpty(keyword.keyword))
            {
                Debug.LogWarning("yo u tryna register null/empty keyword, srsly?");
                return;
            }

            VDKeywords.Add(keyword);
            keywordActions[keyword.keyword] = keyword.action;
            needsRecognizerRebuild = true;

            if (!isRegistrationBatchActive)
            {
                RebuildRecognizer();
            }

            Debug.Log($"keyword '{keyword.keyword}' rly added, woohoo!");
        }

        public void RegisterKeywords(IEnumerable<VDKeyword> keywords)
        {
            BeginBatchRegistration();
            foreach (var keyword in keywords)
            {
                RegisterKeyword(keyword);
            }
            EndBatchRegistration();
        }

        public void UnregisterKeyword(string keyword)
        {
            VDKeywords.RemoveAll(k => k.keyword == keyword);
            keywordActions.Remove(keyword);
            needsRecognizerRebuild = true;

            if (!isRegistrationBatchActive)
            {
                RebuildRecognizer();
            }

            Debug.Log($"keyword '{keyword}' unregisturd, rip");
        }

        public void ClearAllKeywords()
        {
            VDKeywords.Clear();
            keywordActions.Clear();
            needsRecognizerRebuild = true;

            if (IsListening)
            {
                StopListening();
            }
            Debug.Log("all keywords nuked, no more talky talky >:3");
        }

        private void RebuildRecognizer()
        {
            if (!needsRecognizerRebuild) return;

            bool wasListening = IsListening;

            if (IsListening)
            {
                StopListening();
            }

            needsRecognizerRebuild = false;

            if (wasListening && VDKeywords.Count > 0)
            {
                StartListening();
            }
        }

        public void StartListening()
        {
            if (IsListening) return;

            if (VDKeywords.Count == 0)
            {
                Debug.LogWarning("no keywords 3:, cant listen rn");
                return;
            }

            string[] keywords = new string[VDKeywords.Count];
            for (int i = 0; i < VDKeywords.Count; i++)
            {
                keywords[i] = VDKeywords[i].keyword;
            }

            try
            {
                keywordRecognizer = new KeywordRecognizer(keywords);
                keywordRecognizer.OnPhraseRecognized += OnPhraseRecognizedHandler;
                keywordRecognizer.Start();
                IsListening = true;
                Debug.Log($"voice detect startd w/ {keywords.Length} kewords, epic!");
            }
            catch (Exception ex)
            {
                Debug.LogError($"voice detect ded: {ex.Message}");
            }
        }

        public void StopListening()
        {
            if (!IsListening) return;

            if (keywordRecognizer != null)
            {
                if (keywordRecognizer.IsRunning)
                {
                    keywordRecognizer.Stop();
                }
                keywordRecognizer.OnPhraseRecognized -= OnPhraseRecognizedHandler;
                keywordRecognizer.Dispose();
                keywordRecognizer = null;
            }

            IsListening = false;
            Debug.Log("stoppd listenin :3', shhh...");
        }

        public bool IsKeywordRegistered(string keyword)
        {
            return keywordActions.ContainsKey(keyword);
        }

        public int GetRegisteredKeywordCount()
        {
            return VDKeywords.Count;
        }

        #endregion Public Methods

        #region Classes

        [System.Serializable]
        public class VDKeyword
        {
            public string keyword;

            [System.NonSerialized]
            public Action action;

            public VDKeyword(string keyword, Action action = null)
            {
                this.keyword = keyword;
                this.action = action;
            }
        }

        [System.Serializable]
        public class SerializableKeyword
        {
            public string keyword;

            public SerializableKeyword(string keyword)
            {
                this.keyword = keyword;
            }
        }

        #endregion Classes
    }
}