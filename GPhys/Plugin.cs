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
using BepInEx.Configuration;
using GorillaLocomotion;
using GorillaLocomotion.Swimming;
using GorillaNetworking;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Lua;
using GPhys.Types.Achievements;
using GPhys.Types.Blobulator;
using GPhys.Types.Maps;
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Networking;
using GPhys.Types.Objects;
using GPhys.Types.Patches;
using GPhys.Types.PSVR2;
using HarmonyLib;
using Newtonsoft.Json;
using Photon.Pun;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.XR;
using Valve.VR;
using Color = UnityEngine.Color;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using OpenVR = Valve.VR.OpenVR;

namespace GPhys
{
    /// <summary>
    /// BEWARE!!! The source code is perhaps more horrifying than the mod itself!
    /// </summary>
    [BepInPlugin(PluginInfo.GUID, PluginInfo.Name, PluginInfo.Version)]
    public partial class Plugin : BaseUnityPlugin
    {
        // Singleton<T> lives like two folders away and the main class of the entire mod just rolls its own. (bepinex makes this one, we're allowed) (still funny)
        public static Plugin Instance { get; private set; }

        #region Fields

        #region Assets

        public AssetBundle AssetBundle { get; private set; }

        public List<GPhysWaterVolume> allWaterVolumes { get; private set; } =
            new List<GPhysWaterVolume>();

        public Texture2D GPhysIconWithBG;
        public bool didGameFinallyInit = false;

        public bool isInPSVR2 = false;
        public Camera guiCamera;

        #endregion Assets

        #region Campaign Assets & Prefabs

        public AssetBundle ScenesBundle { get; private set; } = null;
        public AssetBundle ImpressionBundle { get; private set; } = null;
        public AssetBundle MonsterBundle { get; private set; } = null;
        public AssetBundle MonsterScenesBundle { get; private set; } = null;
        public string[] scenePaths;
        public string[] impressionScenePaths;

        #endregion Campaign Assets & Prefabs

        #region Varibles & Enums

        public enum ObjectType
        {
            PhysicObject,
            PhysGun,
        }

        public enum HealthType
        {
            NeverShowHealth,
            OnlyShowHealthOnHarm,
            OnlyShowHealthWhenRequested,
            ShowHealthOnHarmAndRequest,
            AlwaysShowHealth,
        }

        public Version currentVersion => new Version(PluginInfo.Version);
        public static bool isDeveloper;
        public static bool playerOnSteam;
        public bool didAcceptTOS = false;
        public static ABUtilsServer_Memory.AssetBundleInfo currentBundleInfo;
        public CFGParser configParser;
        public bool finishLoad = false;

        public string[] steamParameters;

        #endregion Varibles & Enums

        #region Tests

        public bool onGUITest = true;

        #endregion Tests

        #region Addons

        public List<IGPhysPlugin> customPlugins = new List<IGPhysPlugin>();

        #endregion Addons

        #endregion Fields
        #region Config Values

        public static ConfigEntry<bool> HavePropKey { get; private set; }
        public static ConfigEntry<HealthType> HealthDisplayType { get; private set; }        // which health bar you want

        //public static ConfigEntry<bool> CityScannerTakePhoto { get; private set; }         // If enabled, when the city scanner takes a photo, it will actually save it to the player's CityScanner folder in the bepinex folder.
        public static ConfigEntry<string> CityScannerWebhook { get; private set; }           // give it a discord webhook and city scanners post their photos of you to it. valve did not do this. old behaviour, i wanted it kept in

        // public static ConfigEntry<RocketDirType> RocketLauncherDirType { get; private set; } // If the rocket launcher should follow the rotation of the head or the hand
        public static ConfigEntry<bool> ShouldUseCaptions { get; private set; }              // pretty obvious, innit
        public static ConfigEntry<bool> ToolgunVoiceCommands { get; private set; }           // yell at the toolgun and it listens
        public static ConfigEntry<bool> VehicleHeadRotation { get; private set; }            // turn it off and your head stops spinning along with the car
        public static ConfigEntry<bool> AngryAntlions { get; private set; }

        public static ConfigEntry<HEVSuit.DeathSoundType> HEVDeathSound { get; private set; }    // what sound the HEV suit makes when you die

        public static Hashtable GPhysProperties { get; private set; } = new Hashtable
{
    {
        "GPhys", new Hashtable
        {
            { "Version", PluginInfo.Version },
            { "SpawnedObjects", 0 },
            { "SpawnedGNPCs", 0 },
            { "MySpawnedGNPCs", new string[0] },
            { "HasHEVSuit", false },
            { "Health", 0f },
            { "IsInCampaign", false },
            { "CampaignChapter", "GonarchLair" }
        }
    }
};

        public GPhysBuildType buildType = GPhysBuildType.Lambda;

        public static string discordStatusString = "Object Count - 0 | GNPC Count - 0";

        private PlayerCountManager playerCountManager;

        public LocalHostLibrary localHostLibrary;

        public bool WasSteamVRInited = false;

        #endregion Config Values
        #region DLL Import

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", EntryPoint = "LoadImage", SetLastError = true, CharSet = CharSet.Auto, CallingConvention = CallingConvention.StdCall)]
        private static extern IntPtr LoadImage(IntPtr hinst, string lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

        [DllImport("user32.dll")]
        public static extern int SendMessage(IntPtr hwnd, int message, int wParam, IntPtr lParam);

        private const int WM_SETICON = 0x80;
        private const int ICON_SMALL = 0;
        private const int ICON_BIG = 1;

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern bool SetWindowText(IntPtr hWnd, string lpString);

        [DllImport("user32.dll")] private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, WndProc newProc);

        [DllImport("user32.dll")] private static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        private const int GWL_WNDPROC = -4;
        private const uint WM_MOVE = 0x0003;

        private delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        private static IntPtr _originalWndProc = IntPtr.Zero;
        private static WndProc _newWndProc;

        private IntPtr currentWindow;
        private bool _isUpdating = false;

        #endregion DLL Import
        #region Initialization

        public static bool IsRunningProton()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer)
            {
                return false;
            }

