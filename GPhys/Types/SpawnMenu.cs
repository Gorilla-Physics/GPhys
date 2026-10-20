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

using BepInEx;
using GorillaExtensions;
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types.HEVModules;
using GPhys.Types.Maps;
using GPhys.Types.Maps.Xen;
using GPhys.Types.Objects;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.UI;
using static GPhys.Types.SpawnMenu;
using XRController = UnityEngine.XR.Interaction.Toolkit.XRController;

namespace GPhys.Types
{
    public class SpawnMenu : Singleton<SpawnMenu>
    {
        public class ImageTextAutoScalerWidth : MonoBehaviour
        {
            public TextMeshProUGUI text;
            public Image image;

            private void Start()
            {
                UpdateImageSize();
            }

            public void Update()
            {
                if (text == null || image == null) return;

                UpdateImageSize();
            }

            private void UpdateImageSize()
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(text.GetComponent<RectTransform>());
                Vector2 size = new Vector2(text.preferredWidth, text.preferredHeight);
                image.rectTransform.sizeDelta = size;

                image.rectTransform.pivot = new Vector2(0, text.rectTransform.pivot.y);

                Vector2 textPos = text.rectTransform.anchoredPosition;
                float offsetX = text.rectTransform.rect.width * text.rectTransform.pivot.x;
                image.rectTransform.anchoredPosition = new Vector2(textPos.x - offsetX, textPos.y);
            }
        }

        public class ButtonHoverHandler : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public Action onHoverEnter;
            public Action onHoverExit;

