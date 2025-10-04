using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Windows.Speech;

namespace GPhys.Types
{
    /// <summary>
    /// Voice Detection Manager
    /// </summary>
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
        #endregion
        #region Varibles
        private KeywordRecognizer keywordRecognizer;
        private List<VDKeyword> VDKeywords = new List<VDKeyword>();
        private Dictionary<string, Action> keywordActions = new Dictionary<string, Action>();
        public bool IsListening { get; private set; } = false;
        #region Events
        public event Action<string> OnPhraseRecognized;
        #endregion
        #endregion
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
            StartListening();
        }
        public void OnPhraseRecognizedHandler(PhraseRecognizedEventArgs args)
        {
            Debug.Log($"Phrase recognized: {args.text} with confidence {args.confidence}");
            if (keywordActions.TryGetValue(args.text, out Action action))
            {
                action?.Invoke();
            }
            OnPhraseRecognized?.Invoke(args.text);
        }
        #endregion
        #region Public Methods
        public void RegisterKeyword(VDKeyword keyword)
        {
            VDKeywords.Add(keyword);
            keywordActions[keyword.keyword] = keyword.action;
            if (keywordRecognizer != null)
            {
                keywordRecognizer.Dispose();
                if (IsListening)
                {
                    StartListening();
                }
            }
            else
            {
                Debug.LogWarning("KeywordRecognizer not initialized. Call StartListening() to initialize.");
            }

            Debug.Log($"Registered keyword: {keyword.keyword}");
        }

        public void StartListening()
        {
            if (IsListening) return;
            if (VDKeywords.Count == 0)
            {
                Debug.LogWarning("No keywords registered for voice detection.");
                return;
            }
            string[] keywords = new string[VDKeywords.Count];
            for (int i = 0; i < VDKeywords.Count; i++)
            {
                keywords[i] = VDKeywords[i].keyword;
            }
            keywordRecognizer = new KeywordRecognizer(keywords);
            keywordRecognizer.OnPhraseRecognized += OnPhraseRecognizedHandler;
            keywordRecognizer.Start();
            IsListening = true;
            Debug.Log("Voice detection started.");
        }
        public void StopListening()
        {
            if (!IsListening) return;
            if (keywordRecognizer != null && keywordRecognizer.IsRunning)
            {
                keywordRecognizer.OnPhraseRecognized -= OnPhraseRecognizedHandler;
                keywordRecognizer.Stop();
                keywordRecognizer.Dispose();
                keywordRecognizer = null;
            }
            IsListening = false;
            Debug.Log("Voice detection stopped.");
        }
        #endregion
        #region Classes
        [System.Serializable]
        public class VDKeyword
        {
            public string keyword;
            public Action action;
            public VDKeyword(string keyword, Action action)
            {
                this.keyword = keyword;
                this.action = action;
            }
        }
        #endregion
    }
}