            IntPtr hModule = GetModuleHandle("ntdll.dll");
            if (hModule != IntPtr.Zero)
            {
                IntPtr wineVersionProc = GetProcAddress(hModule, "wine_get_version");
                if (wineVersionProc != IntPtr.Zero)
                {
                    return true;
                }
            }

            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("STEAM_COMPAT_CLIENT_INSTALL_PATH")) ||
                !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WINEPREFIX")))
            {
                return true;
            }

            return false;
        }

        public bool CanRunSteamVRInit()
        {
            // only if its really steamvr
            if (XRSettings.loadedDeviceName != "OpenVR")
                return false;
            if (!WasSteamVRInited)
                return false;
            if (!XRSettings.isDeviceActive)
                return false;
            if (OpenVR.System == null || OpenVR.Compositor == null)
                return false;
            return true;
        }

        public void OnSteamVRInit()
        {
            WasSteamVRInited = true;
            if (!CanRunSteamVRInit())
                return;

            var compositor = OpenVR.Compositor;
            if (compositor == null)
                return;

            compositor.FadeToColor(5f, 82f / 255f, 113f / 255f, 225f / 255f, 0.5f, true);
            compositor.FadeGrid(10f, true);
        }

        public void Start()
        {
            LogNotify.Ensure();
            TestMode.TryStart();
            if (!TestMode.Enabled && !Application.isBatchMode)
            {
                var display = Screen.mainWindowDisplayInfo;
                if (display.width > 0 && display.height > 0 &&
                    (Screen.fullScreenMode != FullScreenMode.FullScreenWindow ||
                     Screen.width != display.width || Screen.height != display.height))
                    Screen.SetResolution(display.width, display.height, FullScreenMode.FullScreenWindow);
            }

            if (XRSettings.loadedDeviceName == "OpenVR")
            {
                SteamVREvents events = new GameObject("SteamVREvents").AddComponent<SteamVREvents>();
                events.OnInitialized += OnSteamVRInit;
            }

            // patch DecalMeshUploadPatch
            HarmonyPatches.Instance.CreateClassProcessor(typeof(DecalMeshUploadPatch)).Patch();

            GorillaTagger.OnPlayerSpawned(Init);
            LoadTextureGPhys();
        }

        public async void LoadTextureGPhys()
        {
            using (HttpClient client = new HttpClient())
            {
                byte[] data = await client.GetByteArrayAsync(
                    "https://raw.githubusercontent.com/Gorilla-Physics/GPhys-Promotional/refs/heads/main/icons/GPhys%20Source.png"
                );

                GPhysIconWithBG = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                GPhysIconWithBG.LoadImage(data);
                GPhysIconWithBG.Apply();
            }
        }

        public void Init()
        {
            Log.Info("GPhys plugin initializing..."); // initializing my ass
            Instance = this;
            _ = Init_Async();
        }

        public async Task Init_Async()
        {
            Log.Info("Initializing GPhys plugin...");


            if (CanRunSteamVRInit())
            {
                var comp = OpenVR.Compositor;
                comp.FadeGrid(10, false);
            }

            while (Time.timeScale == 0f)
            {
                Log.Info("Waiting for Time.timeScale to be non-zero...");
                await Task.Delay(100);
            }

            if (await VersionWarning.MustBlockAsync(buildType))
            {
                // nothing past this point runs, and disabling the plugin stops Update, FixedUpdate and OnGUI too
                enabled = false;
                Run(() => HarmonyPatches.Instance.UnpatchSelf(), "Failed to remove the startup patch");
                return;
            }

            Run(() => InitializeHarmonyPatches(), "Failed to apply Harmony patches");
            await RunAsync(() => LoadAssetBundles(), "Failed to load asset bundles");
            await RunAsync(() => SetupCoreComponents(), "Failed to setup core components");
            await RunAsync(() => SetupSystems(), "Failed to setup systems");
            await RunAsync(() => InitializeNetworking(), "Failed to initialize networking");
            await RunAsync(() => FinalizeInitialization(), "Failed to finalize initialization");

            Run(() => UberShaderReplacement.Install(gameObject), "Failed to install the realtime UberShader");
            Run(() => RtxLighting.Install(gameObject), "Failed to install rtx_mode lighting");
            Run(() => Types.Filmmaker.FilmmakerController.Create(new Types.Filmmaker.FilmGPhysHost()), "Failed to install GPhys Filmmaker");

            Run(() => Types.SourceDsp.SourceDspSystem.Instance.OnWorldReady(), "Failed to start the Source DSP system");

            Run(MapCubemapBaker.Install, "Failed to initialize map cubemaps");
            finishLoad = true;
            Log.Info("GPhys plugin initialization completed successfully.");
        }

        private void InitializeHarmonyPatches() => HarmonyPatches.ApplyHarmonyPatches();

        private async Task LoadAssetBundles()
        {
            await LoadingScreen.StartLoadingScreen();
            LoadingScreen.UpdateLoadingText("Downloading AssetBundle...");

            var result = await ABUtilsServer_Memory.LoadAssetBundleFromServerAsync(
                buildType.bundleURL + "gphys",
                (progress, estimatedSeconds) =>
                {
                    LoadingScreen.UpdateLoadingProgress(progress, estimatedSeconds);
                },
                true
            );

            AssetBundle = result.bundle;
            Prefabs.Forget();
            GSounds.Forget();

            if (AssetBundle != null)
            {
                LoadingScreen.UpdateLoadingText($"AssetBundle loaded in {result.estimatedSeconds:F2}s.");
            }
            else
            {
                LoadingScreen.UpdateLoadingText($"Failed to load AssetBundle.\nRunning Linux: {IsRunningProton()}\nLoaded XR Device: {XRSettings.loadedDeviceName ?? "None (PC)"}");
            }

            await Task.Delay(1000);

            while (AssetBundle == null)
            {
                Log.Info("Waiting for GPhys asset bundle to load...");
                Log.Warn("If this message persists, bundle is most likely null.");
                await Task.Delay(1000);
            }

            Log.Info("GPhys asset bundle loaded successfully.");
        }

        private async Task SetupCoreComponents()
        {
            LoadingScreen.UpdateLoadingText("Setting up core components...");

            Run(() => SetupGlobalReferences(), "Failed to setup global references");
            Run(() => LoadAssetsFromBundle(), "Failed to load assets from bundle");
            Run(() => SetupPipeSystem(), "Failed to setup pipe system");
            Run(() => SetupHealthSystem(), "Failed to setup health system");
            Run(() => SetupGUI(), "Failed to setup GUI");
            Run(() => SetupPlayerComponents(), "Failed to setup player components");

            await Task.Delay(100);
        }

        private void SetupGlobalReferences()
        {
            ShaderVariantCollection svc = AssetBundle.LoadAsset<ShaderVariantCollection>("GPhys_SVC");
            if (svc) svc.WarmUp(); else Log.Warn("Missing bundle asset 'GPhys_SVC', skipping shader warmup.");

            Run(() => SetupNewRenderer(), "Failed to setup renderer");

            ErrorPrefab = AssetBundle.LoadAsset<GameObject>("ERROR_P");
            ErrorMaterial = AssetBundle.LoadAsset<Material>("Mat_null");
            Combinelogo = AssetBundle.LoadAsset<Texture2D>("Combine_main_symbol");
            mainMixer = AssetBundle.LoadAsset<AudioMixer>("MainMixer");

            // OnGUITexture = new RenderTexture(1024, 1024, 24);

            WaterMaterial = AssetBundle.LoadAsset<Material>("goon 1");
        }

        public VideoClip[] VideoClips;

        public void LoadVideos()
        {
            VideoClips = new VideoClip[]
            {
                LoadAsset<VideoClip>("GAMEPLAY DEMO 1"),
                LoadAsset<VideoClip>("GAMEPLAY DEMO 2"),
                LoadAsset<VideoClip>("GAMEPLAY DEMO 3"),
                LoadAsset<VideoClip>("GPhys - Gameplay Trailer 2"),
                LoadAsset<VideoClip>("GPhys MegaRevamp Update"),
            };
        }

        private void SetupPipeSystem()
        {
            PipeToolGun = Instantiate(
                AssetBundle.LoadAsset<GameObject>("HEVSuitStationary_P"),
                new Vector3(-63.1053f, 12.912f, -83.4507f),
                Quaternion.Euler(0f, 90f, 0f)
            );

            PipeToolGun.transform.GetChild(0).GetChild(1).gameObject.AddComponent<GiveHEVer>();
        }

        private void SetupHealthSystem()
        {
            GorillaTagger.Instance.AddComponent<GTHealth>();
            GTHealth.Instance.soundPlayer = GorillaTagger.Instance.gameObject.AddEmitter();

            GPhysGorTag.GameObject = GorillaTagger.Instance.gameObject;
            GPhysGorTag.Transform = GorillaTagger.Instance.transform;

            Run(() => SetupInitialScent(), "Failed to create initial scent");
            Run(() => SetupDamageSounds(), "Failed to setup damage sounds");
        }

        private void SetupInitialScent()
        {
            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.Meat,
                Vector3.zero,
                6,
                int.MaxValue,
                false,
                GorillaTagger.Instance.offlineVRRig.bodyTransform
            );
        }

        public void SetupNewRenderer()
        {
            var urpAsset = LoadAsset<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("URP-HighFidelity");
            if (!urpAsset) return;
            GraphicsSettings.defaultRenderPipeline = urpAsset;
            QualitySettings.renderPipeline = urpAsset;
        }

        public static ScriptableRendererData GetRendererData(UniversalRenderPipelineAsset urp)
        {
            var field = typeof(UniversalRenderPipelineAsset)
                .GetField("m_RendererDataList",
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance);

            var list = field.GetValue(urp) as ScriptableRendererData[];
            return list[0];
        }

        private void SetupGUI()
        {
            GPBDecal.BloodMaterial = AssetBundle.LoadAsset<Material>("BloodMat");
        }

        private void SetupPlayerComponents()
        {
            CosmeticLJ = Instantiate(LongJumpModel);
            CosmeticLJ.name = "HEV Long Jump Module (Cosmetic)";
            Destroy(CosmeticLJ.GetComponent<Rigidbody>());
            Destroy(CosmeticLJ.GetComponent<Collider>());
            CosmeticLJ.transform.SetParent(
                GorillaTagger.Instance.offlineVRRig.bodyRenderer.transform,
                true
            );
            CosmeticLJ.transform.localPosition = new Vector3(0, -0.2659f, -0.1716f);
            CosmeticLJ.transform.localRotation = Quaternion.Euler(270f, 0f, 0f);
            CosmeticLJ.SetActive(false);

            LiveEventSystem.Instance.Init();
            new GameObject("Blobulator").AddComponent<BlobulatorSystem>();

            /*localHostLibrary = GorillaTagger.Instance.gameObject.AddComponent<LocalHostLibrary>();
            localHostLibrary.Init();*/
        }

        private async Task SetupSystems()
        {
            LoadingScreen.UpdateLoadingText("Setting up systems...");

            Run(() => SetupVRGUI(), "Failed to setup VR GUI");
            Run(() => SetupGlobalEffects(), "Failed to setup global effects");
            Run(() => SetupCaptions(), "Failed to setup captions");
            Run(() => SetupPlatformDetection(), "Failed to setup platform detection");
            //Run(() => SetupTeleporter(), "Failed to setup campaign teleporter");
            Run(() => SetupWaterAndScenes(), "Failed to setup water and scenes");
            Run(() => InitializeCanisterSystem(), "Failed to initialize canister system");

            await RunAsync(() => SetupCampaignSystem(), "Failed to setup campaign system");
            await RunAsync(() => SetupAchievements(), "Failed to setup achievements");
            Run(() => SetupLambdaCacheSpawner(), "dick");
        }

        private void SetupVRGUI()
        {
            new GameObject("GPhys VR GUI").AddComponent<VRGUI>();
            VRGUI.Instance.vrGuiObject = Instantiate(AssetBundle.LoadAsset<GameObject>("VRGUI_P"));

            VRGUI.Instance.healthMeter = VRGUI.Instance.findBone("HealthAmount").GetComponent<TextMeshProUGUI>();
            VRGUI.Instance.shieldMeter = VRGUI.Instance.findBone("ShieldAmount").GetComponent<TextMeshProUGUI>();
            VRGUI.Instance.vrGuiCanvas = VRGUI.Instance.vrGuiObject.transform.GetChild(0).GetComponent<Canvas>();
            VRGUI.Instance.chapterText = VRGUI.Instance.findBone("CurrentChapter").GetComponent<TextMeshProUGUI>();
            VRGUI.Instance.chapterTextCanvas = VRGUI.Instance.vrGuiObject.transform.GetChild(1).GetComponent<Canvas>();
            VRGUI.Instance.captionsCanvas = VRGUI.Instance.vrGuiObject.transform.GetChild(2).GetComponent<Canvas>();
            VRGUI.Instance.captionsText = VRGUI.Instance.findBone("CaptionsText").GetComponent<TextMeshProUGUI>();
            VRGUI.Instance.achievementsCanvas = VRGUI.Instance.vrGuiObject.transform.GetChild(4).GetComponent<Canvas>();
            VRGUI.Instance.NotificationsCanvas = VRGUI.Instance.vrGuiObject.transform.GetChild(6).GetComponent<Canvas>();
            NotificationSystem.Instance.SetupNotifPrefabs(
                LoadAsset<GameObject>("Notif_Generic"),
                LoadAsset<GameObject>("Notif"),
                LoadAsset<GameObject>("Notif_Cleanup"),
                LoadAsset<GameObject>("Notif_Undo"),
                LoadAsset<GameObject>("Notif_Error")
            );

            if (!TestMode.Skips("psvr2"))
            {
                var psvr = PSVR2Lib.Instance;
                psvr.ConnectToPSVR2();
                psvr.OnConnected += Psvr_OnConnected;
            }

            CreditScreen = AssetBundle.LoadAsset<GameObject>("creditScreen");
            IntroScreen = AssetBundle.LoadAsset<GameObject>("introScreen");

            SetupConfiguration();

            electricBoltMat = AssetBundle.LoadAsset<Material>("vortigaunt_electrical_arc");

            this.DelayedAction(5f, () => SetupConsoleCommands());
        }

        public void SetupConsoleCommands()
        {
            Action<string, Action<object[]>> registerCommand = (name, action) =>
            {
                GConsole.Instance.RegisterCommand(name, action);
            };

            registerCommand("rtx_debug", _ => GConsole.Instance.Log(RtxLighting.LogDiagnostics()));
            registerCommand("rtx_probe", _ => GConsole.Instance.Log(RtxLighting.ProbeShadows()));
            Types.Gore.GorillaGibber.RegisterCommands(registerCommand);
            Types.Monster.ChainsawMonster.RegisterCommands(registerCommand);

            registerCommand("test", args =>
            {
                CLog("Test command executed with arguments: " + string.Join(", ", args));
            });
            registerCommand("ent_create", args =>
            {
                if (args.Length < 1)
                {
                    CLog("Usage: ent_create <prefabName>");
                    return;
                }
                string prefabName = args[0].ToString();
                bool spawnPlain = args.Length >= 2 && bool.TryParse(args[1].ToString(), out bool result) && result;
                if (!spawnPlain)
                {
                    SpawnObjectWithName(prefabName, GorillaTagger.Instance.transform.position + GorillaTagger.Instance.transform.forward * 2, Quaternion.identity);
                }
                else
                {
                    GameObject prefab = PrecacheAsset<GameObject>(prefabName);
                    if (prefab != null)
                    {
                        Instantiate(prefab, GorillaTagger.Instance.transform.position + GorillaTagger.Instance.transform.forward * 2, Quaternion.identity);
                    }
                    else
                    {
                        CLog($"Prefab '{prefabName}' not found in asset bundle.");
                    }
                }
            });
            registerCommand("map", args =>
            {
                if (args.Length < 1)
                {
                    CLog("Usage: map <sceneName>");
                    return;
                }
                string sceneName = args[0].ToString();
                MapManager.EnterMap(sceneName);
            });
        }

        private void Psvr_OnConnected()
        {
            var psvr = PSVR2Lib.Instance;
            isInPSVR2 = true;
            psvr.EnableEyeTracking();
            psvr.OnEyeTrackingDataReceived += OnGazeDataReceived;
        }

        public void OnGazeDataReceived(CommandDataServerGazeDataResult gazeData)
        {

        }

        public void OnDestroy()
        {
            MapCubemapBaker.Uninstall();
            PSVR2Lib.Instance?.DisconnectFromPSVR2();
        }

        private void SetupConfiguration()
        {
            //   GameObject.Find("Miscellaneous Scripts/PrivateUIRoom_HandRays/")?.SetActive(false);

            HealthDisplayType = Config.Bind(
                "VR GUI",
                "HealthDisplayType",
                Plugin.HealthType.AlwaysShowHealth,
                "How the health will be displayed"
            );
            CityScannerWebhook = Config.Bind(
                "Misc",
                "CityScannerWebhook",
                "",
                "If set, the city scanner will send a webhook (discord) to this URL when it takes a photo instead of the GPhys server. (set to x if you don't want to send to gphys serv)"
            );
            /*RocketLauncherDirType = Config.Bind(
                "Misc",
                "RocketLauncherDirType",
                RocketDirType.Head,
                "What direction should the rocket follow?"
            );*/
            ShouldUseCaptions = Config.Bind(
                "VR GUI",
                "UseCaptions",
                true,
                "Whether or not captions should be displayed"
            );
            ToolgunVoiceCommands = Config.Bind(
                "Toolgun",
                "VoiceCommands",
                true,
                "Whether or not the toolgun should use voice commands"
            );
            AngryAntlions = Config.Bind(
                "Misc",
                "AngryAntlions",
                false,
                "If true, antlions will spawn when touching the sand."
            );
            HEVDeathSound = Config.Bind(
                "HEV Suit",
                "DeathSound",
                HEVSuit.DeathSoundType.GPhys,
                "What sound the HEV suit makes when you die"
            );
            if (Plugin.HEVDeathSound != null)
            {
                HEVSuit.Instance.deathSoundType = Plugin.HEVDeathSound.Value;
            }
        }

        private void SetupCaptions()
        {
            new GameObject("GPhys Captions Manager").AddComponent<CaptionsManager>();
            CaptionsManager.Instance.backgroundImage = VRGUI.Instance.findBone("BGImage").GetComponent<Image>();
            CaptionsManager.Instance.captionText = VRGUI.Instance.captionsText;

            PathFinder.BakeOrLoadNavmesh(false);
            PathFinder.Instance.doIExist();
        }

        private void SetupPlatformDetection()
        {
            playerOnSteam = Traverse
                .Create(PlayFabAuthenticator.instance)
                .Field("platform")
                .GetValue()
                .ToString()
                .ToLower() == "steam";
        }

        private void SetupTeleporter()
        {
            GameObject tper = Instantiate(TeleporterPrefab);
            Teleporter teleporter = tper.AddComponent<Teleporter>();
            teleporter.teleporterType = Teleporter.TeleporterType.Campaign;
            tper.transform.position = new Vector3(-45.25f, 7.84f, -21.92f);

            AudioSource audioSource = tper.AddComponent<AudioSource>();
            audioSource.clip = TeleportSound;

            BoxCollider collider = tper.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(2f, 2f, 2f);
        }

        private void SetupWaterAndScenes()
        {
            UpdateWaterVols();

            SceneManager.sceneLoaded += OnSceneLoaded;
            Console.Title = $"GPhys - {PluginInfo.Version}";
        }

        private async Task SetupCampaignSystem()
        {
            _ = MapManager.Instance;
            Types.Choreo.ChoreoAssets.Install(AssetBundle);
            Types.Studio.StudioAssets.Install(AssetBundle);
            Types.Studio.ResponseSystem.Reset();
            MapManager.LoadBuiltInIcons(AssetBundle);
            if (TestMode.Skips("maps")) return;
            MapManager.RegisterSteamMaps(await Task.Run(SteamGoldSrcMaps.Discover));
            try { MapManager.RegisterSourceMaps(await Task.Run(Types.Maps.Source.SteamSourceMaps.Discover)); }
            catch (Exception error) { Log.Warn($"[Source] Steam map discovery failed: {error.Message}"); }
            await LoadSceneBundle();
        }

        private async Task LoadSceneBundle()
        {
            var result = await ABUtilsServer_Memory.LoadAssetBundleFromServerAsync(
                buildType.bundleURL + "camp_scenes",
                (progress, estimatedSeconds) =>
                {
                    LoadingScreen.UpdateLoadingProgress(progress, estimatedSeconds);
                }
            );

            ScenesBundle = result.bundle;

            if (ScenesBundle != null)
            {
                LoadingScreen.UpdateLoadingText($"TestRoom1Bundle loaded in {result.estimatedSeconds:F2}s.");
                scenePaths = ScenesBundle.GetAllScenePaths();
            }
            else
            {
                LoadingScreen.UpdateLoadingText("Failed to load TestRoom1Bundle.");
            }

            var result2 = await ABUtilsServer_Memory.LoadAssetBundleFromServerAsync(
                buildType.bundleURL + "firstimpression",
                (progress, estimatedSeconds) =>
                {
                    LoadingScreen.UpdateLoadingProgress(progress, estimatedSeconds);
                }
            );

            ImpressionBundle = result2.bundle;

            if (ImpressionBundle != null)
            {
                LoadingScreen.UpdateLoadingText($"FirstImpressionBundle loaded in {result2.estimatedSeconds:F2}s.");
                impressionScenePaths = ImpressionBundle.GetAllScenePaths();
            }
            else
            {
                LoadingScreen.UpdateLoadingText("Failed to load FirstImpressionBundle.");
            }

            await LoadMonsterBundles();
        }

        private async Task LoadMonsterBundles()
        {
            try
            {
                var assets = await ABUtilsServer_Memory.LoadAssetBundleFromServerAsync(buildType.bundleURL + Types.GameModes.MonsterArena.AssetsBundle,
                    (progress, estimatedSeconds) => LoadingScreen.UpdateLoadingProgress(progress, estimatedSeconds));
                if (assets.bundle == null) throw new InvalidOperationException("The bundle did not load.");
                var scenes = await ABUtilsServer_Memory.LoadAssetBundleFromServerAsync(buildType.bundleURL + Types.GameModes.MonsterArena.ScenesBundle,
                    (progress, estimatedSeconds) => LoadingScreen.UpdateLoadingProgress(progress, estimatedSeconds));
                if (scenes.bundle == null)
                {
                    assets.bundle.Unload(true);
                    throw new InvalidOperationException("The scenes bundle did not load.");
                }
                MonsterBundle = assets.bundle;
                MonsterScenesBundle = scenes.bundle;
                LoadingScreen.UpdateLoadingText("Be The Monster maps loaded.");
            }
            catch (Exception error)
            {
                Log.Warn($"Be The Monster bundles unavailable, arenas will be generated instead: {error.Message}");
            }
        }

        private async Task SetupAchievements()
        {
            if (TestMode.Skips("achievements"))
            {
                await SetupSentenceSystem();
                return;
            }
            LoadingScreen.UpdateLoadingText("Setting up achievements...");

            string filePath = Path.Combine(Application.streamingAssetsPath, "Achievements.ach");
            string url = "https://quantumleapstudios.org/gt_bundles/Achievements.ach";

            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }

            HttpClient client = new HttpClient();
            byte[] data = await client.GetByteArrayAsync(url);
            await File.WriteAllBytesAsync(filePath, data);

            AchievementsManager.Instance.LoadAchievementsFromFile(filePath);

            string saveFilePath = Application.persistentDataPath + "/player.acha";
            if (File.Exists(saveFilePath))
            {
                AchievementsManager.Instance.LoadAchievementsFromSaveFile(saveFilePath);
            }

            await SetupSentenceSystem();
        }
        private void SetupLambdaCacheSpawner()
        {
            var spawnerObj = new GameObject("LambdaCacheSpawner");
            var spawner = spawnerObj.AddComponent<LambdaCacheSpawner>();
            if (TestMode.Skips("lambdacaches")) spawner.enabled = false;
            DontDestroyOnLoad(spawnerObj);
        }

        private async Task InitializeNetworking()
        {
            LoadingScreen.UpdateLoadingText("Initializing networking...");

            Run(() => SetupProfiler(), "Failed to setup profiler");
            await RunAsync(() => SetupAddons(), "Failed to setup addons");
            await RunAsync(() => ConnectToNetwork(), "Failed to connect to network");
            Run(() => SetupCallbacks(), "Failed to setup callbacks");
            await RunAsync(() => SetupDeveloperStatus(), "Failed to setup developer status");
        }

        private async Task SetupProfiler()
        {
            await Task.Run(() => StartCoroutine(LoadAddons()));
            GProfiler.Instance.Init();
        }

        private async Task SetupAddons()
        {
            if (!GPhys.Types.GameModes.GameModeManager.Instance)
                gameObject.AddComponent<GPhys.Types.GameModes.GameModeManager>();
            await AwaitCoroutine(LoadAddons());
            RegisterCustomPlugin(new PhysNetwork.PhysNetworking());

            // finally, now that the addons are loaded. we can load our spawn menu
            GameObject spawnMenuPrefab = Instantiate(LoadAsset<GameObject>("SpawnMenu_P"));
            spawnMenuPrefab.AddComponent<SpawnMenu>();
            spawnMenuPrefab.transform.localPosition = new Vector3(0, 0, 0);
            spawnMenuPrefab.transform.localRotation = Quaternion.Euler(0, 0, 0);
        }

        private async Task AwaitCoroutine(IEnumerator coroutine)
        {
            bool isDone = false;

            IEnumerator Wrapper()
            {
                yield return StartCoroutine(coroutine);
                isDone = true;
            }

            StartCoroutine(Wrapper());
            while (!isDone)
            {
                await Task.Yield();
            }
        }

        private async Task ConnectToNetwork()
        {
            if (TestMode.Skips("network")) return;
            await GPhysNetworkWS.Instance.Connect();
        }

        private void SetupCallbacks()
        {
            GPCallbacks.Instance.AddCallback(
                CallBackType.OnJoinedRoom,
                () =>
                {
                    OnNetworkEventHappened();
                    if (!ModdingLockedMeasures.isInModdedLobby)
                    {
                        //VRGUI.Instance.ShowCaptionsText($"WARNING: You are NOT in a modded lobby!\nFeatures will be limited!", Color.red, 7f, false);
                        NotificationSystem.Instance.ShowNotification(NotificationSystem.NotificationType.Error, "WARNING: You are NOT in a modded lobby!", 7f);
                        NotificationSystem.Instance.DelayedAction(0.5f, () => NotificationSystem.Instance.ShowNotification(NotificationSystem.NotificationType.Error, "Features will be limited!", 7f));
                    }
                }
            );
            GPCallbacks.Instance.AddCallback(
                CallBackType.OnLeftRoom,
                () => { OnNetworkEventHappened(); Cleanup(); }
            );
            GPCallbacks.Instance.AddCallback(
                CallBackType.OnPlayerEnteredRoom,
                () => OnNetworkEventHappened()
            );
        }

        private async Task SetupDeveloperStatus()
        {
            if (TestMode.Skips("network")) return;
            string userId = null;
            for (int i = 0; i < 60 && string.IsNullOrEmpty(userId); i++)
            {
                userId = NetworkSystem.Instance?.LocalPlayer?.UserId;
                if (string.IsNullOrEmpty(userId)) await Task.Delay(500);
            }
            if (string.IsNullOrEmpty(userId))
            {
                Log.Warn("Not connected after 30 s; skipping the developer status check.");
                return;
            }
            isDeveloper = await GPhys_Server.IsDeveloperAsync(userId);
            Log.Info(userId);
            Log.Info($"Is developer: {isDeveloper}");
            Log.Info($"Is player on Steam: {playerOnSteam}");
        }

        private async Task FinalizeInitialization()
        {
            LoadingScreen.UpdateLoadingText("Finalizing initialization...");

            if (!TestMode.Enabled) await Task.Delay(2000);

            Run(() => SetupConfiguration(), "Failed to setup configuration");
            Run(() => LoadAudioSettings(), "Failed to load audio settings");
            Run(() => SetupGLua(), "Failed to setup GLua");


            await LoadingScreen.StopLoadingScreen();
            if (!IsRunningProton())
            {
                SetupWindow();
            }
        }

        public void SetupGLua()
        {
            GLua.Instance.Init();
        }

        public void TestGLua()
        {
            Log.Info("we worked!");
        }

        private void SetupConfigurationParser()
        {
            string configPath = Path.Combine(Paths.ConfigPath, "Steve.GPhys.cfg");
            configParser = new CFGParser(configPath);
        }

        public void SetupWindow()
        {
            currentWindow = Process.GetCurrentProcess().MainWindowHandle;

            OnWindowMoved();
            try
            {
                IntPtr hwnd = currentWindow;
                if (hwnd == IntPtr.Zero)
                {
                    Log.Error("Failed to get window handle.");
                    return;
                }

                _newWndProc = CustomWndProc;
                _originalWndProc = SetWindowLongPtr(hwnd, GWL_WNDPROC, _newWndProc);
            }
            catch (Exception e)
            {
                Log.Error($"Failed to set up window procedure hook: {e.Message}");
            }
        }

        public T LoadAsset<T>(string name) where T : UnityEngine.Object
        {
            if (AssetBundle == null) return null;
            T asset = AssetBundle.LoadAsset<T>(name);
            if (!asset) Log.Warn($"Missing bundle asset '{name}' ({typeof(T).Name}).");
            return asset;
        }
        public T LoadAssetFromPath<T>(string path) where T : UnityEngine.Object
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            path = path.Replace('\\', '/').Trim();

            const string BundleRoot = "assets/bundledassets/gphys/";

            path = path.ToLowerInvariant();

            if (!path.StartsWith("assets/"))
                path = BundleRoot + path;

            if (path.StartsWith("assets/") && !path.StartsWith(BundleRoot))
            {
                var fileName = System.IO.Path.GetFileName(path);
                path = BundleRoot + fileName;
            }

            var asset = LoadAsset<T>(path);
            if (asset != null)
                return asset;

            var target = System.IO.Path.GetFileName(path);

            for (int i = 0; i < AssetBundle.GetAllAssetNames().Length; i++)
            {
                var assetName = AssetBundle.GetAllAssetNames()[i];
                if (assetName.EndsWith(target, StringComparison.Ordinal))
                    return LoadAsset<T>(assetName);
            }

            return null;
        }

        public List<T> LoadAllAssetsFromFolder<T>(string folderPath) where T : UnityEngine.Object
        {
            if (string.IsNullOrWhiteSpace(folderPath))
                return new List<T>();

            const string BundleRoot = "assets/bundledassets/gphys/";

            folderPath = folderPath
                .Replace('\\', '/')
                .Trim()
                .ToLowerInvariant();

            if (!folderPath.StartsWith("assets/"))
                folderPath = BundleRoot + folderPath;

            if (!folderPath.EndsWith("/"))
                folderPath += "/";

            var results = new List<T>();
            var assetNames = AssetBundle.GetAllAssetNames();

            for (int i = 0; i < assetNames.Length; i++)
            {
                var assetName = assetNames[i];
                if (!assetName.StartsWith(folderPath, StringComparison.Ordinal))
                    continue;

                var asset = LoadAsset<T>(assetName);
                if (asset != null)
                    results.Add(asset);
            }

            return results;
        }

        private readonly ImageDownloadQueue imageDownloads = new();

        public void EnqueueImageDownload(string url, Action<Texture2D> callback, int maxRetries = int.MaxValue) =>
            imageDownloads.Enqueue(this, url, callback, maxRetries);

        private IntPtr CustomWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_MOVE) { OnWindowMoved(); }
            return CallWindowProc(_originalWndProc, hWnd, msg, wParam, lParam);
        }

        private void OnWindowMoved()
        {
            try
            {
                string url = "https://raw.githubusercontent.com/Gorilla-Physics/GPhys-Promotional/refs/heads/main/icons/GPhys%20-%2032x32.ico";
                string smallerUrl = "https://raw.githubusercontent.com/Gorilla-Physics/GPhys-Promotional/refs/heads/main/icons/GPhys%20-%2016x16.ico";
                string path = Path.Combine(Paths.BepInExRootPath, "GPhysIcon.ico");
                string smallPath = Path.Combine(Paths.BepInExRootPath, "GPhysIcon16.ico");

                // already got them? then dont download them again
                if (!File.Exists(path) || !File.Exists(smallPath))
                {
                    using (WebClient client = new WebClient())
                    {
                        byte[] icoBytes = client.DownloadData(url);
                        byte[] smallBytes = client.DownloadData(smallerUrl);

                        File.WriteAllBytes(path, icoBytes);
                        File.WriteAllBytes(smallPath, smallBytes);
                    }
                }

                ChangeWindowIcon(path, smallPath);
            }
            catch (Exception e)
            {
                Log.Error($"Failed to change window icon: {e.Message}");
            }

            try
            {
                ChangeWindowTitle("GPhys - Basically Garry's Mod in Gorilla Tag");
            }
            catch (Exception e)
            {
                Log.Error($"Failed to change window title: {e.Message}");
            }

            _isUpdating = false; // ok you can ask for updates again now
        }

        private void ChangeWindowIcon(string iconPath, string icoPath2)
        {
            IntPtr smallIconHandle = LoadImage(IntPtr.Zero, icoPath2, 1, 16, 16, 0x00008010);
            IntPtr bigIconHandle = LoadImage(IntPtr.Zero, iconPath, 1, 32, 32, 0x00008010);
            IntPtr handle = currentWindow;

            if (smallIconHandle != IntPtr.Zero) SendMessage(handle, WM_SETICON, ICON_SMALL, smallIconHandle);
            if (bigIconHandle != IntPtr.Zero) SendMessage(handle, WM_SETICON, ICON_BIG, bigIconHandle);

            Log.Info("Icon changed successfully.");
        }

        private void ChangeWindowTitle(string newTitle)
        {
            IntPtr hwnd = currentWindow;
            if (hwnd == IntPtr.Zero)
            {
                Log.Error("Window handle not found.");
                return;
            }

            if (!SetWindowText(hwnd, newTitle))
            {
                Log.Error("Failed to set window title.");
            }
            else
            {
                Log.Info("Window title changed to: " + newTitle);
            }
        }

        #endregion Initialization
        #region Functions

        public void UpdateWaterVols() =>
            GameObject
                .FindObjectsOfType<WaterVolume>()
                .ForEach(water =>
                {
                    if (water.gameObject.GetComponent<GPhysWaterVolume>() == null)
                    {
                        water.gameObject.AddComponent<GPhysWaterVolume>().water = water;
                        allWaterVolumes.Add(water.gameObject.GetComponent<GPhysWaterVolume>());
                    }
                });

        public bool isMenuButtonPressed()
        {
            if (GLuaPermission.WantsScreen) return true;
            bool final = false;
            if (Gamepad.current != null)
            {
                final = Gamepad.current.buttonWest.isPressed;
            }
            if (!final)
            {
                if (Keyboard.current == null) return false;
                final = Keyboard.current.qKey.isPressed && !NpcPossession.Active;
            }
            return final;
        }

        public float connectHEVTime = 0f;

        private void FixedUpdate() => PhysicObject.FloatLooseProps();

        public void Update()
        {
            if (!XRSettings.isDeviceActive)
            {
                menuEnabled = isMenuButtonPressed();
            }

            // one addon throwing used to stop every addon after it, and the rest of this method too.
            for (int i = 0; i < customPlugins.Count; i++)
            {
                try { customPlugins[i].Update(); }
                catch (Exception e) { Log.Exception(e); }
            }

            // either hold both triggers to connect OR on PC press the minus key and equals key at the same time
            // hold for 3s
            if ((Gamepad.current != null && Gamepad.current.leftTrigger.isPressed && Gamepad.current.rightTrigger.isPressed) || (Keyboard.current != null && Keyboard.current.minusKey.isPressed && Keyboard.current.equalsKey.isPressed))
            {
                connectHEVTime += Time.deltaTime;
                if (connectHEVTime >= 3f)
                {
                    connectHEVTime = 0f;
                    HEVSuit.Instance.isPCOrConsoleMode = true;
                }
            }
            else
            {
                connectHEVTime = 0f;
            }

            if (Keyboard.current.f11Key.wasPressedThisFrame)
            {
                string screenshotPath = Path.Combine(Paths.PluginPath, "GPhys", "Screenshots");
                if (!Directory.Exists(screenshotPath))
                {
                    Directory.CreateDirectory(screenshotPath);
                }
                string screenshotFile = $"GPhys_Screenshot_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.png";
                string fullPath = Path.Combine(screenshotPath, screenshotFile);
                uiAudioSource.PlayOneShot(screenShot);
                GlobalEffects.ScreenEffects.Instance.TakeScreenshot(fullPath, false, true);
            }

            if (Keyboard.current.zKey.wasPressedThisFrame)
            {
                Undo();
            }

            // TODO: Move the Discord RPC over to its own addon, so people can chose if they want it or not.
            /*if (finishLoad)
            {
                // I tried to add discord rpc from scratch but I realized there was an API for it, bazinga!
                // 1414022953636724847
                // gphys_source

                // used https://github.com/iiDk-the-actual/iis.Stupid.Menu/blob/c66fae70a8317f1206264491398b4865d21b765c/Mods/Important.cs#L240 as
                // an example to write this, thanks ii!
                if (discordClient == null)
                {
                    discordClient = new DiscordRpcClient("1414022953636724847")
                    {
                        Logger = new GPhys.Types.DISRPC.DiscordRPC.Logging.DiscordLogManager()
                    };

                    discordClient.OnReady += (sender, e) =>
                    {
                        Log.Info($"Connected to discord with user {discordClient.CurrentUser.Username}");
                    };
                    uTime = Time.time + 1f;
                    discordClient.Initialize();
                }

                if (sTime == null)
                {
                    sTime = DateTime.UtcNow;
                }
                if (Time.time > uTime)
                {
                    uTime = Time.time + 1f;
                    discordClient.SetPresence(new RichPresence
                    {
                        Details = "Basically Garry's Mod in Gorilla Tag",
                        State = GetStatus(),
                        Assets = new Types.DISRPC.DiscordRPC.Assets
                        {
                            LargeImageKey = "gphys_source",
                            LargeImageText = "Gorilla Physics",
                        },
                        Timestamps = new Timestamps
                        {
                            Start = sTime
                        },
                        Buttons = new Types.DISRPC.DiscordRPC.Button[]
                       {
                        new Types.DISRPC.DiscordRPC.Button
                        {
                            Label = "Discord",
                            Url = "https://discord.gg/nMUBFC5SQ8"
                        },
                        new Types.DISRPC.DiscordRPC.Button
                        {
                            Label = "Github",
                            Url = "https://github.com/Gorilla-Physics"
                        },
                       }
                    });
                }
            }*/
        }

        public VRRig FindPlayerVRRigByID(string id)
        {
            NetPlayer player = PhotonNetwork.PlayerList.FirstOrDefault(player => player.UserId == id);
            VRRig rig = GorillaGameManager.instance.FindPlayerVRRig(player);

            if (rig == null)
            {
                Log.Error($"Failed to find VRRig for player ID: {id}");
                return null;
            }
            return rig;
        }

        public static GNPC[] EmulateFindGNPC()
        {
            // sweep out the nulls
            for (int i = 0; SpawnedGNPCs_GNPCType.Count > i; i++)
            {
                if (SpawnedGNPCs_GNPCType[i] == null)
                {
                    SpawnedGNPCs_GNPCType.RemoveAt(i);
                    i--;
                }
            }
            return SpawnedGNPCs_GNPCType.ToArray();
        }

        public static void Run(Action action, string error)
        {
            try { action(); }
            catch (Exception e) { Log.Error($"{error}: {e}"); }
        }

        public static async Task RunAsync(Func<Task> action, string error)
        {
            try { await action(); }
            catch (Exception e) { Log.Error($"{error}: {e}"); }
        }

        public void RegisterCustomPlugin(IGPhysPlugin plugin)
        {
            if (plugin == null)
            {
                Log.Error("Cannot register null plugin");
                return;
            }

            customPlugins.Add(plugin);
            plugin.Initialize(this);
            plugin.RegisterSpawnables();
            Log.Info($"Registered custom plugin: {plugin.PluginName} v{plugin.Version}");
        }

        public void UnregisterCustomPlugin(IGPhysPlugin plugin)
        {
            if (plugin == null)
            {
                Log.Error("Cannot unregister null plugin");
                return;
            }

            if (customPlugins.Remove(plugin))
            {
                plugin.Cleanup();
                Log.Info($"Unregistered custom plugin: {plugin.PluginName} v{plugin.Version}");
            }
            else
            {
                Log.Warn($"Plugin not found during unregister: {plugin.PluginName}");
            }
        }

        public void IgnoreAllPlayerColliders(
            GameObject playerObject,
            Collider airboatCollider,
            Transform parent = null
        )
        {
            if (playerObject == null || airboatCollider == null)
                return;

            // used to be all pooled lists and cached counts in here. for a thing that runs when something spawns. calm down
            Collider[] playerColliders = playerObject.GetComponentsInChildren<Collider>(true);
            Collider[] parentColliders = parent != null ? parent.GetComponentsInChildren<Collider>() : new Collider[0];

            foreach (var playerCol in playerColliders)
            {
                Physics.IgnoreCollision(playerCol, airboatCollider, true);

                foreach (var child in parentColliders)
                {
                    if (child != airboatCollider && child != playerCol)
                    {
                        Physics.IgnoreCollision(child, playerCol, true);
                    }
                }
            }
        }

        public void IgnoreAllPlayerColliders(GameObject playerObject, Collider[] collidersToIgnore)
        {
            if (playerObject == null || collidersToIgnore == null || collidersToIgnore.Length == 0)
                return;

            Collider[] playerColliders = playerObject.GetComponentsInChildren<Collider>(true);

            foreach (var playerCollider in playerColliders)
            {
                foreach (var colliderToIgnore in collidersToIgnore)
                {
                    Physics.IgnoreCollision(playerCollider, colliderToIgnore, true);
                }
            }
        }

        public void IgnoreObject(Collider col, Collider col2 = null, Transform parent = null)
        {
            if (col == null)
            {
                Log.Error("Collider is null. Cannot ignore object.");
                return;
            }

            Collider[] parentColliders =
                parent != null
                    ? parent.GetComponentsInChildren<Collider>()
                    : Array.Empty<Collider>();

            if (col2 == null)
            {
                if (parent == null)
                {
                    Physics.IgnoreCollision(GorillaTagger.Instance.bodyCollider, col, true);
                    Physics.IgnoreCollision(GorillaTagger.Instance.headCollider, col, true);
                }
                else
                {
                    int parentCollidersLen = parentColliders.Length;
                    for (int i = 0; i < parentCollidersLen; i++)
                    {
                        var child = parentColliders[i];
                        if (child != col)
                        {
                            Physics.IgnoreCollision(child, col, true);
                        }
                    }
                }
            }
            else
            {
                if (parent == null)
                {
                    Physics.IgnoreCollision(col, col2, true);
                }
                else
                {
                    int parentCollidersLen = parentColliders.Length;
                    for (int i = 0; i < parentCollidersLen; i++)
                    {
                        var child = parentColliders[i];
                        if (child != col && child != col2)
                        {
                            Physics.IgnoreCollision(child, col, true);
                            Physics.IgnoreCollision(child, col2, true);
                        }
                    }
                }
            }
        }

        #endregion Functions
        #region GUI

        public bool menuEnabled = false;

        public readonly List<AddonInfo> availableAddons = new List<AddonInfo>();
        public string jsonUrl = "https://quantumleapstudios.org/gphys_serv/adns/addons.json.php";
        private bool loadAddonsFailed = false;
        public bool alreadyLoaded = false;

        public class AddonInfo
        {
            public string name { get; set; }
            public string author { get; set; }
            public int[] iconColor { get; set; }
            public bool isInstalled { get; set; }
            public string description { get; set; }
            public string downloadPath { get; set; }

            [JsonIgnore]
            public Texture2D icon { get; set; }

            [JsonIgnore]
            public bool hasCleanupIssues = false;
        }

        [Serializable]
        public class AddonList
        {
            public AddonInfo[] addons;
        }

        private void LoadSampleAddons()
        {
            try
            {
                StartCoroutine(LoadAddons());
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to load addons: {ex.Message}");
            }
        }

        private IEnumerator LoadAddons()
        {
            if (alreadyLoaded || loadAddonsFailed)
                yield break;

            yield return LoadAddonList();
            // no server is no reason to ignore what's already sitting in the folder.
            if (loadAddonsFailed) PluginLoader.Refresh(this);
        }

        private IEnumerator LoadAddonList()
        {

            Log.Info("[LoadAddons] Starting addon loading process.");
            using (UnityWebRequest www = UnityWebRequest.Get(jsonUrl))
            {
                yield return www.SendWebRequest();
                Log.Info($"[LoadAddons] Web request completed. Result: {www.result}");

                if (www.result != UnityWebRequest.Result.Success)
                {
                    Log.Error($"[LoadAddons] Failed to load addons: {www.error}");
                    loadAddonsFailed = true;
                    yield break;
                }

                string raw = www.downloadHandler.text;
                if (string.IsNullOrWhiteSpace(raw) || raw.Trim() == "[]")
                {
                    Log.Error(
                        "[LoadAddons] Failed to load addons: Received no data in response"
                    );
                    loadAddonsFailed = true;
                    yield break;
                }

                try
                {
                    AddonInfo[] addonsArray = JsonConvert.DeserializeObject<AddonInfo[]>(raw);

                    if (addonsArray == null || addonsArray.Length == 0)
                    {
                        Log.Error("[LoadAddons] Parsed addon array is null or empty.");
                        loadAddonsFailed = true;
                        yield break;
                    }

                    availableAddons.Clear();
                    string pluginsPath = Path.Combine(Paths.PluginPath, "GPhysPlugins");
                    if (!Directory.Exists(pluginsPath))
                    {
                        Directory.CreateDirectory(pluginsPath);
                    }
                    foreach (var addon in addonsArray)
                    {
                        string dllFileName = ExtractDllFileName(addon.downloadPath);
                        addon.isInstalled =
                            dllFileName != null
                            && PluginLoader.isAddonInstalled(pluginsPath, dllFileName);
                        addon.hasCleanupIssues = PluginLoader.isCleanupImplemented(
                            pluginsPath,
                            dllFileName
                        );
                        addon.icon = MakeTexture(addon.isInstalled ? Color.green : Color.gray);
                        availableAddons.Add(addon);
                    }

                    Log.Info("[LoadAddons] Addon loading process completed successfully.");

                    ReinstallAllAddons();
                    alreadyLoaded = true;
                }
                catch (Exception e)
                {
                    Log.Error(
                        $"[LoadAddons] Exception while parsing addons: {e.Message}\n{e.StackTrace}"
                    );
                    loadAddonsFailed = true;
                }
            }
        }

        private string ExtractDllFileName(string downloadPath)
        {
            string path = downloadPath.Replace('/', Path.DirectorySeparatorChar);
            int dllIndex = path.LastIndexOf(".dll", StringComparison.OrdinalIgnoreCase);
            if (dllIndex == -1) dllIndex = path.LastIndexOf(".lua", StringComparison.OrdinalIgnoreCase);
            if (dllIndex == -1) dllIndex = path.LastIndexOf(".gpa", StringComparison.OrdinalIgnoreCase);

            if (dllIndex != -1)
            {
                int startIndex = path.LastIndexOf(Path.DirectorySeparatorChar, dllIndex);
                return path.Substring(startIndex + 1, dllIndex - (startIndex + 1));
            }
            return null;
        }

        public void ReinstallAllAddons()
        {
            string pluginsPath = Path.Combine(Paths.PluginPath, "GPhysPlugins");
            foreach (var addon in availableAddons)
            {
                if (!addon.isInstalled || string.IsNullOrEmpty(addon.downloadPath))
                    continue;

                try
                {
                    string fileName = Path.GetFileName(new Uri(addon.downloadPath).LocalPath);
                    string destPath = Path.Combine(pluginsPath, fileName);
                    string tempPath = destPath + ".tmp";

                    using (UnityWebRequest req = UnityWebRequest.Get(addon.downloadPath))
                    {
                        var op = req.SendWebRequest();
                        while (!op.isDone) { }

                        if (req.result != UnityWebRequest.Result.Success)
                        {
                            Log.Error(
                                $"[ReinstallAllAddons] Failed to download addon: {req.error}"
                            );
                            continue;
                        }

                        File.WriteAllBytes(tempPath, req.downloadHandler.data);

                        try
                        {
                            if (File.Exists(destPath))
                                File.Replace(tempPath, destPath, null);
                            else
                                File.Move(tempPath, destPath);

                            addon.icon = MakeTexture(Color.green);
                            addon.hasCleanupIssues = PluginLoader.isCleanupImplemented(
                                pluginsPath,
                                fileName
                            );
                            Log.Info(
                                $"[ReinstallAllAddons] Reinstalled addon: {addon.name}"
                            );
                        }
                        catch (IOException ioEx)
                        {
                            Log.Error(
                                $"[ReinstallAllAddons] File replace/move failed for {addon.name}: {ioEx.Message}"
                            );
                            if (File.Exists(tempPath))
                                File.Delete(tempPath);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Error(
                        $"[ReinstallAllAddons] Exception for {addon.name}: {ex.Message}"
                    );
                }
            }

            PluginLoader.LoadPluginsFromDirectory(pluginsPath, this);
        }

        public void OnGUI()
        {
            if (!didGameFinallyInit)
            {
                GUI.Box(
                    new Rect(0, 0, Screen.width, Screen.height),
                    "",
                    new GUIStyle { normal = { background = MakeTexture(new Color(82 / 255f, 113 / 255f, 1f)) } }
                );
                if (GPhysIconWithBG != null)
                {
                    float iconWidth = GPhysIconWithBG.width;
                    float iconHeight = GPhysIconWithBG.height;
                    GUI.DrawTexture(
                        new Rect((Screen.width - iconWidth) / 2, (Screen.height - iconHeight) / 2, iconWidth, iconHeight),
                        GPhysIconWithBG
                    );
                }
            }
        }

        public string currentGameMode = "Default";

        private void InstallAddon(AddonInfo addon)
        {
            try
            {
                string pluginsDir = Path.Combine(Paths.PluginPath, "GPhysPlugins");
                if (!Directory.Exists(pluginsDir))
                    Directory.CreateDirectory(pluginsDir);

                string fileName = Path.GetFileName(new Uri(addon.downloadPath).LocalPath);
                string destPath = Path.Combine(pluginsDir, fileName);

                using (UnityWebRequest req = UnityWebRequest.Get(addon.downloadPath))
                {
                    var op = req.SendWebRequest();
                    while (!op.isDone) { }

                    if (req.result == UnityWebRequest.Result.Success)
                    {
                        File.WriteAllBytes(destPath, req.downloadHandler.data);
                        PluginLoader.LoadPluginsFromDirectory(pluginsDir, this);
                        addon.isInstalled = true;
                        addon.icon = MakeTexture(Color.green);
                        addon.hasCleanupIssues = PluginLoader.isCleanupImplemented(
                            pluginsDir,
                            fileName
                        );
                    }
                    else
                    {
                        Log.Error($"Failed to download addon: {req.error}");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error($"Addon installation failed: {ex.Message}");
            }
        }

        private void UninstallAddon(AddonInfo addon)
        {
            try
            {
                string pluginsDir = Path.Combine(Paths.PluginPath, "GPhysPlugins");
                string fileName = Path.GetFileName(new Uri(addon.downloadPath).LocalPath);
                string filePath = Path.Combine(pluginsDir, fileName);

                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                    addon.isInstalled = false;
                    addon.icon = MakeTexture(Color.gray);
                    PluginLoader.UnloadPlugin(filePath, this);
                    PluginLoader.LoadPluginsFromDirectory(pluginsDir, this);
                }
                else
                {
                    Log.Warn($"Addon file not found: {filePath}");
                }
            }
            catch (Exception ex)
            {
                Log.Error($"Addon uninstallation failed: {ex.Message}");
            }
        }

        public GameObject TPC;

        public static void KillAllNPCs()
        {
            var gnpcs = Plugin.EmulateFindGNPC();
            for (int i = 0, len = gnpcs.Length; i < len; i++)
            {
                var npc = gnpcs[i];
                if (npc != null && npc.gameObject != null)
                {
                    try
                    {
                        npc.ForceKill();
                    }
                    catch (Exception e)
                    {
                        Log.Error($"Failed to kill GNPC {npc.name}: {e.Message}");
                    }
                }
            }
        }

        private Dictionary<Color, Texture2D> textureCache = new Dictionary<Color, Texture2D>();

        private Texture2D MakeTexture(Color color)
        {
            if (!textureCache.TryGetValue(color, out var tex))
            {
                tex = new Texture2D(1, 1);
                tex.SetPixel(0, 0, color);
                tex.Apply();
                textureCache[color] = tex;
            }
            return tex;
        }

        public static async Task TakePhotoAsync(
            Camera camera,
            string outputPath = "",
            bool hasCombineEffects = false,
            string name = "",
            int width = 400,
            int height = 300, int delay = 0
        )
        {
            await Task.Delay(delay);
            if (camera == null)
            {
                Log.Error("Camera is null.");
                return;
            }

            if (string.IsNullOrWhiteSpace(outputPath))
            {
                Log.Error("Output path is invalid or empty.");
                return;
            }

            RenderTexture rt = null;
            try
            {
                rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
                if (rt == null)
                {
                    Log.Error("failed to create text.");
                    return;
                }

                camera.targetTexture = rt;
                using (Types.PerfProbe.Time("TakePhoto.Render")) camera.Render();

                var request = UnityEngine.Rendering.AsyncGPUReadback.Request(
                    rt,
                    0,
                    TextureFormat.RGBA32
                );
                while (!request.done)
                    await Task.Yield();

                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                rt = null;

                if (request.hasError)
                {
                    Log.Error("GPU readback error.");
                    return;
                }

                var data = request.GetData<byte>();
                if (data.Length == 0)
                {
                    Log.Error("GPU readback returned empty data.");
                    return;
                }

                var postTimer = Types.PerfProbe.Time("TakePhoto.EffectsAndEncode");
                Texture2D photo = new Texture2D(width, height, TextureFormat.RGBA32, false);
                photo.LoadRawTextureData(data);
                photo.Apply();

                if (hasCombineEffects)
                {
                    Color[] pixels = photo.GetPixels();
                    int stride = width;

                    float centerX = width * 0.5f;
                    float centerY = height * 0.5f;
                    float maxDistance = Mathf.Sqrt(centerX * centerX + centerY * centerY);

                    for (int y = 0; y < height; y++)
                    {
                        float dy = y - centerY;
                        int row = y * stride;

                        float lineDarken = (y % 2 == 0) ? 0.6f : 1f;

                        for (int x = 0; x < width; x++)
                        {
                            float dx = x - centerX;
                            float dist = Mathf.Sqrt(dx * dx + dy * dy) / maxDistance;
                            float vignette = Mathf.Clamp01(1.0f - dist * dist * 1.7f);

                            int idx = row + x;
                            Color original = pixels[idx] * lineDarken;
                            Color toned = Color.Lerp(
                                original,
                                new Color(0.6f, 0.65f, 0.75f),
                                0.15f
                            );
                            Color darkened = toned * vignette;

                            darkened = Color.Lerp(Color.black, darkened, vignette);
                            darkened.a = 1.0f;

                            pixels[idx] = darkened;
                        }
                    }

                    photo.SetPixels(pixels);
                    photo.Apply();
                }

                byte[] bytes = photo.EncodeToPNG();
                postTimer.Dispose();

                await Task.Run(() =>
                {
                    try
                    {
                        string dir = Path.GetDirectoryName(outputPath);
                        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        {
                            Directory.CreateDirectory(dir);
                            Log.Info($"Created directory: {dir}");
                        }

                        File.WriteAllBytes(outputPath, bytes);

                        string message = "_UNIDENTIFIED **CITIZEN**_";
                        if (!string.IsNullOrWhiteSpace(name))
                        {
                            string safeName = name.Replace("\"", "").Replace("\\", "");
                            message += $" \"{safeName}\"";
                        }

                        if (
                            !CityScannerWebhook.Value.IsNullOrEmpty()
                            && CityScannerWebhook.Value.ToLower() != "x"
                        )
                        {
                            using (var client = new HttpClient())
                            using (var content = new MultipartFormDataContent())
                            {
                                var imageContent = new ByteArrayContent(bytes);
                                imageContent.Headers.ContentType =
                                    new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
                                content.Add(imageContent, "file", "cityscan.png");

                                var payloadJson = new StringContent(
                                    "{\"content\": \"" + message + "\"}",
                                    System.Text.Encoding.UTF8,
                                    "application/json"
                                );
                                content.Add(payloadJson, "payload_json");

                                var response = client
                                    .PostAsync(
                                        CityScannerWebhook.Value.Trim().Replace("\"", ""),
                                        content
                                    )
                                    .GetAwaiter()
                                    .GetResult();

                                if (!response.IsSuccessStatusCode)
                                    Log.Error(
                                        $"Failed to send photo to webhook: {response.ReasonPhrase}"
                                    );
                                else
                                    Log.Info("Photo sent to City Scanner webhook successfully.");
                            }
                        }
                        else if (CityScannerWebhook.Value.ToLower() != "x")
                        {
                            using (var client = new HttpClient())
                            using (var content = new MultipartFormDataContent())
                            {
                                var imageContent = new ByteArrayContent(bytes);
                                imageContent.Headers.ContentType =
                                    new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
                                content.Add(imageContent, "file", "cityscan.png");

                                var json =
                                    "{\"username\":\""
                                    + name.Replace("\"", "").Replace("\\", "")
                                    + "\"}";
                                var payload = new StringContent(
                                    json,
                                    System.Text.Encoding.UTF8,
                                    "application/json"
                                );
                                content.Add(payload, "payload");

                                var response = client
                                    .PostAsync(
                                        "https://quantumleapstudios.org/gphys_serv/cityscanner.php",
                                        content
                                    )
                                    .GetAwaiter()
                                    .GetResult();

                                if (!response.IsSuccessStatusCode)
                                    Log.Error(
                                        $"Failed to send to PHP server: {response.ReasonPhrase}"
                                    );
                                else
                                    Log.Info("Photo sent to PHP server.");
                            }
                        }

                        Log.Info($"Photo saved to: {outputPath}");
                    }
                    catch (Exception e)
                    {
                        Log.Error($"Failed to save photo: {e}");
                    }
                });
            }
            catch (Exception ex)
            {
                Log.Error($"Unexpected error during TakePhotoAsync: {ex}");
            }
            finally
            {
                if (camera != null)
                    camera.targetTexture = null;

                if (rt != null)
                    RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static T SteamInput<T>(Func<T> read)
        {
            try { return read(); }
            catch (NullReferenceException) { return default; }
        }

        public static Vector2 GetJoystickAxis(bool left)
        {
            if (playerOnSteam)
            {
                return SteamInput(() => left
                    ? SteamVR_Actions.gorillaTag_LeftJoystick2DAxis.GetAxis(
                        left ? SteamVR_Input_Sources.LeftHand : SteamVR_Input_Sources.RightHand
                    )
                    : SteamVR_Actions.gorillaTag_RightJoystick2DAxis.GetAxis(
                        left ? SteamVR_Input_Sources.LeftHand : SteamVR_Input_Sources.RightHand
                    ));
            }
            Vector2 Joystick = default;
            if (left)
                ControllerInputPoller.instance.leftControllerDevice.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.primary2DAxis,
                    out Joystick
                );
            else
                ControllerInputPoller.instance.rightControllerDevice.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.primary2DAxis,
                    out Joystick
                );
            return Joystick;
        }

        public static bool GetJoystickDown(bool left)
        {
            if (playerOnSteam)
            {
                return SteamInput(() => left
                    ? SteamVR_Actions.gorillaTag_LeftJoystickClick.stateDown
                    : SteamVR_Actions.gorillaTag_RightJoystickClick.stateDown);
            }
            bool isPressed = false;
            if (left)
                ControllerInputPoller.instance.leftControllerDevice.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.primary2DAxisClick,
                    out isPressed
                );
            else
                ControllerInputPoller.instance.rightControllerDevice.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.primary2DAxisClick,
                    out isPressed
                );
            return isPressed;
        }

        /// <summary>
        /// NTS = Not this frame
        /// </summary>
        /// <param name="left"></param>
        /// <returns></returns>
        public static bool GetJoystickDown_NTS(bool left)
        {
            if (playerOnSteam)
            {
                return SteamInput(() => left
                    ? SteamVR_Actions.gorillaTag_LeftJoystickClick.state
                    : SteamVR_Actions.gorillaTag_RightJoystickClick.state);
            }
            bool isPressed = false;
            if (left)
                ControllerInputPoller.instance.leftControllerDevice.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.primary2DAxisClick,
                    out isPressed
                );
            else
                ControllerInputPoller.instance.rightControllerDevice.TryGetFeatureValue(
                    UnityEngine.XR.CommonUsages.primary2DAxisClick,
                    out isPressed
                );
            return isPressed;
        }

        #endregion GUI
        #region Callbacks

        public Dictionary<Collider, Vector3> lastHitPositions = new Dictionary<Collider, Vector3>();

        public Scene LastLoadedScene;

        public void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (LoadingRoom.IsLoadingScene(scene)) return;
            if (!LoadingRoom.IsPresenting) VRGUI.Instance.SetLoading(true);
            UpdateWaterVols();

            LastLoadedScene = scene;
            if (finishLoad && MapManager.Instance.LoadingMap == null)
                MapCubemapBaker.Schedule(scene);

            PathFinder.myCocksName = scene.name;
            PathFinder.BakeOrLoadNavmesh(false);

            if (finishLoad)
                Run(() => Types.SourceDsp.SourceDspSystem.Instance.OnWorldReady(), "Failed to re-probe rooms for the Source DSP system");

            // cool little hunter easter egg sighting sound
            if (scene.name.ToLower().Contains("city"))
            {
                // and now the sighting noise
                this.DelayedAction(RandomFloat(3, 12), () =>
                {
                    EmitSound(GTPlayer.Instance.transform.position + new Vector3(5, 12, 16), $"ol01_huntersighting0{RandomInt(1, 3)}", RandomFloat(0.4f, 1.3f));
                });
            }

            /*            VODTarget[] targets = FindObjectsOfType<VODTarget>();
                        for(int i = 0, len = targets.Length; i < len; i++)
                        {
                            var t = targets[i];
                          //  Destroy(t.gameObject, 0.001f);
                        }
                        VODPlayer[] players = FindObjectsOfType<VODPlayer>();
                        for(int i = 0, len = players.Length; i < len; i++)
                        {
                            var p = players[i];

                            // the "player" varible is private, so we'll use reflection to get it
                            VideoPlayer player = typeof(VODPlayer).GetField("player", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(p) as VideoPlayer;
                            // then, add the new GPhysVODPlayer
                            GPhysVODPlayer gphysPlayer = player.gameObject.AddComponent<GPhysVODPlayer>();
                            gphysPlayer.videoPlayer = player;
                            gphysPlayer.videoPlayer.aspectRatio = VideoAspectRatio.FitOutside;

                            //Destroy(p.gameObject, 0.001f);
                        }*/

            if (AngryAntlions.Value)
            {
                List<GorillaSurfaceOverride> overrides =
                    new List<GorillaSurfaceOverride>(FindObjectsOfType<GorillaSurfaceOverride>());

                List<GorillaSurfaceOverride> sandOverrides =
                    overrides.Where(o => o.overrideIndex == 197).ToList();

                for (int i = 0, len = sandOverrides.Count; i < len; i++)
                {
                    var o = sandOverrides[i];
                    var trigger = o.gameObject.AddComponent<SurfaceTrigger>();

                    trigger.componentTypeList = new List<Type> { typeof(Scientist) };
                    trigger.objectList = new List<GameObject>
        {
            GTPlayer.Instance.bodyCollider.gameObject
        };

                    trigger.OnSurfaceDetected += (col) =>
                    {
                        Vector3 hitPos = col.transform.position;

                        if (lastHitPositions.TryGetValue(col, out var lastPos))
                        {
                            if (Vector3.Distance(hitPos, lastPos) < 30f)
                                return;
                        }

                        Music2D.PlayOneShot(PrecacheAsset<AudioClip>("antlion_rumble1"));

                        this.DelayedAction(2, () =>
                        {
                            PooledNPCSpawns.Instance.Spawn(
    "AntlionSand",
    hitPos,
    Quaternion.identity,
    null
);

                        });
                        lastHitPositions[col] = hitPos;
                    };

                    trigger.OnSurfaceLost += (col) =>
                    {
                        lastHitPositions[col] = col.transform.position;
                    };
                }
            }
        }

        public PathTrack gayTrack;

        public void ParseObjectsBasedFromScene(Scene scene)
        {
            gayTrack = null;
            if (scene.name == "d2coast10")
            {
                foreach (Camera cam in Camera.allCameras) { cam.farClipPlane = 12000f; }
                // this.DelayedAction(23f, () => MusicPlayer.PlayMusic(121));
                this.DelayedAction(25f, () =>
                {
                    if (GameObject.Find("GunshipSpawnPoint") != null)
                    {
                        // GunShip.Omniscient.SetFloat(1);
                        //  Plugin.Instance.SpawnGunship(GameObject.Find("GunshipSpawnPoint").transform.position + new Vector3(0, 45f, 0), Quaternion.identity);
                    }
                    else
                    {
                        CLog("GunshipSpawnPoint not found in scene, cannot spawn gunship.", GConsole.LogLevel.Warning);
                    }
                });
            }

            List<GameObject> roomObjects = scene.GetRootGameObjects() != null ? new List<GameObject>(scene.GetRootGameObjects()) : new List<GameObject>();
            foreach (GameObject rootObj in scene.GetRootGameObjects())
            {
                foreach (Transform child in rootObj.GetComponentsInChildren<Transform>(false))
                {
                    if (child.name == "WaterPlane")
                    {
                        WaterReflection refl = child.AddComponent<WaterReflection>();
                        refl.projectionDirection = new Vector3(0, 1, 0);
                    }
                    if (child.name == "gayhomosex")
                    {
                        Transform[] points = child.GetComponentsInChildren<Transform>(true)
                            .Where(t => t.name.StartsWith("CurvePoint_"))
                            .OrderBy(t => t.name)
                            .ToArray();
                        if (points.Length > 1)
                        {
                            Vector3[] positions = points.Select(t => t.position).ToArray();
                            gayTrack = PathTrack.GeneratePathTrackFromPoints(positions, "gayhomosex67", TrackOrientationType.FacePath);
                        }
                    }
                    if (!child.name.Contains("|")) continue;

                    string[] parts = child.name.Split('|');
                    if (string.IsNullOrEmpty(parts[0])) continue;

                    Log.Info($"Parsing parts: {string.Join("|", parts)}");

                    string typeStr = parts[0];
                    switch (typeStr)
                    {
                        case "Teleporter":
                            var teleporter = UnityEngine.Object.Instantiate(Plugin.Instance.TeleporterPrefab, child, true).AddComponent<Teleporter>();
                            AudioSource audioSource = teleporter.AddComponent<AudioSource>();
                            audioSource.clip = Plugin.Instance.TeleportSound;

                            BoxCollider collider = teleporter.AddComponent<BoxCollider>();
                            collider.isTrigger = true;
                            collider.size = new Vector3(2f, 2f, 2f);
                            if (parts.Length > 3)
                            {
                                teleporter.position = !string.IsNullOrEmpty(parts[2])
                                    ? Types.Util.VectorUtil.FromString(parts[2])
                                    : Vector3.zero;
                            }
                            UnityEngine.Object.DontDestroyOnLoad(teleporter.gameObject);
                            break;

                        case "Manta":
                            bool isPassive = parts.Length > 3 && parts[3] == "Passive";
                            bool isCircle = parts.Length > 4 && parts[4] == "Circle";
                            float circleRadius = parts.Length > 5 && float.TryParse(parts[5], out float radius) ? radius : 15f;
                            float circleSpeed = parts.Length > 6 && float.TryParse(parts[6], out float speed) ? speed : 1f;
                            float circleHeight = parts.Length > 7 && float.TryParse(parts[7], out float height) ? height : 0f;
                            Log.Info($"Spawning Manta - Passive: {isPassive}, Circle: {isCircle}, Radius: {circleRadius}, Speed: {circleSpeed}, Height: {circleHeight}");
                            Plugin.Instance.SpawnManta(
                                child.position,
                                child.rotation,
                                isPassive,
                                isCircle ? child : null,
                                circleRadius,
                                circleHeight,
                                circleSpeed
                            );
                            break;

                        case "Boid":
                            int count = parts.Length > 2 && int.TryParse(parts[2], out int c) ? c : 10;
                            Plugin.Instance.SpawnBoids(child.position, child.rotation, count);
                            break;

                        case "Spore":
                            // parse size
                            // from parts[2], default to 1 if not present or invalid
                            // XenSpore.SporeSize is the enum
                            if (Enum.TryParse(parts.Length > 2 ? parts[2] : "Large", out XenSpore.SporeSize size))
                            {
                                Plugin.Instance.SpawnXenSpore(child.position, child.rotation, size);
                            }
                            // you can use this by naming an object "Spore|Type|Size"
                            break;

                        default:
                            Plugin.Instance.SpawnObjectWithName(typeStr, child.position, child.rotation);
                            break;
                    }
                }
            }
        }

        public void OnNetworkEventHappened() => UpdateProps();

        public void UpdateProps()
        {
            try
            {
                if (HavePropKey == null || !HavePropKey.Value)
                    return;

                if (!GPhysProperties.ContainsKey("GPhys"))
                    GPhysProperties["GPhys"] = new ExitGames.Client.Photon.Hashtable();

                var gphys = (ExitGames.Client.Photon.Hashtable)GPhysProperties["GPhys"];

                gphys["SpawnedObjects"] = createdObjects.Count;
                gphys["SpawnedGNPCs"] = SpawnedGNPCs.Count;
                gphys["MySpawnedGNPCs"] = SpawnedGNPCs.ToArray();
                gphys["Version"] = PluginInfo.Version;
                gphys["HasHEVSuit"] = HEVSuit.Instance.hevEquiped;
                gphys["Health"] = GTHealth.Instance != null ? GTHealth.Instance.currentHealth : -1f;
                gphys["IsInMap"] = MapManager.IsInAMap();
                gphys["CurrentMap"] =
                    MapManager.IsInAMap() && MapManager.Instance.CurrentMap != null
                        ? MapManager.Instance.CurrentMap.GetType().Name
                        : "None";

                GPhysProperties["GPhys"] = gphys;

                PhotonNetwork.SetPlayerCustomProperties(GPhysProperties);
                Log.Info($"Current Props: {PhotonNetwork.LocalPlayer.CustomProperties}");
            }
            catch (Exception e)
            {
                Log.Error($"Failed to update props: {e.Message}");
            }
        }

        private static bool HasAnyEnv(string[] names) =>
            names.Any(n =>
            {
                var v = Environment.GetEnvironmentVariable(n);
                return !string.IsNullOrEmpty(v);
            });

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern IntPtr GetModuleHandleW(string lpModuleName);

        [DllImport("kernel32.dll", ExactSpelling = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string procName);

        private Vector3 ParseVector3(string input)
        {
            try
            {
                string[] components = input.Trim('(', ')').Split(',');
                if (
                    components.Length == 3
                    && float.TryParse(components[0], out float x)
                    && float.TryParse(components[1], out float y)
                    && float.TryParse(components[2], out float z)
                )
                {
                    return new Vector3(x, y, z);
                }
            }
            catch (System.Exception swallowed)
            {
                Log.Chatty($"Plugin.ParseVector3 shrugged off {swallowed.GetType().Name}: {swallowed.Message}");
            }
            return Vector3.zero;
        }

        #endregion Callbacks
    }

    public class PluginInfo
    {
        internal const string GUID = "Rhosyn.GPhys",
            Name = "GPhys",
            Version = "0.9";
    }
}