            public void OnPointerEnter(PointerEventData eventData)
            {
                onHoverEnter?.Invoke();
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                onHoverExit?.Invoke();
            }
        }

        public struct Selection
        {
            public GameObject selection;
            public Image highlight;
            public Category category;
            public List<Button> buttons;
            public Action onClick;

            public Selection(GameObject selection, Category category)
            {
                this.selection = selection;
                this.category = category;
                this.buttons = new List<Button>();
            }
        }

        public struct Category
        {
            public GameObject category;
            public List<Button> buttons;

            public Category(GameObject category, List<Button> buttons)
            {
                this.category = category;
                this.buttons = new List<Button>();
            }
        }

        public struct Button
        {
            public GameObject button;
            public Action onClick;
            public Plugin.GPhysObject gphysObject;
            public bool isAddon;

            public Button(GameObject button)
            {
                this.button = button;
            }
        }

        public struct Addon
        {
            public string name;
            public Plugin.AddonInfo info;
            public GameObject button;

            public Addon(string name, Plugin.AddonInfo info, GameObject button)
            {
                this.name = name;
                this.info = info;
                this.button = button;
            }
        }

        public struct Track
        {
            public int Index = 0;
            public UnityEngine.UI.Button button;

            public Track(int index, UnityEngine.UI.Button button)
            {
                this.Index = index;
                this.button = button;
            }
        }

        public enum Page
        {
            Spawnlists,
            Addons,
            Music,
            Util,
            Settings
        }

        public Page currentPage = Page.Spawnlists;
        public Canvas canvas;

        public Dictionary<Button, Page> tabButtons = new Dictionary<Button, Page>();
        public GameObject TPC;

        public GameObject SpawnlistsPage;
        public GameObject AddonsPage;
        public GameObject MusicPage;
        public GameObject UtilPage;
        public GameObject SettingsPage;

        public UnityEngine.UI.Button SpawnlistsTab;
        public UnityEngine.UI.Button AddonsTab;
        public UnityEngine.UI.Button MusicTab;
        public UnityEngine.UI.Button UtilTab;
        public UnityEngine.UI.Button SettingsTab;

        #region spawnlists
        public GameObject Selection_Prefab;
        public GameObject Category_Prefab;
        public GameObject Button_Prefab;
        #endregion spawnlists
        #region addons
        public GameObject Addon_Prefab;
        #endregion addons
        #region music
        public GameObject Music_Prefab;
        public int musicIndex = 0;
        #endregion music
        #region utils
        public GameObject utilcatprefab;
        public GameObject utilbuttonprefab;

        public Dictionary<string, Dictionary<string, Action>> utils = new Dictionary<string, Dictionary<string, Action>>()
{
    {
        "Core Utilities", new()
        {
            {
                "Kill Player",
                () =>
                {
                    if (GTHealth.Instance != null)
                    {
                        try
                        {
                            GTHealth.Instance.Damage(1000f);
                        }
                        catch (Exception e)
                        {
                            Debug.LogError($"Failed to kill player: {e.Message}");
                        }
                    }
                    else
                    {
                        Debug.LogWarning("Cannot kill player: GTHealth.Instance is null");
                    }
                }
            },
            { "Test Campaign", () => MapManager.EnterMap(typeof(XenPart1)) },
            { "Tech Demo", () => MapManager.EnterMap(typeof(TechDemoRoom)) },
            {
                "Spawn Fire",
                () => FlameManager.SpawnFlame(
                    "Default",
                    GorillaTagger.Instance.offlineVRRig.bodyTransform.position + new Vector3(0, 0, 2),
                    Quaternion.identity,
                    15f
                )
            },
            {
                "Explosion Fire",
                () => FlameManager.SpawnFlameExplosion(
                    "Default",
                    GorillaTagger.Instance.offlineVRRig.bodyTransform.position + new Vector3(0, 0, 2),
                    6,
                    15f,
                    5f,
                    15f
                )
            },
            { "Give HEV", () => HEVSuit.Instance.hevEquiped = true },
            { "Give HEV LJM", () => HEVSuit.Instance.AddExtension(new HEVLongJumpModule()) },
            { "Give HEV LE", () => HEVSuit.Instance.AddExtension(new HEVLaserEyes()) },
            { "Kill All GNPCs", () => Plugin.KillAllNPCs() },
            { "Toggle GodMode", () => GTHealth.godMode.SetValue(GTHealth.godMode.Value == "1" ? "0" : "1") },
            { "Cleanup", () => Plugin.Instance.Cleanup() }
        }
    },
    {
        "Player Utilities", new()
        {
            {
                "Teleport to Origin",
                () =>
                {
                    var player = GTPlayer.Instance;
                    if (player != null)
                        player.transform.position = Vector3.zero;
                }
            },
            {
                "Reset Player Rotation",
                () =>
                {
                    var player = GTPlayer.Instance;
                    if (player != null)
                        player.transform.rotation = Quaternion.identity;
                }
            },
            {
                "Infinite Health",
                () =>
                {
                    if (GTHealth.Instance != null)
                        GTHealth.Instance.SetHealth(GTHealth.Instance.maxHealth);
                }
            },
            { "Show Credits", () => CreditsManager.ShowCredits() },
            { "Screenshot", () => _ = Plugin.TakePhotoAsync(Camera.main, "", false, "gphys_screenshot", 1920, 1080) }
        }
    },
    {
        "H.E.V. Suit System", new()
        {
            { "Play HEV Logon", () => HEVSuit.Instance.PlayPredefinedSequence("logon", true) },
            { "Play HEV PowerUp", () => HEVSuit.Instance.PlayPredefinedSequence("powerup", true) },
            { "Play Flatline", () => HEVSuit.Instance.StartCoroutine(HEVSuit.Instance.PlayFlatline()) },
            { "HEV Heal 25", () => HEVSuit.Instance.Heal(25f, GTHealth.Instance.currentHealth) },
            { "HEV Heal 50", () => HEVSuit.Instance.Heal(50f, GTHealth.Instance.currentHealth) },
            { "HEV Heal 100", () => HEVSuit.Instance.Heal(100f, GTHealth.Instance.currentHealth) },
            {
                "Show HEV GUI",
                () =>
                {
                    if (VRGUI.Instance != null)
                        VRGUI.Instance.StartCoroutine(VRGUI.Instance.ShowHEVWidget());
                }
            }
        }
    },
    {
        "GNPC Management", new()
        {
            { "Kill All NPCs", () => Plugin.KillAllNPCs() },
            {
                "Heal All NPCs",
                () =>
                {
                    foreach (var gnpc in Plugin.SpawnedGNPCs_GNPCType)
                    {
                        if (gnpc != null && !gnpc.IsDead)
                            gnpc.Heal(gnpc.maxHealth);
                    }
                }
            },
            {
                "Damage All NPCs",
                () =>
                {
                    foreach (var gnpc in Plugin.SpawnedGNPCs_GNPCType)
                    {
                        if (gnpc != null && !gnpc.IsDead)
                            gnpc.TakeDamage(25f, "Server");
                    }
                }
            },
            {
                "Toggle NPC Thinking",
                () =>
                {
                    GNPC.globalDisableThinking = !GNPC.globalDisableThinking;
                    Debug.Log($"Global NPC thinking: {!GNPC.globalDisableThinking}");
                }
            },
            {
                "Force NPCs Idle",
                () =>
                {
                    foreach (var gnpc in Plugin.SpawnedGNPCs_GNPCType)
                    {
                        if (gnpc != null)
                            gnpc.ForceChangeState("idle");
                    }
                }
            },
            {
                "NPC Count Info",
                () =>
                {
                    int totalNPCs = Plugin.SpawnedGNPCs_GNPCType?.Count ?? 0;
                    int aliveNPCs = Plugin.SpawnedGNPCs_GNPCType?.Count(npc => npc != null && !npc.IsDead) ?? 0;
                    Debug.Log($"Total NPCs: {totalNPCs}, Alive: {aliveNPCs}");
                    if (VRGUI.Instance != null)
                        VRGUI.Instance.ShowCaptionsText($"NPCs: {totalNPCs} total, {aliveNPCs} alive", Color.cyan, 3f);
                }
            }
        }
    },
    {
        "Headcrab Canister System", new()
        {
            {
                "Launch Single Strike",
                () =>
                {
                    var playerPos = GTPlayer.Instance?.transform.position ?? Vector3.zero;
                    var frontPos = playerPos + GTPlayer.Instance?.transform.forward * 10f ?? Vector3.forward * 10f;
                    HeadcrabCanisterManager.LaunchStrikeAt(frontPos, HeadcrabType.Normal, 4);
                }
            },
            {
                "Launch Fast Headcrabs",
                () =>
                {
                    var playerPos = GTPlayer.Instance?.transform.position ?? Vector3.zero;
                    var frontPos = playerPos + GTPlayer.Instance?.transform.forward * 10f ?? Vector3.forward * 10f;
                    HeadcrabCanisterManager.LaunchStrikeAt(frontPos, HeadcrabType.Fast, 6);
                }
            },
            {
                "Launch Poison Headcrabs",
                () =>
                {
                    var playerPos = GTPlayer.Instance?.transform.position ?? Vector3.zero;
                    var frontPos = playerPos + GTPlayer.Instance?.transform.forward * 10f ?? Vector3.forward * 10f;
                    HeadcrabCanisterManager.LaunchStrikeAt(frontPos, HeadcrabType.Poison, 3);
                }
            },
            {
                "Random Strikes",
                () =>
                {
                    var playerPos = GTPlayer.Instance?.transform.position ?? Vector3.zero;
                    HeadcrabCanisterManager.CreateRandomAttack(playerPos, 20f, 5);
                }
            },
            {
                "Circular Barrage",
                () =>
                {
                    var playerPos = GTPlayer.Instance?.transform.position ?? Vector3.zero;
                    var barrage = HeadcrabCanisterManager.Instance.CreateCircularBarrage(playerPos, 15f, 8);
                    HeadcrabCanisterManager.Instance.LaunchBarrage(barrage);
                }
            },
            { "Emergency Stop", () => HeadcrabCanisterManager.Instance?.EmergencyStop() },
            { "Play Warning Siren", () => HeadcrabCanisterManager.Instance?.PlayWarningSound(10f) }
        }
    },
    {
        "Debug & Performance", new()
        {
            {
                "Toggle GProfiler",
                () =>
                {
                    if (GProfiler.Instance != null)
                    {
                        var field = typeof(GProfiler).GetField("_visible", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                        if (field != null)
                        {
                            bool current = (bool)field.GetValue(null);
                            field.SetValue(null, !current);
                        }
                    }
                }
            },
            { "Start Profiling", () => GProfiler.Begin("Manual Test") },
            { "End Profiling", () => GProfiler.End("Manual Test") },
            {
                "Memory Cleanup",
                () =>
                {
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                }
            },
            {
                "Log Object Count",
                () =>
                {
                    int objCount = Plugin.Instance.createdObjects?.Count ?? 0;
                    Debug.Log($"Created Objects: {objCount}");
                }
            }
        }
    },
    {
        "Audio Controls", new()
        {
            {
                "Stop All Music",
                () =>
                {
                    if (Plugin.Instance.Music2D) Plugin.Instance.Music2D.Stop();
                    MusicPlayer.StopMusic();
                }
            },
{
"Play Random Music",
() =>
{
if (Plugin.Instance.MusicClips.Length > 0)
MusicPlayer.PlayMusic(UnityEngine.Random.Range(0, Plugin.Instance.MusicClips.Length));
}
},
{
"Test HEV Sounds",
() =>
{
var sounds = new[] { "hev_logon", "powerarmor_on", "vitalsigns_on", "safe_day" };
string randomSound = sounds[UnityEngine.Random.Range(0, sounds.Length)];
HEVSuit.Instance.PlaySound(randomSound, 1f, true);
}
},
{ "Mute All Audio", () => AudioListener.volume = AudioListener.volume > 0 ? 0 : 1 }
}
},
{
"Plugin Management", new()
{
{
"Reload Plugins",
() =>
{
string pluginDir = Path.Combine(Paths.PluginPath, "GPhys", "Addons");
PluginLoader.LoadPluginsFromDirectory(pluginDir, Plugin.Instance);
}
},
{ "Update Script Plugins", () => PluginLoader.UpdateScriptedPlugins() },
{
"Plugin Count",
() =>
{
int count = Plugin.Instance.customPlugins?.Count ?? 0;
Debug.Log($"Loaded plugins: {count}");
if (VRGUI.Instance != null)
VRGUI.Instance.ShowCaptionsText($"Plugins: {count}", Color.cyan, 2f);
}
}
}
},
{
"Sentences System", new()
{
{
"Test Sentence",
() =>
{
if (SentencesSystem.Instance != null)
{
                    var source = Plugin.Instance.GetComponent<AudioSource>();
                    if (source == null) source = Plugin.Instance.gameObject.AddComponent<AudioSource>();
                    SentencesSystem.Instance.PlaySentence("test_sentence", source);
}
}
},
{
"Reload Sentences",
() =>
{
if (SentencesSystem.Instance != null)
{
string sentencePath = Path.Combine(Paths.ConfigPath, "sentences.txt");
if (File.Exists(sentencePath))
SentencesSystem.Instance.LoadSentences(sentencePath);
}
}
}
}
}
};

        #endregion

        #region spawnlists
        public List<Selection> Selections = new List<Selection>();
        public List<Category> Categories = new List<Category>();
        public List<Button> Buttons = new List<Button>();
        public Dictionary<Selection, Category> SelectionsToCategories = new Dictionary<Selection, Category>();
        public Dictionary<Category, List<Button>> CategoryButtons = new Dictionary<Category, List<Button>>();
        #endregion
        #region addons
        public List<Addon> Addons = new List<Addon>();
        #endregion

        public XRController rightHand;

        private XRRayInteractor xrRay;
        private LineRenderer xrLine;
        private TrackedDeviceGraphicRaycaster xrCaster;
        private XRUIInputModule xrUIMod;
        private EventSystem xrEvent;
        private bool xrReady = false;
        private PointerEventData xrPtr;
        private readonly List<RaycastResult> xrHits = new List<RaycastResult>();
        private GameObject xrHover;
        private ScrollRect xrHoverScroll;
        private ScrollRect xrDragScroll;
        private bool xrTrigLast;
        private bool xrPrimLast;
        private bool xrDrag;
        private Vector3 xrDragPt;
        private Quaternion xrDragRot;
        private Vector2 xrDragNorm;

        public void Start()
        {
            canvas = GetComponentInChildren<Canvas>();

            if (XRSettings.isDeviceActive)
            {
                XRController[] controllers = GameObject.FindObjectsOfType<XRController>();
                rightHand = controllers.Select(c => c).FirstOrDefault(c => c.controllerNode == XRNode.RightHand);
            }

            SpawnlistsPage = transform.FindBone("SpawnlistsPage").gameObject;
            AddonsPage = transform.FindBone("AddonsPage").gameObject;
            MusicPage = transform.FindBone("MusicPage").gameObject;
            UtilPage = transform.FindBone("UtilPage").gameObject;

            SpawnlistsTab = transform.FindBone("Spawnlists").GetComponent<UnityEngine.UI.Button>();
            AddonsTab = transform.FindBone("Addons").GetComponent<UnityEngine.UI.Button>();
            MusicTab = transform.FindBone("Music").GetComponent<UnityEngine.UI.Button>();
            UtilTab = transform.FindBone("Util").GetComponent<UnityEngine.UI.Button>();

            if (SpawnlistsTab == null || AddonsTab == null || MusicTab == null || UtilTab == null)
            {
                Debug.LogError("[SpawnMenu] One or more tab buttons are missing. Please check the hierarchy.");
                return;
            }

            SpawnlistsTab.onClick.AddListener(() => { currentPage = Page.Spawnlists; UpdatePageVisibility(); });
            AddonsTab.onClick.AddListener(() => { currentPage = Page.Addons; UpdatePageVisibility(); });
            MusicTab.onClick.AddListener(() => { currentPage = Page.Music; UpdatePageVisibility(); });
            UtilTab.onClick.AddListener(() => { currentPage = Page.Util; UpdatePageVisibility(); });

            #region spawnlists
            Selection_Prefab = transform.FindBone("Selection_Prefab").gameObject;
            Category_Prefab = transform.FindBone("Category_Prefab").gameObject;
            Button_Prefab = Category_Prefab.transform.FindBone("Button_Prefab").gameObject;
            List<Plugin.GPhysObject> gphysObjs = Plugin.Instance.allPrefabs;

            Plugin.GPhysObject ConvertCustomToGPhys(Func<Vector3, Quaternion, GameObject> custom, string name)
            {
                return new Plugin.GPhysObject
                {
                    Info = new Plugin.GPhysObject.Data
                    {
                        NickName = name,
                        ObjectType = "Custom"
                    },
                    SpawnAction = (position, rotation) => custom(position, rotation)
                };
            }

            Button convertSpawnableToButton(Plugin.GPhysObject objec, Category category)
            {
                if (objec == null || objec.Info == null || category.category == null)
                {
                    Debug.LogWarning("convertSpawnableToButton: objec, objec.Info, or category.category is null.");
                    return default;
                }

                if (Button_Prefab == null)
                {
                    Debug.LogWarning("convertSpawnableToButton: Button_Prefab is null.");
                    return default;
                }

                GameObject button = Instantiate(Button_Prefab, category.category.transform);
                if (button == null)
                {
                    Debug.LogWarning("convertSpawnableToButton: Instantiated button is null.");
                    return default;
                }

                button.SetActive(true);
                button.name = objec.Info.NickName + "_Button";

                var text = button.transform.FindBone("Text");
                if (text == null)
                {
                    Debug.LogWarning("convertSpawnableToButton: 'Text' child not found.");
                    return default;
                }
                var textComp = text.GetComponent<TextMeshProUGUI>();
                if (textComp == null)
                {
                    Debug.LogWarning("convertSpawnableToButton: Text component not found.");
                    return default;
                }
                textComp.text = objec.Info.NickName;

                Button btn = new Button(button);
                btn.onClick = () =>
                { //GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0, 0.4f, 0)
                    Vector3 basePos = !Keyboard.current.uKey.isPressed
                        ? TraceLineAndGetPosition(Camera.main.transform.position, Camera.main.transform.position + Camera.main.transform.forward * int.MaxValue, LayerMask.GetMask("Gorilla Object", "Default", "NoMirror"))
                        : TPC.transform.position;
                    if (objec.RaycastedSpawnAction != null)
                    {
                        objec.RaycastedSpawnAction(basePos);
                    }
                    else if (objec.SpawnAction != null)
                    {
                        objec.SpawnAction(basePos, Quaternion.identity);
                    }
                    else
                    {
                        Debug.LogWarning($"No spawn action available for {objec.Info.NickName}");
                    }
                    AudioClip spawnSound = Plugin.Instance.clickAudioClip;
                    if (spawnSound != null)
                    {
                        spawnSound.PlayClip2D(1f);
                    }
                };
                btn.gphysObject = objec;
                var buttonTexture = button.transform.Find("ButtonTexture");
                if (buttonTexture == null)
                {
                    Debug.LogWarning("convertSpawnableToButton: 'ButtonTexture' child not found.");
                    return default;
                }
                var outlineTexture = button.transform.Find("Outline").GetComponent<Image>();
                if (outlineTexture == null)
                {
                    Debug.LogWarning("convertSpawnableToButton: 'Outline' child not found.");
                    return default;
                }
                outlineTexture.raycastTarget = false;

                var uiButton = buttonTexture.GetComponent<UnityEngine.UI.Button>();
                if (uiButton == null)
                {
                    Debug.LogWarning("convertSpawnableToButton: UnityEngine.UI.Button component not found.");
                    return default;
                }
                uiButton.onClick.AddListener(() => btn.onClick?.Invoke());

                var buttonImage = buttonTexture.GetComponent<RawImage>();
                if (buttonImage == null)
                {
                    Debug.LogWarning("convertSpawnableToButton: RawImage component not found.");
                }
                if (objec.Icon != null)
                {
                    buttonImage.texture = objec.Icon;
                }
                else
                {
                    if (objec.ReloadIconFunc != null)
                        objec.ReloadIconFunc.Invoke((t) => { if (t == null) { buttonImage.texture = t; } });
                }

                var hoverHandler = uiButton.gameObject.AddComponent<ButtonHoverHandler>();
                hoverHandler.onHoverEnter = () =>
                {
                    AudioClip hoverSound = Plugin.Instance.hoverAudioClip;
                    if (hoverSound != null)
                    {
                        hoverSound.PlayClip2D(1f);
                    }
                };

                Buttons.Add(btn);
                CategoryButtons[category].Add(btn);

                return btn;
            }

            Category createCategory(string name, Texture2D texture)
            {
                GameObject category = Instantiate(Category_Prefab, Category_Prefab.transform.parent);
                GameObject select = Instantiate(Selection_Prefab, Selection_Prefab.transform.parent);

                #region cat
                category.name = name + "_Category";
                category.transform.FindBone("Button_Prefab").gameObject.Destroy();
                #endregion

                #region select
                TextMeshProUGUI text = select.transform.GetChild(1).GetComponent<TextMeshProUGUI>();
                Image image = select.transform.GetChild(0).GetComponent<Image>();
                RawImage icon = select.transform.GetChild(2).GetComponent<RawImage>();
                text.text = name;
                icon.texture = texture;

                ImageTextAutoScalerWidth w = text.gameObject.AddComponent<ImageTextAutoScalerWidth>();
                w.text = text;
                w.image = image;

                UnityEngine.UI.Button button = select.GetComponent<UnityEngine.UI.Button>();
                button.onClick.AddListener(() =>
                {
                    SelectCategory(Categories.Find(c => c.category == category));
                });
                #endregion

                Category cat = new Category(category, new List<Button>());
                Selection sel = new Selection(select, cat);
                sel.highlight = image;
                Selections.Add(sel);
                Categories.Add(cat);
                SelectionsToCategories[sel] = cat;
                return cat;
            }

            Dictionary<string, Category> categoriesByType = new Dictionary<string, Category>();

            for (int i = 0; i < gphysObjs.Count; i++)
            {
                var obj = gphysObjs[i];
                if (obj == null || obj.Info == null) continue;

                string type = obj.Info.ObjectType ?? "Misc";
                if (!categoriesByType.TryGetValue(type, out Category cat))
                {
                    Texture2D icon;
                    switch (type)
                    {
                        default:
                            icon = PrecacheAsset<Texture2D>("monkey");
                            break;
                    }
                    cat = createCategory(type, icon);
                    categoriesByType[type] = cat;
                    CategoryButtons[cat] = new List<Button>();
                }

                convertSpawnableToButton(obj, cat);
            }

            Dictionary<string, Func<Vector3, Quaternion, GameObject>> customSpawnables = Plugin.Instance.customSpawnables;
            for (int i = 0; i < customSpawnables.Count; i++)
            {
                var kvp = customSpawnables.ElementAt(i);
                string name = kvp.Key;
                Func<Vector3, Quaternion, GameObject> customFunc = kvp.Value;
                string type = "Custom";
                if (!categoriesByType.TryGetValue(type, out Category cat))
                {
                    Texture2D icon = PrecacheAsset<Texture2D>("package");
                    cat = createCategory(type, icon);
                    categoriesByType[type] = cat;
                    CategoryButtons[cat] = new List<Button>();
                }
                Plugin.GPhysObject customObj = ConvertCustomToGPhys(customFunc, name);
                Button butt = convertSpawnableToButton(customObj, cat);
                butt.isAddon = true;
            }

            Selection_Prefab.SetActive(false);
            Category_Prefab.SetActive(false);
            Button_Prefab.SetActive(false);
            #endregion
            #region addons
            AddonsPage = transform.FindBone("AddonsPage").gameObject;
            Addon_Prefab = AddonsPage.transform.FindBone("Button_Prefab").gameObject;

            Addon ConvertAddonInfoToAddon(Plugin.AddonInfo info)
            {
                GameObject button = Instantiate(Addon_Prefab, Addon_Prefab.transform.parent);
                button.SetActive(true);
                button.name = info.name + "_Button";
                var text = button.transform.FindBone("Text");
                if (text == null)
                {
                    Debug.LogWarning("ConvertAddonInfoToAddon: 'Text' child not found.");
                    return default;
                }
                var textComp = text.GetComponent<TextMeshProUGUI>();
                if (textComp == null)
                {
                    Debug.LogWarning("ConvertAddonInfoToAddon: Text component not found.");
                    return default;
                }
                textComp.text = info.name;

                Addon addon = new Addon
                {
                    name = info.name,
                    info = info,
                    button = button
                };
                return addon;
            }

            List<Plugin.AddonInfo> addonInfos = Plugin.Instance.availableAddons;
            for (int i = 0; i < addonInfos.Count; i++)
            {
                var info = addonInfos[i];
                Addon addon = ConvertAddonInfoToAddon(info);
                Addons.Add(addon);
            }
            Addon_Prefab.Destroy();
            #endregion
            #region music
            Music_Prefab = transform.FindBone("Music_Prefab").gameObject;
            void ConvertTrackInfoToButton(int index, string name)
            {
                GameObject buttonObj = Instantiate(Music_Prefab, Music_Prefab.transform.parent);
                buttonObj.SetActive(true);
                buttonObj.name = $"Track_{index}_Button";
                var text = buttonObj.transform.FindBone("text");
                if (text == null)
                {
                    Debug.LogWarning("ConvertTrackInfoToButton: 'text' child not found.");
                    return;
                }
                var textComp = text.GetComponent<TextMeshProUGUI>();
                if (textComp == null)
                {
                    Debug.LogWarning("ConvertTrackInfoToButton: Text component not found.");
                    return;
                }
                textComp.text = name;

                UnityEngine.UI.Button button = buttonObj.GetComponent<UnityEngine.UI.Button>();
                button.onClick.AddListener(() =>
                {
                    musicIndex = index;
                    transform.FindBone("SongControls").transform.FindBone("text").GetComponent<TextMeshProUGUI>().text = $"Selected Track: {name}";
                });
            }
            UnityEngine.UI.Button PlayButton = transform.FindBone("Play").GetComponent<UnityEngine.UI.Button>();
            PlayButton.onClick.AddListener(() =>
            {
                MusicPlayer.PlayMusic(musicIndex);
            });
            UnityEngine.UI.Button StopButton = transform.FindBone("Stop").GetComponent<UnityEngine.UI.Button>();
            StopButton.onClick.AddListener(() =>
            {
                MusicPlayer.StopMusic();
            });

            List<AudioClip> musicTracks = Plugin.Instance.MusicClips.ToList();
            for (int i = 0; i < musicTracks.Count; i++)
            {
                var track = musicTracks[i];
                ConvertTrackInfoToButton(i, track.name);
            }
            Music_Prefab.SetActive(false);
            #endregion
            #region utils
            utilbuttonprefab = transform.FindBone("UtilUIButtonPrefab").gameObject;
            utilcatprefab = transform.FindBone("UtilCatPrefab").gameObject;
            utilbuttonprefab.SetActive(false);
            foreach (var item in utils)
            {
                string categoryName = item.Key;
                Dictionary<string, Action> actions = item.Value;
                GameObject categoryObj = Instantiate(utilcatprefab, utilcatprefab.transform.parent);
                categoryObj.SetActive(true);
                categoryObj.name = categoryName + "_Category";
                TextMeshProUGUI catText = categoryObj.transform.FindBone("title").GetComponent<TextMeshProUGUI>();
                if (catText != null)
                    catText.text = categoryName;
                foreach (var actionItem in actions)
                {
                    string actionName = actionItem.Key;
                    Action action = actionItem.Value;
                    GameObject buttonObj = Instantiate(utilbuttonprefab, categoryObj.transform.FindBone("Buttons"));
                    buttonObj.SetActive(true);
                    buttonObj.name = actionName + "_Button";
                    TextMeshProUGUI btnText = buttonObj.transform.FindBone("buttontext").GetComponent<TextMeshProUGUI>();
                    if (btnText != null)
                        btnText.text = actionName;
                    UnityEngine.UI.Button btnComp = buttonObj.GetComponent<UnityEngine.UI.Button>();
                    if (btnComp != null)
                        btnComp.onClick.AddListener(() => action?.Invoke());
                }
            }
            utilcatprefab.SetActive(false);
            #endregion

            if (!XRSettings.isDeviceActive)
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = Camera.main;
                transform.parent = null;
                transform
                    .localPosition = new Vector3(0, 0, 0);
                transform.localRotation = Quaternion.identity;
                transform.localScale = new Vector3(1, 1, 1);
                canvas.transform.localRotation = Quaternion.identity;
                canvas.transform.localScale = new Vector3(1, 1, 1);
                canvas.transform.localPosition = new Vector3(0, 0, 0);
            }
            else
            {
                canvas.renderMode = RenderMode.WorldSpace;
                transform.parent = null;
                //transform.parent = GorillaTagger.Instance.offlineVRRig.leftHandTransform;
                //canvas.transform.localPosition = new Vector3(-0.5f, 0, 0.15f);
                //canvas.transform.localRotation = Quaternion.Euler(270, 180, 0);
                canvas.transform.localPosition = new Vector3(0, 0, 0);
                canvas.transform.localRotation = Quaternion.identity;
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
                transform.SetScale(new Vector3(1f, 1f, 1f));
                canvas.transform.SetScale(new Vector3(0.001084194f / 2, 0.001084194f / 2, 0.001084194f / 2));

                try
                {
                    InitXR();
                }
                catch
                {
                }
            }
            canvas.enabled = false;
            #region spawnlists
            SelectCategory(Selections[0].category);
        }

        public void SelectCategory(Category category)
        {
            Selection selection = Selections.Find(s => s.category.category == category.category);
            selection.highlight.enabled = true;

            for (int i = 0; i < Selections.Count; i++)
            {
                if (Selections[i].category.category != category.category)
                {
                    Selections[i].highlight.enabled = false;
                }
            }

            for (int i = 0; i < Categories.Count; i++)
            {
                if (Categories[i].category != category.category)
                {
                    Categories[i].category.SetActive(false);
                }
            }
            category.category.SetActive(true);
        }

        #endregion

        public void UpdatePageVisibility()
        {
            SpawnlistsPage.SetActive(currentPage == Page.Spawnlists);
            AddonsPage.SetActive(currentPage == Page.Addons);
            MusicPage.SetActive(currentPage == Page.Music);
            UtilPage.SetActive(currentPage == Page.Util);
            SettingsPage.SetActive(currentPage == Page.Settings);
        }

        private void InitXR()
        {
            if (xrReady)
                return;

            if (rightHand == null || canvas == null)
            {
                UnityEngine.Debug.LogError("[SpawnMenu] XR init failed: rightHand or canvas is null.");
                return;
            }

            GameObject handObj = rightHand.gameObject;
            if (handObj == null)
            {
                UnityEngine.Debug.LogError("[SpawnMenu] XR init failed: rightHand.gameObject is null.");
                return;
            }
            xrLine = handObj.GetComponent<LineRenderer>();
            if (xrLine == null)
                xrLine = handObj.AddComponent<LineRenderer>();

            xrLine.startWidth = 0.002f;
            xrLine.endWidth = 0.001f;
            xrLine.useWorldSpace = true;

            if (xrLine.sharedMaterial == null)
            {
                Shader shader = Shader.Find("GUI/Text Shader");
                if (shader == null)
                {
                    UnityEngine.Debug.LogError("[SpawnMenu] XR init failed: Shader 'GUI/Text Shader' not found.");
                    return;
                }
                xrLine.sharedMaterial = new Material(shader);
            }

            xrCaster = canvas.GetComponent<TrackedDeviceGraphicRaycaster>();
            if (xrCaster == null)
                xrCaster = canvas.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();

            if (xrCaster == null)
            {
                UnityEngine.Debug.LogError("[SpawnMenu] XR init failed: could not create TrackedDeviceGraphicRaycaster.");
                return;
            }
            xrEvent = UnityEngine.Object.FindObjectOfType<EventSystem>();
            if (xrEvent == null)
            {
                var esObj = new GameObject("GPhys_XREventSystem");
                xrEvent = esObj.AddComponent<EventSystem>();
            }

            if (xrEvent == null)
            {
                UnityEngine.Debug.LogError("[SpawnMenu] XR init failed: EventSystem is null.");
                return;
            }
            xrUIMod = xrEvent.GetComponent<XRUIInputModule>();
            if (xrUIMod == null)
                xrUIMod = xrEvent.gameObject.AddComponent<XRUIInputModule>();

            if (xrUIMod == null)
            {
                UnityEngine.Debug.LogError("[SpawnMenu] XR init failed: XRUIInputModule is null.");
                return;
            }
            xrUIMod.enableXRInput = false;
            xrUIMod.enabled = true;
            xrUIMod.ActivateModule();

            xrRay = handObj.GetComponent<XRRayInteractor>();
            if (xrRay == null)
                xrRay = handObj.AddComponent<XRRayInteractor>();
            xrRay.enabled = false;
            xrLine.enabled = false;
            xrCaster.enabled = false;

            xrReady = true;
        }

        private void UpdateXR()
        {
            if (!xrReady || !canvas.enabled)
                return;

            if (xrEvent == null) return;
            if (xrPtr == null)
                xrPtr = new PointerEventData(xrEvent);

            xrPtr.Reset();
            xrPtr.pointerId = -1001;
            xrPtr.button = PointerEventData.InputButton.Left;
            xrPtr.scrollDelta = Vector2.zero;
            xrPtr.position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f) - new Vector2(0.5f, 0.5f);

            xrHits.Clear();
            xrEvent.RaycastAll(xrPtr, xrHits);

            GameObject newHover = xrHits.Count > 0 ? xrHits[0].gameObject : null;

            if (newHover != xrHover)
            {
                if (xrHover != null)
                    ExecuteEvents.Execute(xrHover, xrPtr, ExecuteEvents.pointerExitHandler);

                if (newHover != null)
                    ExecuteEvents.Execute(newHover, xrPtr, ExecuteEvents.pointerEnterHandler);

                xrHover = newHover;
            }

            xrHoverScroll = null;
            if (xrHover != null)
                xrHoverScroll = xrHover.GetComponentInParent<ScrollRect>();

            bool hit = false;
            Vector3 hitPoint = Vector3.zero;
            if (xrRay != null)
            {
                if (xrRay.TryGetCurrent3DRaycastHit(out RaycastHit hit3D))
                {
                    hit = true;
                    hitPoint = hit3D.point;
                }
                else if (xrRay.TryGetCurrentUIRaycastResult(out RaycastResult uiHit))
                {
                    hit = true;
                    hitPoint = uiHit.worldPosition;
                }
                else
                {
                    hit = true;
                    hitPoint = xrRay.transform.position + (xrRay.transform.forward * 2f);
                }
            }

            if (xrLine != null)
            {
                if (xrHover != null)
                {
                    xrLine.enabled = true;
                    xrLine.positionCount = 2;
                    xrLine.SetPosition(0, Camera.main.transform.position);
                    xrLine.SetPosition(1, xrHover.transform.position);
                }
                else
                {
                    xrLine.enabled = false;
                }
            }

            if (!xrCaster.enabled) return;

            bool triggerDown = GetTriggerPressed();
            bool triggerPressedThisFrame = triggerDown && !xrTrigLast;
            bool triggerReleasedThisFrame = !triggerDown && xrTrigLast;
            bool primaryDown = ControllerInputPoller.instance.rightControllerSecondaryButton;
            bool primaryPressedThisFrame = primaryDown && !xrPrimLast;
            bool primaryReleasedThisFrame = !primaryDown && xrPrimLast;

            if (triggerPressedThisFrame && xrPtr != null)
            {
                GameObject pressTarget = FindPressTarget(xrHover);
                if (pressTarget != null)
                {
                    xrPtr.pressPosition = xrPtr.position;
                    xrPtr.pointerPressRaycast = xrPtr.pointerCurrentRaycast;
                    xrPtr.pointerPress = pressTarget;
                    xrPtr.rawPointerPress = xrHover;
                    xrPtr.eligibleForClick = true;
                    xrPtr.dragging = false;

                    ExecuteEvents.Execute(pressTarget, xrPtr, ExecuteEvents.pointerDownHandler);
                    //ExecuteEvents.Execute(pressTarget, xrPtr, ExecuteEvents.submitHandler);
                    //ExecuteEvents.Execute(pressTarget, xrPtr, ExecuteEvents.pointerClickHandler);
                }
                else if (xrHoverScroll != null)
                {
                    xrDragScroll = xrHoverScroll;
                    xrDrag = hit;
                    xrDragPt = hitPoint;
                    xrDragRot = rightHand.transform.rotation;
                    xrDragNorm = xrDragScroll.normalizedPosition;
                }
            }

            // if we press primary, and our target has a button and that button correlates to a spawnable, we should toggle the toolgun
            if (primaryPressedThisFrame && xrPtr != null)
            {
                Debug.Log("[SpawnMenu] Primary button pressed, checking for spawnable button.");
                GameObject pressTarget = FindPressTarget(xrHover);
                if (pressTarget != null)
                {
                    Debug.Log("[SpawnMenu] Found press target: " + pressTarget.name);
                    var button = pressTarget.GetComponentInParent<UnityEngine.UI.Button>() ?? pressTarget.GetComponent<UnityEngine.UI.Button>();
                    if (button != null)
                    {
                        Button btn = Buttons.Find(b => b.button == button.transform.parent.gameObject);
                        HEVSuit.Instance.SetHoldable(HEVSuit.Instance.allHoldables[0]);
                        ToolGun t = HEVSuit.Instance.allHoldables[0].GetComponent<ToolGun>();
                        t.currentMode = ToolGun.ToolGunMode.Spawning;
                        t.currentOTPrefabIndex = t.allSpawnableNames.IndexOf((btn.isAddon) ? $"[Custom] {btn.gphysObject.Info.NickName}" : btn.gphysObject.Info.NickName);
                    }
                }
            }

            Vector2 stick = GetScrollAxis();
            if (xrHoverScroll != null && stick.sqrMagnitude > 0.0001f)
            {
                var ped = xrPtr;
                ped.scrollDelta = new Vector2(stick.x, stick.y) * 20f;
                ExecuteEvents.ExecuteHierarchy(xrHoverScroll.gameObject, ped, ExecuteEvents.scrollHandler);
            }

            if (triggerDown && xrDrag && xrDragScroll != null)
            {
                Vector3 currentHit = hitPoint;

                Vector3 worldDelta = currentHit - xrDragPt;

                Quaternion rotDelta = rightHand.transform.rotation * Quaternion.Inverse(xrDragRot);
                Vector3 euler = rotDelta.eulerAngles;
                float rotX = Mathf.DeltaAngle(0f, euler.x);
                float rotY = Mathf.DeltaAngle(0f, euler.y);

                Vector2 scrollDelta = new Vector2(
                    worldDelta.x * 2.5f + rotY * 0.0025f,
                    worldDelta.y * 2.5f + rotX * 0.0025f
                );

                Vector2 np = xrDragScroll.normalizedPosition;
                if (xrDragScroll.horizontal) np.x = Mathf.Clamp01(xrDragNorm.x + scrollDelta.x);
                if (xrDragScroll.vertical) np.y = Mathf.Clamp01(xrDragNorm.y + scrollDelta.y);
                xrDragScroll.normalizedPosition = np;
            }

            if (triggerReleasedThisFrame)
            {
                if (xrPtr != null && xrPtr.pointerPress != null)
                {
                    ExecuteEvents.Execute(xrPtr.pointerPress, xrPtr, ExecuteEvents.pointerUpHandler);

                    if (xrPtr.eligibleForClick && xrHover == xrPtr.rawPointerPress)
                        ExecuteEvents.Execute(xrPtr.pointerPress, xrPtr, ExecuteEvents.pointerClickHandler);
                }
                xrPtr.pointerPress = null;
                xrPtr.rawPointerPress = null;
                xrPtr.eligibleForClick = false;
                xrPtr.dragging = false;

                xrDrag = false;
                xrDragScroll = null;
            }

            xrTrigLast = triggerDown;
            xrPrimLast = primaryDown;
        }

        private bool GetTriggerPressed()
        {
            return HEVSuit.Instance != null &&
                   HEVSuit.Instance.rightHEVHand != null &&
                   HEVSuit.Instance.rightHEVHand.manager != null &&
                   HEVSuit.Instance.rightHEVHand.manager.GetInput(
                       HEVSuit.HEVHand.HEVInput.HEVHandInputType.Trigger) > 0.5f;
        }

        private Vector2 GetScrollAxis()
        {
            return Plugin.GetJoystickAxis(false);
        }

        private GameObject FindPressTarget(GameObject hovered)
        {
            if (hovered == null) return null;

            var button = hovered.GetComponentInParent<UnityEngine.UI.Button>();
            if (button != null && button.interactable && button.gameObject.activeInHierarchy)
                return button.gameObject;

            var toggle = hovered.GetComponentInParent<Toggle>();
            if (toggle != null && toggle.interactable && toggle.gameObject.activeInHierarchy)
                return toggle.gameObject;

            var slider = hovered.GetComponentInParent<Slider>();
            if (slider != null && slider.interactable && slider.gameObject.activeInHierarchy)
                return slider.gameObject;

            var scrollbar = hovered.GetComponentInParent<Scrollbar>();
            if (scrollbar != null && scrollbar.interactable && scrollbar.gameObject.activeInHierarchy)
                return scrollbar.gameObject;

            return null;
        }

        private void SetXRInteractionActive(bool active)
        {
            if (!xrReady)
                return;

            if (active)
            {
                transform.position = GTPlayer.Instance.bodyCollider.transform.position + GTPlayer.Instance.bodyCollider.transform.forward * 1f + Vector3.up * 0.2f + Vector3.left * -0.15f;
                transform.rotation = Quaternion.LookRotation(GTPlayer.Instance.mainCamera.transform.position - transform.position, Vector3.up) * Quaternion.Euler(0, 180, 0);
            }

            if (active && (xrRay == null))
            {
                xrReady = false;
                InitXR();
            }

            if (xrRay != null) xrRay.enabled = active;
            if (xrLine != null) xrLine.enabled = active;
            if (xrCaster != null) xrCaster.enabled = active;

            if (!active)
            {
                xrHover = null;
                xrHoverScroll = null;
                xrDragScroll = null;
                xrDrag = false;
                xrTrigLast = false;
            }
        }

        public void Update()
        {
            if (TPC == null)
                TPC = GameObject.Find("Shoulder Camera");

            if (canvas == null)
                return;

            if (Plugin.Instance.menuEnabled && !canvas.enabled)
            {
                // check all buttons and if their icons are null and we have a reload function, call it to reload the icon
                // or if the icon isnt null but the texture is null, set the texture
                for (int i = 0; i < Buttons.Count; i++)
                {
                    Button btn = Buttons[i];
                    if (btn.gphysObject != null && btn.gphysObject.Icon == null && btn.gphysObject.ReloadIconFunc != null)
                    {
                        btn.gphysObject.ReloadIconFunc.Invoke((t) => { if (t != null) { btn.button.transform.Find("ButtonTexture").GetComponent<RawImage>().texture = t; } });
                    }
                    else if (btn.gphysObject != null && btn.gphysObject.Icon != null && btn.button.transform.Find("ButtonTexture").GetComponent<RawImage>().texture == null)
                    {
                        btn.button.transform.Find("ButtonTexture").GetComponent<RawImage>().texture = btn.gphysObject.Icon;
                    }
                }
            }

            if (!XRSettings.isDeviceActive)
            {
                Plugin.Instance.menuEnabled = Plugin.Instance.isMenuButtonPressed();
                if (Plugin.Instance.menuEnabled && !canvas.enabled)
                {
                    canvas.enabled = true;
                }
                else if (!Plugin.Instance.menuEnabled && canvas.enabled)
                {
                    canvas.enabled = false;
                }
            }
            else
            {
                bool shouldBeOpen = Plugin.Instance.menuEnabled;

                if (shouldBeOpen && !canvas.enabled)
                {
                    canvas.enabled = true;
                    if (!xrReady)
                        InitXR();
                    SetXRInteractionActive(true);
                }
                else if (!shouldBeOpen && canvas.enabled)
                {
                    canvas.enabled = false;
                    SetXRInteractionActive(false);
                }
            }
            if (XRSettings.isDeviceActive)
            {
                if (rightHand == null) return;
                UpdateXR();
            }
        }
    }
}