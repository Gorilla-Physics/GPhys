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
        internal static AudioClip hoverAudioClip => GSounds.Get("ui_hover");
        internal static AudioClip clickAudioClip => GSounds.Get("ui_click");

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
            internal SpawnMenuIcon icon;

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
            Settings,
            Maps,
            GameModes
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
        public GameObject MapsPage;

        public UnityEngine.UI.Button SpawnlistsTab;
        public UnityEngine.UI.Button AddonsTab;
        public UnityEngine.UI.Button MusicTab;
        public UnityEngine.UI.Button UtilTab;
        public UnityEngine.UI.Button SettingsTab;
        public UnityEngine.UI.Button MapsTab;
        private SpawnMenuMapPage mapBrowser;
        private SpawnMenuSettingsPage settingsPage;
        private SpawnMenuGameModePage gameModePage;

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
                            Log.Error($"Failed to kill player: {e.Message}");
                        }
                    }
                    else
                    {
                        Log.Warn("Cannot kill player: GTHealth.Instance is null");
                    }
                }
            },
            { "Test Campaign", () => MapManager.EnterMap(typeof(XenPart1)) },
            { "Tech Demo", () => MapManager.EnterMap(typeof(TechDemoRoom)) },
            { "Unload Map", MapManager.ExitMap },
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
            { "Fill Backpack Ammo", () => { HLVRHands.Ensure(); HLVRAmmo.FillAll(); } },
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
        "Ghost Players", new()
        {
            { "Spawn Ghost", GPhys.Types.Networking.GhostPlayers.AddGhost },
            { "Remove All Ghosts", GPhys.Types.Networking.GhostPlayers.RemoveAllGhosts }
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
                    Log.Info($"Global NPC thinking: {!GNPC.globalDisableThinking}");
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
                    Log.Info($"Total NPCs: {totalNPCs}, Alive: {aliveNPCs}");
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
            { "Dump RTX Lighting Info", () => { RtxLighting.LogDiagnostics(); } },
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
                    Log.Info($"Created Objects: {objCount}");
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
PluginLoader.Refresh(Plugin.Instance);
}
},
{ "Update Script Plugins", () => PluginLoader.UpdateScriptedPlugins() },
{
"Plugin Count",
() =>
{
int count = Plugin.Instance.customPlugins?.Count ?? 0;
Log.Info($"Loaded plugins: {count}");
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
        private List<Button> selectedCategoryButtons;
        private float nextIconRefresh;
        #endregion
        #region addons
        public List<Addon> Addons = new List<Addon>();

        // not Instance, asking for that before the menu exists would make an empty one.
        private static SpawnMenu live;
        private TMP_FontAsset promptFont;
        private Action<string, Plugin.CustomSpawnable> addCustomButton;
        private readonly Dictionary<string, (Button button, Category category, Plugin.CustomSpawnable source)> customButtons = new Dictionary<string, (Button, Category, Plugin.CustomSpawnable)>();
        private readonly List<GameObject> luaAddonButtons = new List<GameObject>();
        private bool customButtonsStale, luaAddonsStale;

        internal static void RefreshCustomSpawnables()
        {
            if (live) live.customButtonsStale = true;
        }

        internal static void RefreshLuaAddons()
        {
            if (live) live.luaAddonsStale = true;
        }

        // addons come and go while the menu is up.
        private void RefreshAddonButtons()
        {
            if (customButtonsStale)
            {
                customButtonsStale = false;
                var wanted = Plugin.Instance.customSpawnables;
                foreach (string name in customButtons.Keys.ToArray())
                {
                    var had = customButtons[name];
                    if (wanted.TryGetValue(name, out var now) && ReferenceEquals(now, had.source)) continue;
                    Buttons.RemoveAll(b => b.button == had.button.button);
                    CategoryButtons[had.category].RemoveAll(b => b.button == had.button.button);
                    if (had.button.button) Destroy(had.button.button);
                    customButtons.Remove(name);
                }
                foreach (var pair in wanted.ToArray())
                    if (!customButtons.ContainsKey(pair.Key)) addCustomButton(pair.Key, pair.Value);
            }
            if (luaAddonsStale)
            {
                luaAddonsStale = false;
                foreach (var button in luaAddonButtons) Destroy(button);
                luaAddonButtons.Clear();
                foreach (var addon in Lua.GLua.Addons.ToArray())
                    if (addon.Path != null)
                        AddLuaButton(addon.Path, addon.WaitingForAnswer ? $"{addon.PluginName} (needs your OK)" : addon.PluginName, true, addon.Failed);
                foreach (string key in Lua.GLuaAddon.Disabled)
                {
                    string path = Path.Combine(PluginLoader.AddonFolder, key.Replace('/', Path.DirectorySeparatorChar));
                    if (Lua.GLua.IsAddon(path))
                        AddLuaButton(path, new Lua.GLuaAddon(path).PluginName, false, false);
                }
            }
        }

        private void AddLuaButton(string path, string name, bool on, bool broken)
        {
            GameObject button = Instantiate(Addon_Prefab, Addon_Prefab.transform.parent);
            button.SetActive(true);
            button.name = name + "_Button";
            luaAddonButtons.Add(button);
            button.transform.FindBone("Text").GetComponent<TextMeshProUGUI>().text = on ? broken ? $"{name} (broken)" : name : $"{name} (off)";
            var face = button.transform.FindBone("Inline").GetComponent<Image>();
            face.color = !on ? new Color(.25f, .25f, .25f, .8f) : broken ? new Color(.8f, .15f, .1f, .8f) : new Color(.15f, .6f, .2f, .8f);
            var click = button.AddComponent<UnityEngine.UI.Button>();
            click.targetGraphic = face;
            click.onClick.AddListener(() =>
            {
                if (clickAudioClip) clickAudioClip.PlayClip2D(1f);
                PluginLoader.SetLuaAddonEnabled(path, !on, Plugin.Instance);
            });
        }
        #endregion

        public XRController rightHand;

        private const int XRPointerId = -1001;
        private const float XRMaxDistance = 10f;
        private const float XRLaserIdleLength = 1f;
        private const float XRDragThreshold = 20f;

        private LineRenderer xrLine;
        private XRUIInputModule xrUIMod;
        private EventSystem xrEvent;
        private bool xrReady = false;
        private PointerEventData xrPtr;
        private Camera xrPointerCam;
        private HandPointerRaycaster xrModule;
        private readonly List<Canvas> xrCanvases = new List<Canvas>();
        private GameObject xrHover;
        private ScrollRect xrHoverScroll;
        private bool xrTrigLast;
        private bool xrPrimLast;
        private bool xrPressed;
        private bool xrPressOnCanvas;
        private Vector2 xrPressCanvasPoint;

        private class HandPointerRaycaster : BaseRaycaster
        {
            public Camera pointerCamera;
            public override Camera eventCamera => pointerCamera;
            public override void Raycast(PointerEventData eventData, List<RaycastResult> resultAppendList) { }
        }

        // 444 line Start(). thats a novella. GRRRR why did i do this to myself AAAAA ok im calm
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
                Log.Error("[SpawnMenu] One or more tab buttons are missing. Please check the hierarchy.");
                return;
            }

            SpawnlistsTab.onClick.AddListener(() => { currentPage = Page.Spawnlists; UpdatePageVisibility(); });
            AddonsTab.onClick.AddListener(() => { currentPage = Page.Addons; UpdatePageVisibility(); });
            MusicTab.onClick.AddListener(() => { currentPage = Page.Music; UpdatePageVisibility(); });
            UtilTab.onClick.AddListener(() => { currentPage = Page.Util; UpdatePageVisibility(); });
            mapBrowser = new SpawnMenuMapPage(transform, MapManager.IsAvailable,
                map => { if (MapManager.TryOpenMap(map)) CloseForMapTransition(); },
                () => { MapManager.ExitMap(); CloseForMapTransition(); });
            MapsPage = mapBrowser.Page;
            MapsTab = mapBrowser.Tab;
            SpawnMenuMapPage.SetTabIcon(MapsTab,
                Plugin.Instance.LoadAsset<Texture2D>("Assets/BundledAssets/GPhys/Icons/spawn/materials/icon16/map.png"));
            MapsTab.onClick.AddListener(() => { currentPage = Page.Maps; UpdatePageVisibility(); });
            string configPath = Path.Combine(Paths.ConfigPath, "Steve.GPhys.cfg");
            settingsPage = new SpawnMenuSettingsPage(transform,
                () => Plugin.Instance.configParser ??= new CFGParser(configPath),
                () => Plugin.Instance.configParser = new CFGParser(configPath),
                () => Plugin.Instance.Config.Reload());
            settingsPage.AddDropdown("Graphics", "RTX Mode", "Shader and lighting quality. Applies immediately.",
                new[] { "Original UberShader", "Realtime UberShader", "RTX - Dawn", "RTX - Day", "RTX - Noon" },
                () => RtxLighting.rtx_mode.GetInt(),
                index => RtxLighting.rtx_mode.SetValue(index.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            SettingsPage = settingsPage.Page;
            SettingsTab = settingsPage.Tab;
            SpawnMenuMapPage.SetTabIcon(SettingsTab,
                Plugin.Instance.LoadAsset<Texture2D>("Assets/BundledAssets/GPhys/Icons/spawn/materials/icon16/page_gear.png"));
            SettingsTab.onClick.AddListener(() => { currentPage = Page.Settings; UpdatePageVisibility(); });
            if (GameModes.GameModeManager.Instance is { } modes)
            {
                gameModePage = new SpawnMenuGameModePage(transform, modes.Modes,
                    icon => Plugin.Instance.LoadAsset<Texture2D>("Assets/BundledAssets/GPhys/Icons/spawn/materials/icon16/" + icon + ".png"),
                    entry => modes.Select(entry.Mode), () => modes.Selected,
                    modes.HostMatch, modes.JoinMatch, () => modes.Leave(true),
                    () => modes.CanHost && modes.CanStart, () => modes.CanJoin && modes.CanStart, () => modes.MenuStatus);
                gameModePage.Tab.onClick.AddListener(() => { currentPage = Page.GameModes; UpdatePageVisibility(); });
            }

            #region spawnlists
            Selection_Prefab = transform.FindBone("Selection_Prefab").gameObject;
            Category_Prefab = transform.FindBone("Category_Prefab").gameObject;
            Button_Prefab = Category_Prefab.transform.FindBone("Button_Prefab").gameObject;
            List<Plugin.GPhysObject> gphysObjs = Plugin.Instance.allPrefabs;

            Plugin.GPhysObject ConvertCustomToGPhys(Func<Vector3, Quaternion, GameObject> custom, string name, Texture2D icon = null)
            {
                Plugin.GPhysObject ob = new Plugin.GPhysObject
                {
                    Info = new Plugin.GPhysObject.Data
                    {
                        NickName = name,
                        ObjectType = "Custom",
                    },
                    SpawnAction = (position, rotation) => custom(position, rotation)
                };
                if (icon != null)
                {
                    ob.Icon = icon;
                }
                return ob;
            }

            Button convertSpawnableToButton(Plugin.GPhysObject objec, Category category)
            {
                if (objec == null || objec.Info == null || category.category == null)
                {
                    Log.Warn("convertSpawnableToButton: objec, objec.Info, or category.category is null.");
                    return default;
                }

                if (Button_Prefab == null)
                {
                    Log.Warn("convertSpawnableToButton: Button_Prefab is null.");
                    return default;
                }

                GameObject button = Instantiate(Button_Prefab, category.category.transform);
                if (button == null)
                {
                    Log.Warn("convertSpawnableToButton: Instantiated button is null.");
                    return default;
                }

                button.SetActive(true);
                button.name = objec.Info.NickName + "_Button";

                var text = button.transform.FindBone("Text");
                if (text == null)
                {
                    Log.Warn("convertSpawnableToButton: 'Text' child not found.");
                    return default;
                }
                var textComp = text.GetComponent<TextMeshProUGUI>();
                if (textComp == null)
                {
                    Log.Warn("convertSpawnableToButton: Text component not found.");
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
                        Log.Warn($"No spawn action available for {objec.Info.NickName}");
                    }
                    AudioClip spawnSound = SpawnMenu.clickAudioClip;
                    if (spawnSound != null)
                    {
                        spawnSound.PlayClip2D(1f);
                    }
                };
                btn.gphysObject = objec;
                var buttonTexture = button.transform.Find("ButtonTexture");
                if (buttonTexture == null)
                {
                    Log.Warn("convertSpawnableToButton: 'ButtonTexture' child not found.");
                    return default;
                }
                var outlineTexture = button.transform.Find("Outline").GetComponent<Image>();
                if (outlineTexture == null)
                {
                    Log.Warn("convertSpawnableToButton: 'Outline' child not found.");
                    return default;
                }
                outlineTexture.raycastTarget = false;

                var uiButton = buttonTexture.GetComponent<UnityEngine.UI.Button>();
                if (uiButton == null)
                {
                    Log.Warn("convertSpawnableToButton: UnityEngine.UI.Button component not found.");
                    return default;
                }
                uiButton.onClick.AddListener(() => btn.onClick?.Invoke());

                var buttonImage = buttonTexture.GetComponent<RawImage>();
                if (buttonImage == null)
                    Log.Warn("convertSpawnableToButton: RawImage component not found.");
                else
                    btn.icon = new SpawnMenuIcon(objec, buttonImage);

                var hoverHandler = uiButton.gameObject.AddComponent<ButtonHoverHandler>();
                hoverHandler.onHoverEnter = () =>
                {
                    AudioClip hoverSound = SpawnMenu.hoverAudioClip;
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
                select.SetActive(true);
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

            addCustomButton = (name, customFunc) =>
            {
                string type = "Custom";
                if (!categoriesByType.TryGetValue(type, out Category cat))
                {
                    Texture2D icon = PrecacheAsset<Texture2D>("package");
                    cat = createCategory(type, icon);
                    categoriesByType[type] = cat;
                    CategoryButtons[cat] = new List<Button>();
                }
                Plugin.GPhysObject customObj = ConvertCustomToGPhys(customFunc.spawnFunction, name);
                if (customFunc.icon != null)
                {
                    customObj.Icon = customFunc.icon;
                }
                Button butt = convertSpawnableToButton(customObj, cat);
                butt.isAddon = true;
                customButtons[name] = (butt, cat, customFunc);
            };
            live = this;
            customButtonsStale = luaAddonsStale = true;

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
                    Log.Warn("ConvertAddonInfoToAddon: 'Text' child not found.");
                    return default;
                }
                var textComp = text.GetComponent<TextMeshProUGUI>();
                if (textComp == null)
                {
                    Log.Warn("ConvertAddonInfoToAddon: Text component not found.");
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
            // kept around, lua addons get their buttons later.
            Addon_Prefab.SetActive(false);
            RefreshAddonButtons();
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
                    Log.Warn("ConvertTrackInfoToButton: 'text' child not found.");
                    return;
                }
                var textComp = text.GetComponent<TextMeshProUGUI>();
                if (textComp == null)
                {
                    Log.Warn("ConvertTrackInfoToButton: Text component not found.");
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
                catch (System.Exception swallowed)
                {
                    Log.Chatty($"SpawnMenu.Start shrugged off {swallowed.GetType().Name}: {swallowed.Message}");
                }
            }
            canvas.enabled = false;
            UpdatePageVisibility();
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
            CategoryButtons.TryGetValue(category, out selectedCategoryButtons);
            if (canvas != null && canvas.enabled && currentPage == Page.Spawnlists)
                RefreshSpawnIcons();
        }

        #endregion

        public void UpdatePageVisibility()
        {
            SpawnlistsPage.SetActive(currentPage == Page.Spawnlists);
            AddonsPage.SetActive(currentPage == Page.Addons);
            MusicPage.SetActive(currentPage == Page.Music);
            UtilPage.SetActive(currentPage == Page.Util);
            settingsPage?.SetVisible(currentPage == Page.Settings);
            mapBrowser?.SetVisible(currentPage == Page.Maps);
            gameModePage?.SetVisible(currentPage == Page.GameModes);
            if (currentPage == Page.Maps) RefreshMaps();

            if (canvas != null && canvas.enabled && currentPage == Page.Spawnlists)
                RefreshSpawnIcons();
        }

        private void RefreshSpawnIcons()
        {
            nextIconRefresh = Time.unscaledTime + 1f;
            if (selectedCategoryButtons == null) return;
            foreach (var button in selectedCategoryButtons)
                button.icon?.Refresh();
        }

        private void RefreshMaps()
        {
            var manager = MapManager.Instance;
            mapBrowser?.Refresh(MapManager.Maps, MapManager.CatalogVersion, manager.CurrentMap, manager.CanChangeMap);
        }

        private void CloseForMapTransition()
        {
            Plugin.Instance.menuEnabled = false;
            canvas.enabled = false;
            if (XRSettings.isDeviceActive) SetXRInteractionActive(false);
        }

        private void OnDestroy() => mapBrowser?.Dispose();

        private void InitXR()
        {
            if (xrReady)
                return;

            if (canvas == null)
            {
                Log.Error("[SpawnMenu] XR init failed: canvas is null.");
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
                Log.Error("[SpawnMenu] XR init failed: EventSystem is null.");
                return;
            }
            xrUIMod = xrEvent.GetComponent<XRUIInputModule>();
            if (xrUIMod == null)
                xrUIMod = xrEvent.gameObject.AddComponent<XRUIInputModule>();

            if (xrUIMod == null)
            {
                Log.Error("[SpawnMenu] XR init failed: XRUIInputModule is null.");
                return;
            }
            xrUIMod.enableXRInput = false;
            xrUIMod.enableMouseInput = false;
            xrUIMod.enableTouchInput = false;
            xrUIMod.enabled = true;
            xrUIMod.ActivateModule();

            if (xrPointerCam == null)
            {
                var pointerObj = new GameObject("GPhys_SpawnMenuPointer");
                pointerObj.transform.SetParent(transform, false);

                xrPointerCam = pointerObj.AddComponent<Camera>();
                xrPointerCam.enabled = false;
                xrPointerCam.stereoTargetEye = StereoTargetEyeMask.None;
                xrPointerCam.cullingMask = 0;
                xrPointerCam.clearFlags = CameraClearFlags.Nothing;
                xrPointerCam.nearClipPlane = 0.01f;
                xrPointerCam.farClipPlane = XRMaxDistance;
                xrPointerCam.fieldOfView = 60f;

                xrModule = pointerObj.AddComponent<HandPointerRaycaster>();
                xrModule.pointerCamera = xrPointerCam;

                xrLine = pointerObj.AddComponent<LineRenderer>();
                xrLine.startWidth = 0.004f;
                xrLine.endWidth = 0.002f;
                xrLine.useWorldSpace = true;
                xrLine.positionCount = 2;
                xrLine.numCapVertices = 2;
                xrLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                xrLine.receiveShadows = false;
                Shader shader = Shader.Find("GUI/Text Shader") ?? Shader.Find("Sprites/Default");
                if (shader != null)
                    xrLine.sharedMaterial = new Material(shader);
                else
                    Log.Warn("[SpawnMenu] No shader found for the VR pointer laser.");
                xrLine.enabled = false;
            }

            xrReady = true;
        }

        private Transform GetAimTransform()
        {
            var player = GTPlayer.Instance;
            if (player != null && player.RightHand.controllerTransform != null)
                return player.RightHand.controllerTransform;

            if (rightHand == null)
            {
                XRController[] controllers = GameObject.FindObjectsOfType<XRController>();
                rightHand = controllers.FirstOrDefault(c => c.controllerNode == XRNode.RightHand);
            }
            return rightHand != null ? rightHand.transform : null;
        }

        private bool RaycastHand(Ray ray, Vector2 pointerScreen, out RaycastResult best)
        {
            best = default;
            bool found = false;
            int bestOrder = 0, bestDepth = 0;
            float bestDistance = 0f;

            canvas.GetComponentsInChildren(false, xrCanvases);
            foreach (Canvas c in xrCanvases)
            {
                if (c == null || !c.isActiveAndEnabled) continue;
                int order = EffectiveSortingOrder(c);

                IList<Graphic> graphics = GraphicRegistry.GetGraphicsForCanvas(c);
                for (int i = 0; i < graphics.Count; i++)
                {
                    Graphic g = graphics[i];
                    if (g == null || !g.raycastTarget || g.depth == -1 || g.canvasRenderer.cull) continue;

                    RectTransform rt = g.rectTransform;
                    Vector3 normal = rt.forward;
                    float facing = Vector3.Dot(ray.direction, normal);
                    if (facing <= 1e-4f) continue;

                    float distance = Vector3.Dot(rt.position - ray.origin, normal) / facing;
                    if (distance < 0f || distance > XRMaxDistance) continue;

                    Vector3 point = ray.GetPoint(distance);
                    if (!rt.rect.Contains(rt.InverseTransformPoint(point))) continue;
                    if (!g.Raycast(pointerScreen, xrPointerCam)) continue;

                    bool better = !found
                        || order > bestOrder
                        || (order == bestOrder && g.depth > bestDepth)
                        || (order == bestOrder && g.depth == bestDepth && distance < bestDistance);
                    if (!better) continue;

                    found = true;
                    bestOrder = order;
                    bestDepth = g.depth;
                    bestDistance = distance;
                    best = new RaycastResult
                    {
                        gameObject = g.gameObject,
                        module = xrModule,
                        distance = distance,
                        worldPosition = point,
                        worldNormal = -normal,
                        screenPosition = pointerScreen,
                        displayIndex = 0,
                        index = 0,
                        depth = g.depth,
                        sortingLayer = c.sortingLayerID,
                        sortingOrder = order,
                    };
                }
            }
            return found;
        }

        private static int EffectiveSortingOrder(Canvas c)
        {
            while (c != null && !c.isRootCanvas && !c.overrideSorting)
                c = c.transform.parent != null ? c.transform.parent.GetComponentInParent<Canvas>() : null;
            return c != null ? c.sortingOrder : 0;
        }

        private bool TryGetCanvasPoint(Ray ray, out Vector2 point)
        {
            Transform t = canvas.transform;
            var plane = new Plane(t.forward, t.position);
            if (plane.Raycast(ray, out float enter) && enter <= XRMaxDistance)
            {
                point = t.InverseTransformPoint(ray.GetPoint(enter));
                return true;
            }
            point = default;
            return false;
        }

        private void SetXRHover(GameObject newHover)
        {
            if (newHover == xrHover)
                return;

            Transform common = null;
            if (xrHover != null && newHover != null)
            {
                for (Transform t = newHover.transform; t != null && common == null; t = t.parent)
                    if (xrHover.transform.IsChildOf(t)) common = t;
            }
            Transform stop = common != null ? common : canvas.transform.parent;

            xrPtr.pointerEnter = newHover;
            if (xrHover != null)
            {
                for (Transform t = xrHover.transform; t != null && t != stop; t = t.parent)
                {
                    ExecuteEvents.Execute(t.gameObject, xrPtr, ExecuteEvents.pointerExitHandler);
                    xrPtr.hovered.Remove(t.gameObject);
                }
            }
            if (newHover != null)
            {
                for (Transform t = newHover.transform; t != null && t != stop; t = t.parent)
                {
                    ExecuteEvents.Execute(t.gameObject, xrPtr, ExecuteEvents.pointerEnterHandler);
                    if (!xrPtr.hovered.Contains(t.gameObject)) xrPtr.hovered.Add(t.gameObject);
                }
            }
            xrHover = newHover;
        }

        private void ReleaseXRPress(bool allowClick)
        {
            if (xrPtr == null || !xrPressed)
                return;

            if (xrPtr.pointerPress != null)
                ExecuteEvents.Execute(xrPtr.pointerPress, xrPtr, ExecuteEvents.pointerUpHandler);

            GameObject clickHandler = xrHover != null ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(xrHover) : null;
            if (allowClick && xrPtr.pointerPress != null && xrPtr.pointerPress == clickHandler && xrPtr.eligibleForClick)
            {
                ExecuteEvents.Execute(xrPtr.pointerPress, xrPtr, ExecuteEvents.pointerClickHandler);
            }
            else if (allowClick && xrPtr.pointerDrag != null && xrPtr.dragging && xrHover != null)
            {
                ExecuteEvents.ExecuteHierarchy(xrHover, xrPtr, ExecuteEvents.dropHandler);
            }

            if (xrPtr.pointerDrag != null && xrPtr.dragging)
                ExecuteEvents.Execute(xrPtr.pointerDrag, xrPtr, ExecuteEvents.endDragHandler);

            xrPtr.eligibleForClick = false;
            xrPtr.pointerPress = null;
            xrPtr.rawPointerPress = null;
            xrPtr.pointerDrag = null;
            xrPtr.dragging = false;
            xrPressed = false;
        }

        private void UpdateXR()
        {
            if (!xrReady || !canvas.enabled || xrEvent == null || xrPointerCam == null)
                return;

            Transform aim = GetAimTransform();
            if (aim == null)
            {
                ReleaseXRPress(false);
                if (xrPtr != null) SetXRHover(null);
                if (xrLine != null) xrLine.enabled = false;
                return;
            }

            if (xrPtr == null)
                xrPtr = new PointerEventData(xrEvent);

            var ray = new Ray(aim.position, aim.forward);
            xrPointerCam.transform.SetPositionAndRotation(ray.origin, Quaternion.LookRotation(ray.direction, aim.up));
            var pointerScreen = new Vector2(xrPointerCam.pixelWidth * 0.5f, xrPointerCam.pixelHeight * 0.5f);

            xrPtr.Reset();
            xrPtr.pointerId = XRPointerId;
            xrPtr.button = PointerEventData.InputButton.Left;
            xrPtr.position = pointerScreen;
            xrPtr.delta = Vector2.zero;
            xrPtr.scrollDelta = Vector2.zero;

            bool hasHit = RaycastHand(ray, pointerScreen, out RaycastResult hit);
            xrPtr.pointerCurrentRaycast = hit;
            SetXRHover(hasHit ? hit.gameObject : null);

            xrHoverScroll = xrHover != null ? xrHover.GetComponentInParent<ScrollRect>() : null;

            if (xrLine != null)
            {
                xrLine.enabled = true;
                xrLine.SetPosition(0, ray.origin);
                xrLine.SetPosition(1, hasHit ? hit.worldPosition : ray.GetPoint(XRLaserIdleLength));
                Color laser = hasHit ? new Color(1f, 0.6f, 0.1f, 1f) : new Color(1f, 1f, 1f, 0.35f);
                xrLine.startColor = laser;
                xrLine.endColor = laser;
            }

            bool triggerDown = GetTriggerPressed();
            bool triggerPressedThisFrame = triggerDown && !xrTrigLast;
            bool triggerReleasedThisFrame = !triggerDown && xrTrigLast;
            bool primaryDown = ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerSecondaryButton;
            bool primaryPressedThisFrame = primaryDown && !xrPrimLast;

            if (triggerPressedThisFrame)
            {
                xrPressed = true;
                xrPtr.eligibleForClick = true;
                xrPtr.dragging = false;
                xrPtr.useDragThreshold = true;
                xrPtr.pressPosition = pointerScreen;
                xrPtr.pointerPressRaycast = hit;
                xrPtr.clickTime = Time.unscaledTime;
                xrPressOnCanvas = TryGetCanvasPoint(ray, out xrPressCanvasPoint);

                GameObject selectHandler = xrHover != null ? ExecuteEvents.GetEventHandler<ISelectHandler>(xrHover) : null;
                if (selectHandler != xrEvent.currentSelectedGameObject)
                    xrEvent.SetSelectedGameObject(null, xrPtr);

                GameObject pressTarget = null;
                if (xrHover != null)
                {
                    pressTarget = ExecuteEvents.ExecuteHierarchy(xrHover, xrPtr, ExecuteEvents.pointerDownHandler);
                    if (pressTarget == null)
                        pressTarget = ExecuteEvents.GetEventHandler<IPointerClickHandler>(xrHover);
                }
                xrPtr.pointerPress = pressTarget;
                xrPtr.rawPointerPress = xrHover;

                xrPtr.pointerDrag = xrHover != null ? ExecuteEvents.GetEventHandler<IDragHandler>(xrHover) : null;
                if (xrPtr.pointerDrag != null)
                    ExecuteEvents.Execute(xrPtr.pointerDrag, xrPtr, ExecuteEvents.initializePotentialDrag);
            }

            if (triggerDown && xrPressed && xrPtr.pointerDrag != null)
            {
                if (!xrPtr.dragging)
                {
                    bool moved = xrPressOnCanvas && TryGetCanvasPoint(ray, out Vector2 now)
                        && (now - xrPressCanvasPoint).sqrMagnitude >= XRDragThreshold * XRDragThreshold;
                    if (!xrPtr.useDragThreshold || moved)
                    {
                        ExecuteEvents.Execute(xrPtr.pointerDrag, xrPtr, ExecuteEvents.beginDragHandler);
                        xrPtr.dragging = true;
                    }
                }

                if (xrPtr.dragging)
                {
                    if (xrPtr.pointerPress != null && xrPtr.pointerPress != xrPtr.pointerDrag)
                    {
                        ExecuteEvents.Execute(xrPtr.pointerPress, xrPtr, ExecuteEvents.pointerUpHandler);
                        xrPtr.eligibleForClick = false;
                        xrPtr.pointerPress = null;
                        xrPtr.rawPointerPress = null;
                    }
                    ExecuteEvents.Execute(xrPtr.pointerDrag, xrPtr, ExecuteEvents.dragHandler);
                }
            }

            if (primaryPressedThisFrame)
            {
                GameObject pressTarget = FindPressTarget(xrHover);
                var button = pressTarget != null ? pressTarget.GetComponentInParent<UnityEngine.UI.Button>() : null;
                int btnIndex = button != null && button.transform.parent != null
                    ? Buttons.FindIndex(b => b.button == button.transform.parent.gameObject)
                    : -1;
                if (btnIndex >= 0 && HEVSuit.Instance != null && HEVSuit.Instance.allHoldables != null && HEVSuit.Instance.allHoldables.Length > 0 && HEVSuit.Instance.allHoldables[0])
                {
                    HEVSuit.Instance.SetHoldable(HEVSuit.Instance.allHoldables[0]);
                    Button btn = Buttons[btnIndex];
                    ToolGun t = HEVSuit.Instance.allHoldables[0].GetComponent<ToolGun>();
                    t.currentMode = ToolGun.ToolGunMode.Spawning;
                    t.currentOTPrefabIndex = t.allSpawnableNames.IndexOf((btn.isAddon) ? $"[Custom] {btn.gphysObject.Info.NickName}" : btn.gphysObject.Info.NickName);
                }
            }

            Vector2 stick = GetScrollAxis();
            if (xrHoverScroll != null && !xrPtr.dragging && stick.sqrMagnitude > 0.0001f)
            {
                xrPtr.scrollDelta = stick * 20f;
                ExecuteEvents.ExecuteHierarchy(xrHoverScroll.gameObject, xrPtr, ExecuteEvents.scrollHandler);
            }

            if (triggerReleasedThisFrame)
                ReleaseXRPress(true);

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

            var selectable = hovered.GetComponentInParent<Selectable>();
            if (selectable != null && selectable.interactable && selectable.gameObject.activeInHierarchy)
                return selectable.gameObject;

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

            if (xrLine != null) xrLine.enabled = active;

            if (active)
            {
                xrTrigLast = GetTriggerPressed();
                xrPrimLast = ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerSecondaryButton;
            }
            else
            {
                ReleaseXRPress(false);
                if (xrPtr != null) SetXRHover(null);
                xrHover = null;
                xrHoverScroll = null;
                xrTrigLast = false;
                xrPrimLast = false;
            }
        }

        public void Update()
        {
            if (TPC == null)
                TPC = GameObject.Find("Shoulder Camera");

            if (canvas == null)
                return;

            RefreshAddonButtons();
            Lua.GLuaPermission.MenuReady = true;
            if (XRSettings.isDeviceActive && Lua.GLuaPermission.TakeAnnouncement()) Plugin.Instance.menuEnabled = true;
            bool wasOpen = canvas.enabled;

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
            Lua.GLuaPermission.Tick(canvas, promptFont ??= SpawnlistsTab.GetComponentInChildren<TextMeshProUGUI>(true)?.font);
            if (canvas.enabled) Plugin.Instance.CheckSpawnIconVersion();
            if (canvas.enabled && currentPage == Page.Spawnlists && (!wasOpen || Time.unscaledTime >= nextIconRefresh))
                RefreshSpawnIcons();
            if (canvas.enabled && currentPage == Page.Maps)
                RefreshMaps();
            if (canvas.enabled && currentPage == Page.GameModes)
                gameModePage?.Refresh();

            if (XRSettings.isDeviceActive)
                UpdateXR();
        }
    }
}
