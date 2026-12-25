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

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using GPhys.Types.Objects;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;

namespace GPhys.Types
{
    /// <summary>
    ///  chatgt cuz im lazy :3
    /// </summary>
    public class LambdaCacheSpawner : MonoBehaviour
    {
        #region Static Instance
        // Singleton<T> exists. i wrote it. i then did not use it. this is called growth
        public static LambdaCacheSpawner Instance { get; private set; }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }
        #endregion

        #region Fields
        public float maxRaycastDistance = 100f;
        public LayerMask raycastLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
        public Vector3 spawnOffset = Vector3.up * 0.1f;

        public string productionURL = "https://quantumleapstudios.org/gt_bundles/lambda_caches_default.json"; 
        public bool useProductionURL = true;
        public float urlLoadTimeout = 30f;

        public bool guiEnabled = false;
        private KeyCode toggleKey = KeyCode.Keypad4;

        private List<GameObject> spawnedCaches = new List<GameObject>();
        private List<LambdaCacheData> cacheDataList = new List<LambdaCacheData>();

        private string saveDirectory;
        private string currentFileName = "lambda_caches_default.json";
        private string urlLoadStatus = "";

        private Camera playerCamera;
        private bool isInitialized = false;

        private GUIStyle windowStyle;
        private GUIStyle buttonStyle;
        private GUIStyle textFieldStyle;
        private GUIStyle labelStyle;
        private bool stylesInitialized = false;

        private int selectedCacheIndex = -1;
        private bool showCacheEditor = false;
        #endregion

        #region Data Structures
        [Serializable]
        public class LambdaCacheData
        {
            public int id;
            public Vector3 position;
            public Vector3 rotation;
            public Vector3 scale = Vector3.one;
            public Vector3 offset = Vector3.zero;
            public bool unlocked;
            public string notes;

            public LambdaCacheData() { }

            public LambdaCacheData(int id, Vector3 pos, Vector3 rot, bool unlocked = false, string notes = "")
            {
                this.id = id;
                this.position = pos;
                this.rotation = rot;
                this.scale = Vector3.one;
                this.offset = Vector3.zero;
                this.unlocked = unlocked;
                this.notes = notes;
            }
        }

        [Serializable]
        public class LambdaCacheCollection
        {
            public List<LambdaCacheData> caches = new List<LambdaCacheData>();
            public string createdDate;
            public int version = 2;      
            public string sourceUrl = "";

            public LambdaCacheCollection()
            {
                createdDate = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            }
        }
        #endregion

        #region Unity Methods
        private void Start()
        {
            InitializeSpawner();
        }

        private void Update()
        {
            HandleInput();
        }

        private void OnGUI()
        {
            if (!guiEnabled || !isInitialized) return;

            if (!stylesInitialized)
            {
                InitializeGUIStyles();
            }

            DrawLambdaCacheGUI();
        }
        #endregion

        #region Initialization
        private void InitializeSpawner()
        {
            playerCamera = Camera.main;
            if (playerCamera == null)
            {
                Log.Warn("[LambdaCacheSpawner] Main camera not found!");
                return;
            }

            saveDirectory = Path.Combine(Application.persistentDataPath, "GPhys", "LambdaCaches");
            if (!Directory.Exists(saveDirectory))
            {
                Directory.CreateDirectory(saveDirectory);
            }

            if (useProductionURL && !string.IsNullOrEmpty(productionURL))
            {
                StartCoroutine(LoadCachesFromURL(productionURL));
            }
            else
            {
                string defaultPath = Path.Combine(saveDirectory, currentFileName);
                if (File.Exists(defaultPath))
                {
                    LoadCachesFromFile(defaultPath);
                }
            }

            isInitialized = true;
            Log.Info("[LambdaCacheSpawner] Initialized successfully!");
        }

        private void InitializeGUIStyles()
        {
            windowStyle = new GUIStyle(GUI.skin.window)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                normal = { background = MakeTexture(new Color(0.1f, 0.1f, 0.1f, 0.9f)) },
                border = new RectOffset(10, 10, 20, 10),
                padding = new RectOffset(10, 10, 20, 10)
            };

            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                fontStyle = FontStyle.Normal,
                normal = { background = MakeTexture(new Color(0.3f, 0.3f, 0.3f, 0.8f)) },
                hover = { background = MakeTexture(new Color(0.4f, 0.4f, 0.4f, 0.8f)) },
                active = { background = MakeTexture(new Color(0.5f, 0.5f, 0.5f, 0.8f)) },
                margin = new RectOffset(2, 2, 2, 2),
                padding = new RectOffset(5, 5, 5, 5)
            };

            textFieldStyle = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 12,
                normal = { background = MakeTexture(new Color(0.2f, 0.2f, 0.2f, 0.8f)), textColor = Color.white },
                focused = { background = MakeTexture(new Color(0.3f, 0.3f, 0.3f, 0.8f)), textColor = Color.white }
            };

            labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                normal = { textColor = Color.white }
            };

            stylesInitialized = true;
        }

        private Texture2D MakeTexture(Color color)
        {
            Texture2D tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            return tex;
        }
        #endregion

        #region Input Handling
        private void HandleInput()
        {
            if (Keyboard.current != null && Keyboard.current.numpad4Key.wasPressedThisFrame)
            {
                guiEnabled = !guiEnabled;
                Log.Info($"[LambdaCacheSpawner] GUI {(guiEnabled ? "enabled" : "disabled")}");
            }
        }
        #endregion

        #region GUI Drawing
        private Vector2 scrollPosition = Vector2.zero;
        private Vector2 editorScrollPosition = Vector2.zero;
        private string newFileName = "";
        private string urlInput = "";
        private bool showFileManager = false;
        private bool showUrlLoader = false;

        private void DrawLambdaCacheGUI()
        {
            float windowWidth = showCacheEditor ? 800 : 400;
            GUILayout.BeginArea(new Rect(50, 50, windowWidth, Screen.height - 100));
            GUILayout.BeginHorizontal();

            GUILayout.BeginVertical(windowStyle, GUILayout.Width(400));

            GUILayout.Label("Lambda Cache Spawner", new GUIStyle(labelStyle) { fontSize = 16, fontStyle = FontStyle.Bold });
            GUILayout.Space(10);

            if (!string.IsNullOrEmpty(urlLoadStatus))
            {
                GUILayout.Label($"URL Status: {urlLoadStatus}", labelStyle);
                GUILayout.Space(5);
            }

            GUILayout.Label("Spawn Cache:", labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Spawn at Crosshair", buttonStyle))
            {
                SpawnCacheAtCrosshair();
            }
            if (GUILayout.Button("Spawn at Player", buttonStyle))
            {
                SpawnCacheAtPlayer();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10);

            GUILayout.Label("Cache Management:", labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button($"Clear All ({spawnedCaches.Count})", buttonStyle))
            {
                ClearAllCaches();
            }
            if (GUILayout.Button("Refresh List", buttonStyle))
            {
                RefreshCacheList();
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10);

            GUILayout.Label("File Management:", labelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Current: ", labelStyle, GUILayout.Width(60));
            GUILayout.Label(currentFileName, labelStyle);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Save", buttonStyle))
            {
                SaveCachesToFile();
            }
            if (GUILayout.Button("Load", buttonStyle))
            {
                LoadCachesFromCurrentFile();
            }
            if (GUILayout.Button("Files", buttonStyle))
            {
                showFileManager = !showFileManager;
            }
            if (GUILayout.Button("URL", buttonStyle))
            {
                showUrlLoader = !showUrlLoader;
            }
            GUILayout.EndHorizontal();

            if (showUrlLoader)
            {
                GUILayout.Space(10);
                GUILayout.Label("Load from URL:", labelStyle);
                GUILayout.BeginHorizontal();
                urlInput = GUILayout.TextField(urlInput, textFieldStyle);
                if (GUILayout.Button("Load", buttonStyle, GUILayout.Width(60)))
                {
                    if (!string.IsNullOrEmpty(urlInput))
                    {
                        StartCoroutine(LoadCachesFromURL(urlInput));
                    }
                }
                GUILayout.EndHorizontal();

                if (useProductionURL && !string.IsNullOrEmpty(productionURL))
                {
                    GUILayout.Label($"Production URL: {productionURL}", new GUIStyle(labelStyle) { fontSize = 10 });
                    if (GUILayout.Button("Load Production", buttonStyle))
                    {
                        StartCoroutine(LoadCachesFromURL(productionURL));
                    }
                }
            }

            if (showFileManager)
            {
                GUILayout.Space(10);
                GUILayout.Label("File Manager:", labelStyle);

                GUILayout.BeginHorizontal();
                GUILayout.Label("New file:", labelStyle, GUILayout.Width(60));
                newFileName = GUILayout.TextField(newFileName, textFieldStyle);
                if (GUILayout.Button("Create", buttonStyle, GUILayout.Width(60)))
                {
                    CreateNewFile();
                }
                GUILayout.EndHorizontal();

                string[] files = Directory.GetFiles(saveDirectory, "*.json");
                if (files.Length > 0)
                {
                    GUILayout.Label("Existing files:", labelStyle);
                    scrollPosition = GUILayout.BeginScrollView(scrollPosition, GUILayout.Height(150));
                    foreach (string file in files)
                    {
                        string fileName = Path.GetFileName(file);
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Button(fileName, buttonStyle))
                        {
                            currentFileName = fileName;
                            LoadCachesFromFile(file);
                        }
                        if (GUILayout.Button("×", buttonStyle, GUILayout.Width(25)))
                        {
                            DeleteFile(file);
                        }
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.EndScrollView();
                }
            }

            GUILayout.Space(10);

            if (cacheDataList.Count > 0)
            {
                GUILayout.Label($"Spawned Caches ({cacheDataList.Count}):", labelStyle);
                scrollPosition = GUILayout.BeginScrollView(scrollPosition, GUILayout.Height(200));

                for (int i = cacheDataList.Count - 1; i >= 0; i--)
                {
                    var cache = cacheDataList[i];
                    GUILayout.BeginHorizontal();

                    string statusText = cache.unlocked ? "✓" : "○";
                    GUILayout.Label($"{statusText} ID:{cache.id}", labelStyle, GUILayout.Width(60));

                    GUILayout.Label($"({cache.position.x:F1}, {cache.position.y:F1}, {cache.position.z:F1})",
                                  labelStyle, GUILayout.Width(120));

                    if (GUILayout.Button("Edit", buttonStyle, GUILayout.Width(50)))
                    {
                        selectedCacheIndex = i;
                        showCacheEditor = true;
                    }

                    if (GUILayout.Button("Remove", buttonStyle, GUILayout.Width(60)))
                    {
                        RemoveCache(i);
                    }

                    GUILayout.EndHorizontal();
                }

                GUILayout.EndScrollView();
            }

            GUILayout.Space(10);
            GUILayout.Label("Instructions:", labelStyle);
            GUILayout.Label("• Numpad 4: Toggle this GUI", new GUIStyle(labelStyle) { fontSize = 10 });
            GUILayout.Label("• Edit caches to adjust scale/offset", new GUIStyle(labelStyle) { fontSize = 10 });
            GUILayout.Label("• URL loads cache data from remote server", new GUIStyle(labelStyle) { fontSize = 10 });

            GUILayout.EndVertical();

            if (showCacheEditor && selectedCacheIndex >= 0 && selectedCacheIndex < cacheDataList.Count)
            {
                GUILayout.Space(10);
                DrawCacheEditor();
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawCacheEditor()
        {
            var cache = cacheDataList[selectedCacheIndex];
            var cacheObj = selectedCacheIndex < spawnedCaches.Count ? spawnedCaches[selectedCacheIndex] : null;

            GUILayout.BeginVertical(windowStyle, GUILayout.Width(380));

            GUILayout.BeginHorizontal();
            GUILayout.Label($"Cache Editor - ID: {cache.id}", new GUIStyle(labelStyle) { fontSize = 14, fontStyle = FontStyle.Bold });
            if (GUILayout.Button("×", buttonStyle, GUILayout.Width(25)))
            {
                showCacheEditor = false;
                selectedCacheIndex = -1;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10);

            editorScrollPosition = GUILayout.BeginScrollView(editorScrollPosition, GUILayout.Height(400));

            GUILayout.Label("Position:", labelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("X:", labelStyle, GUILayout.Width(15));
            string xPos = GUILayout.TextField(cache.position.x.ToString("F3"), textFieldStyle, GUILayout.Width(80));
            GUILayout.Label("Y:", labelStyle, GUILayout.Width(15));
            string yPos = GUILayout.TextField(cache.position.y.ToString("F3"), textFieldStyle, GUILayout.Width(80));
            GUILayout.Label("Z:", labelStyle, GUILayout.Width(15));
            string zPos = GUILayout.TextField(cache.position.z.ToString("F3"), textFieldStyle, GUILayout.Width(80));
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("Scale:", labelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("X:", labelStyle, GUILayout.Width(15));
            string xScale = GUILayout.TextField(cache.scale.x.ToString("F3"), textFieldStyle, GUILayout.Width(80));
            GUILayout.Label("Y:", labelStyle, GUILayout.Width(15));
            string yScale = GUILayout.TextField(cache.scale.y.ToString("F3"), textFieldStyle, GUILayout.Width(80));
            GUILayout.Label("Z:", labelStyle, GUILayout.Width(15));
            string zScale = GUILayout.TextField(cache.scale.z.ToString("F3"), textFieldStyle, GUILayout.Width(80));
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("Offset:", labelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("X:", labelStyle, GUILayout.Width(15));
            string xOffset = GUILayout.TextField(cache.offset.x.ToString("F3"), textFieldStyle, GUILayout.Width(80));
            GUILayout.Label("Y:", labelStyle, GUILayout.Width(15));
            string yOffset = GUILayout.TextField(cache.offset.y.ToString("F3"), textFieldStyle, GUILayout.Width(80));
            GUILayout.Label("Z:", labelStyle, GUILayout.Width(15));
            string zOffset = GUILayout.TextField(cache.offset.z.ToString("F3"), textFieldStyle, GUILayout.Width(80));
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("Rotation:", labelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("X:", labelStyle, GUILayout.Width(15));
            string xRot = GUILayout.TextField(cache.rotation.x.ToString("F1"), textFieldStyle, GUILayout.Width(80));
            GUILayout.Label("Y:", labelStyle, GUILayout.Width(15));
            string yRot = GUILayout.TextField(cache.rotation.y.ToString("F1"), textFieldStyle, GUILayout.Width(80));
            GUILayout.Label("Z:", labelStyle, GUILayout.Width(15));
            string zRot = GUILayout.TextField(cache.rotation.z.ToString("F1"), textFieldStyle, GUILayout.Width(80));
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("Notes:", labelStyle);
            cache.notes = GUILayout.TextArea(cache.notes ?? "", textFieldStyle, GUILayout.Height(60));

            GUILayout.Space(10);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Apply Changes", buttonStyle))
            {
                ApplyEditorChanges(cache, xPos, yPos, zPos, xScale, yScale, zScale, xOffset, yOffset, zOffset, xRot, yRot, zRot);
            }
            if (GUILayout.Button("Reset to Defaults", buttonStyle))
            {
                cache.scale = Vector3.one;
                cache.offset = Vector3.zero;
                ApplyCacheTransform(cache, cacheObj);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("Scale Presets:", labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("0.5x", buttonStyle))
            {
                cache.scale = Vector3.one * 0.5f;
                ApplyCacheTransform(cache, cacheObj);
            }
            if (GUILayout.Button("1x", buttonStyle))
            {
                cache.scale = Vector3.one;
                ApplyCacheTransform(cache, cacheObj);
            }
            if (GUILayout.Button("1.5x", buttonStyle))
            {
                cache.scale = Vector3.one * 1.5f;
                ApplyCacheTransform(cache, cacheObj);
            }
            if (GUILayout.Button("2x", buttonStyle))
            {
                cache.scale = Vector3.one * 2f;
                ApplyCacheTransform(cache, cacheObj);
            }
            GUILayout.EndHorizontal();

            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        // 13 parameters and 12 of them are strings called xSomething. claudes plan, claudes plan, claudes plan. genuinely the ugliest signature in the building and i will not be elaborating
        private void ApplyEditorChanges(LambdaCacheData cache, string xPos, string yPos, string zPos,
            string xScale, string yScale, string zScale, string xOffset, string yOffset, string zOffset,
            string xRot, string yRot, string zRot)
        {
            if (float.TryParse(xPos, out float x) && float.TryParse(yPos, out float y) && float.TryParse(zPos, out float z))
            {
                cache.position = new Vector3(x, y, z);
            }

            if (float.TryParse(xScale, out float sx) && float.TryParse(yScale, out float sy) && float.TryParse(zScale, out float sz))
            {
                cache.scale = new Vector3(sx, sy, sz);
            }

            if (float.TryParse(xOffset, out float ox) && float.TryParse(yOffset, out float oy) && float.TryParse(zOffset, out float oz))
            {
                cache.offset = new Vector3(ox, oy, oz);
            }

            if (float.TryParse(xRot, out float rx) && float.TryParse(yRot, out float ry) && float.TryParse(zRot, out float rz))
            {
                cache.rotation = new Vector3(rx, ry, rz);
            }

            var cacheObj = selectedCacheIndex < spawnedCaches.Count ? spawnedCaches[selectedCacheIndex] : null;
            ApplyCacheTransform(cache, cacheObj);

            Log.Info($"[LambdaCacheSpawner] Applied changes to cache {cache.id}");
        }

        private void ApplyCacheTransform(LambdaCacheData cache, GameObject cacheObj)
        {
            if (cacheObj != null)
            {
                cacheObj.transform.position = cache.position + cache.offset;
                cacheObj.transform.rotation = Quaternion.Euler(cache.rotation);
                cacheObj.transform.localScale = cache.scale;
            }
        }
        #endregion

        #region Cache Management
        private void SpawnCacheAtCrosshair()
        {
            if (playerCamera == null)
            {
                Log.Error("[LambdaCacheSpawner] Player camera not found!");
                return;
            }

            Ray ray = playerCamera.ScreenPointToRay(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0));

            if (Physics.Raycast(ray, out RaycastHit hit, maxRaycastDistance, raycastLayers))
            {
                Vector3 spawnPosition = hit.point + spawnOffset;
                Vector3 spawnRotation = Quaternion.LookRotation(hit.normal).eulerAngles;

                SpawnCache(spawnPosition, spawnRotation);
                Log.Info($"[LambdaCacheSpawner] Spawned cache at raycast hit: {hit.point}");
            }
            else
            {
                Log.Warn("[LambdaCacheSpawner] No valid surface found for cache placement!");

                Vector3 fallbackPos = playerCamera.transform.position + playerCamera.transform.forward * 3f;
                SpawnCache(fallbackPos, Vector3.zero);
            }
        }

        private void SpawnCacheAtPlayer()
        {
            if (GorillaTagger.Instance?.bodyCollider?.transform != null)
            {
                Vector3 playerPos = GorillaTagger.Instance.bodyCollider.transform.position;
                Vector3 spawnPos = playerPos + Vector3.forward * 2f + Vector3.up * 0.5f;
                SpawnCache(spawnPos, Vector3.zero);
                Log.Info($"[LambdaCacheSpawner] Spawned cache at player position");
            }
            else
            {
                Log.Error("[LambdaCacheSpawner] Player position not found!");
            }
        }

        private void SpawnCache(Vector3 position, Vector3 rotation)
        {
            if (Plugin.Instance?.LambdaCachePrefab == null)
            {
                Log.Error("[LambdaCacheSpawner] LambdaCachePrefab not found in Plugin.Instance!");
                return;
            }

            GameObject cacheObj = Instantiate(Plugin.Instance.LambdaCachePrefab, position, Quaternion.Euler(rotation));

            LambdaCache cacheComponent = cacheObj.GetComponent<LambdaCache>();
            if (cacheComponent == null)
            {
                cacheComponent = cacheObj.AddComponent<LambdaCache>();
            }

            int newId = GetNextCacheId();
            cacheComponent.id = newId;

            spawnedCaches.Add(cacheObj);

            LambdaCacheData cacheData = new LambdaCacheData(newId, position, rotation, false, "");
            cacheDataList.Add(cacheData);

            ApplyCacheTransform(cacheData, cacheObj);

            Log.Info($"[LambdaCacheSpawner] Spawned Lambda Cache with ID: {newId} at {position}");
        }

        private int GetNextCacheId()
        {
            int maxId = 0;
            foreach (var cache in cacheDataList)
            {
                if (cache.id > maxId)
                    maxId = cache.id;
            }
            return maxId + 1;
        }

        public void ClearAllCaches()
        {
            foreach (var cacheObj in spawnedCaches)
            {
                if (cacheObj != null)
                {
                    if (Plugin.Instance != null)
                    {
                        Plugin.Instance.createdObjects.Remove(cacheObj);
                    }
                    Destroy(cacheObj);
                }
            }

            spawnedCaches.Clear();
            cacheDataList.Clear();
            selectedCacheIndex = -1;
            showCacheEditor = false;

            Log.Info("[LambdaCacheSpawner] Cleared all spawned caches");
        }

        private void RemoveCache(int index)
        {
            if (index >= 0 && index < cacheDataList.Count && index < spawnedCaches.Count)
            {
                if (spawnedCaches[index] != null)
                {
                    Destroy(spawnedCaches[index]);
                }

                spawnedCaches.RemoveAt(index);
                cacheDataList.RemoveAt(index);

                if (selectedCacheIndex == index)
                {
                    selectedCacheIndex = -1;
                    showCacheEditor = false;
                }
                else if (selectedCacheIndex > index)
                {
                    selectedCacheIndex--;
                }

                Log.Info($"[LambdaCacheSpawner] Removed cache at index {index}");
            }
        }

        private void RefreshCacheList()
        {
            for (int i = spawnedCaches.Count - 1; i >= 0; i--)
            {
                if (spawnedCaches[i] == null)
                {
                    spawnedCaches.RemoveAt(i);
                    if (i < cacheDataList.Count)
                    {
                        cacheDataList.RemoveAt(i);
                    }
                }
            }

            Log.Info("[LambdaCacheSpawner] Refreshed cache list");
        }
        #endregion

        #region URL Loading
        private IEnumerator LoadCachesFromURL(string url)
        {
            if (string.IsNullOrEmpty(url))
            {
                urlLoadStatus = "Error: URL is empty";
                yield break;
            }

            urlLoadStatus = "Loading from URL...";
            Log.Info($"[LambdaCacheSpawner] Loading caches from URL: {url}");

            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = (int)urlLoadTimeout;
                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        string jsonData = request.downloadHandler.text;
                        LambdaCacheCollection collection = JsonConvert.DeserializeObject<LambdaCacheCollection>(jsonData);

                        if (collection?.caches != null)
                        {
                            ClearAllCaches();
                            LoadCachesFromCollection(collection);
                            collection.sourceUrl = url;
                            urlLoadStatus = $"Loaded {collection.caches.Count} caches from URL";
                            Log.Info($"[LambdaCacheSpawner] Successfully loaded {collection.caches.Count} caches from URL");
                        }
                        else
                        {
                            urlLoadStatus = "Error: Invalid JSON format";
                            Log.Error("[LambdaCacheSpawner] Invalid JSON format received from URL");
                        }
                    }
                    catch (Exception ex)
                    {
                        urlLoadStatus = $"Error: JSON parsing failed";
                        Log.Error($"[LambdaCacheSpawner] Failed to parse JSON from URL: {ex.Message}");
                    }
                }
                else
                {
                    urlLoadStatus = $"Error: {request.error}";
                    Log.Error($"[LambdaCacheSpawner] Failed to load from URL: {request.error}");
                }
            }

            StartCoroutine(ClearUrlStatus(5f));
        }

        private IEnumerator ClearUrlStatus(float delay)
        {
            yield return new WaitForSeconds(delay);
            urlLoadStatus = "";
        }
        #endregion

        #region File Management
        private void SaveCachesToFile()
        {
            try
            {
                LambdaCacheCollection collection = new LambdaCacheCollection();
                collection.caches = new List<LambdaCacheData>(cacheDataList);

                string filePath = Path.Combine(saveDirectory, currentFileName);

                var settings = new JsonSerializerSettings
                {
                    ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                    Formatting = Formatting.Indented
                };

                string jsonData = JsonConvert.SerializeObject(collection, settings);

                File.WriteAllText(filePath, jsonData);

                Log.Info($"[LambdaCacheSpawner] Saved {collection.caches.Count} caches to {filePath}");
            }
            catch (Exception ex)
            {
                Log.Error($"[LambdaCacheSpawner] Failed to save caches: {ex.Message}");
            }
        }

        private void LoadCachesFromCurrentFile()
        {
            string filePath = Path.Combine(saveDirectory, currentFileName);
            LoadCachesFromFile(filePath);
        }

        private void LoadCachesFromFile(string filePath)
        {
            if (!File.Exists(filePath))
            {
                Log.Warn($"[LambdaCacheSpawner] File does not exist: {filePath}");
                return;
            }

            try
            {
                string jsonData = File.ReadAllText(filePath);
                LambdaCacheCollection collection = JsonConvert.DeserializeObject<LambdaCacheCollection>(jsonData);

                if (collection?.caches != null)
                {
                    ClearAllCaches();
                    LoadCachesFromCollection(collection);
                    currentFileName = Path.GetFileName(filePath);
                    Log.Info($"[LambdaCacheSpawner] Loaded {collection.caches.Count} caches from {filePath}");
                }
            }
            catch (Exception ex)
            {
                Log.Error($"[LambdaCacheSpawner] Failed to load caches from {filePath}: {ex.Message}");
            }
        }

        private void LoadCachesFromCollection(LambdaCacheCollection collection)
        {
            foreach (var cacheData in collection.caches)
            {
                if (cacheData.scale == Vector3.zero) cacheData.scale = Vector3.one;

                SpawnCache(cacheData.position, cacheData.rotation);

                if (spawnedCaches.Count > 0)
                {
                    var lastCache = spawnedCaches[spawnedCaches.Count - 1];
                    var cacheComponent = lastCache.GetComponent<LambdaCache>();
                    if (cacheComponent != null)
                    {
                        cacheComponent.id = cacheData.id;

                        if (cacheData.unlocked)
                        {
                            PlayerPrefs.SetInt("lambda_cache_" + cacheData.id, 1);
                        }
                    }

                    if (cacheDataList.Count > 0)
                    {
                        var lastData = cacheDataList[cacheDataList.Count - 1];
                        lastData.id = cacheData.id;
                        lastData.unlocked = cacheData.unlocked;
                        lastData.notes = cacheData.notes;
                        lastData.scale = cacheData.scale;
                        lastData.offset = cacheData.offset;

                        ApplyCacheTransform(lastData, lastCache);
                    }
                }
            }
        }

        private void CreateNewFile()
        {
            if (string.IsNullOrWhiteSpace(newFileName))
            {
                Log.Warn("[LambdaCacheSpawner] Please enter a filename");
                return;
            }

            if (!newFileName.EndsWith(".json"))
            {
                newFileName += ".json";
            }

            currentFileName = newFileName;
            newFileName = "";

            ClearAllCaches();
            SaveCachesToFile();

            Log.Info($"[LambdaCacheSpawner] Created new file: {currentFileName}");
        }

        private void DeleteFile(string filePath)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                    Log.Info($"[LambdaCacheSpawner] Deleted file: {filePath}");

                    if (Path.GetFileName(filePath) == currentFileName)
                    {
                        currentFileName = "lambda_caches_default.json";
                        ClearAllCaches();
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error($"[LambdaCacheSpawner] Failed to delete file {filePath}: {ex.Message}");
            }
        }
        #endregion

        #region Public API
        public void SpawnCacheAtPosition(Vector3 worldPosition, Vector3 eulerRotation = default, Vector3 scale = default, Vector3 offset = default)
        {
            SpawnCache(worldPosition, eulerRotation);

            if (cacheDataList.Count > 0)
            {
                var lastCache = cacheDataList[cacheDataList.Count - 1];
                if (scale != default) lastCache.scale = scale;
                if (offset != default) lastCache.offset = offset;

                var lastObj = spawnedCaches.Count > 0 ? spawnedCaches[spawnedCaches.Count - 1] : null;
                ApplyCacheTransform(lastCache, lastObj);
            }
        }

        public List<LambdaCacheData> GetAllCacheData()
        {
            return new List<LambdaCacheData>(cacheDataList);
        }

        public int GetCacheCount()
        {
            return spawnedCaches.Count;
        }

        public void SetGUIEnabled(bool enabled)
        {
            guiEnabled = enabled;
        }

        public void LoadFromURL(string url)
        {
            if (!string.IsNullOrEmpty(url))
            {
                StartCoroutine(LoadCachesFromURL(url));
            }
        }

        public void SetProductionURL(string url)
        {
            productionURL = url;
            useProductionURL = !string.IsNullOrEmpty(url);
        }
        #endregion
    }
}
