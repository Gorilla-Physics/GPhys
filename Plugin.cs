using System;
using BepInEx;
using UnityEngine;
using System.Threading.Tasks;
using System.Collections.Generic;
using TMPro;
using GorillaLocomotion.Swimming;
using UnityEngine.SceneManagement;
using GorillaLocomotion;
using GPhys.Types.Objects;
using GPhys.Types;
using GorillaNetworking;
using GPhys.Types.Objects.Vehicles;
using HarmonyLib;
using GPhys.Types.Objects.SCPs;
using GPhys.Types.Campaign;
using Valve.VR;
using UnityEngine.InputSystem;
using GPhys.Types.Abstracts;
using System.IO;
using System.Reflection;
using System.Collections;
using UnityEngine.Networking;

namespace GPhys
{
    /// <summary>
    /// BEWARE!!! The source code is perhaps more horrifying than the mod itself!
    /// </summary>

    [BepInPlugin(PluginInfo.GUID, PluginInfo.Name, PluginInfo.Version)]
    public class Plugin : BaseUnityPlugin
    {
        public static Plugin Instance { get; private set; }

        #region Fields
        #region Assets & Prefabs
        public AssetBundle AssetBundle { get; private set; }
        public AudioClip[] HitSFX { get; private set; } = new AudioClip[4];
        public AudioClip[] PhysGunSFX { get; private set; } = new AudioClip[17];
        public AudioClip SpawnSFX { get; private set; }
        public AudioClip boomSFX { get; private set; }
        public List<GameObject> PhysicPrefabs { get; private set; } = new List<GameObject>();
        public GameObject PhysGunPrefab { get; private set; }
        public GameObject ToolGunPrefab { get; private set; }
        public GameObject BombPrefab { get; private set; }
        public GameObject HeadcrabPrefab { get; private set; } = null;
        public AudioClip[] HeadcrabidleSounds;
        public AudioClip[] HeadcrabattackSounds;
        public AudioClip[] HeadcrabdeathSounds;
        public GameObject HoundeyePrefab;
        public AudioClip[] HoundeyeidleSounds;
        public AudioClip[] HoundeyeattackSounds;
        public AudioClip[] HoundeyedeathSounds;
        public AudioClip[] HoundeyechargeSounds;
        public AudioClip[] HoundeyeboomSounds;

        public GameObject BullsquidPrefab { get; private set; } = null;
        public GameObject HawkTuahPrefab { get; private set; } = null; // hawk, tuah!

        public AudioClip[] BullSquidgrowlSounds;
        public AudioClip[] BullSquidmovementSounds;
        public AudioClip[] BullSquidroarSounds;
        public AudioClip BullSquidspitSound;
        public AudioClip BullSquidbiteSound;
        public GameObject AirboatPrefab { get; private set; }
        public AudioClip[] AirboatEngineSounds { get; private set; }
        public AudioClip[] AirboatGunSounds { get; private set; }
        public AudioClip[] MusicClips;
        public AudioSource Music2D;

        public GameObject ScoutCarPrefab;

        public List<GameObject> allPrefabs { get; private set; } = new List<GameObject>();
        public List<GameObject> createdObjects { get; private set; } = new List<GameObject>();
        public List<GPhysWaterVolume> allWaterVolumes { get; private set; } = new List<GPhysWaterVolume>();

        public GameObject petRockPrefab { get; private set; } = null;
        public GameObject evilPetRockPrefab { get; private set; } = null;

        public GameObject BulletHolePrefab { get; private set; } = null;
        public GameObject BulletHoleBloodPrefab { get; private set; } = null;
        public GameObject PipeToolGun { get; private set; } = null;
        public GameObject LavaPrefab { get; private set; } = null;

        public GameObject PistolPrefab { get; private set; } = null;
        public AudioClip[] PistolshootSounds;
        public AudioClip[] PistolreloadSounds;
        public AudioClip[] PistolemptyClickSounds;

        public GameObject SCP096Prefab { get; private set; } = null;

        public AudioClip[] scp096Sounds { get; private set; } = new AudioClip[3] {
            null, // 0
            null, // 1
            null  // 2
        };

        public AudioClip[] scp173Sounds { get; private set; } = new AudioClip[5] {
            null,
            null,
            null,
            null,
            null
        };

        public AudioClip[] horrorSFX { get; private set; } = new AudioClip[21] {
            null, // 0
            null,  // 1
            null,  // 2
            null,  // 3
            null,  // 4
            null,  // 5
            null,  // 6
            null,  // 7
            null,  // 8
            null,  // 9
            null,  // 10
            null,  // 11
            null,  // 12
            null,  // 13
            null,  // 14
            null,  // 15
            null,  // 16
            null   // 17
            , null, // 18
            null, // 19
            null, // 20
        };

        public GameObject StasisCannonPrefab { get; private set; } = null;
        public AudioClip Stasis_Grab {  get; private set; } = null;
        public AudioClip Stasis_Freeze { get; private set; } = null;
        public AudioClip Stasis_Unfreeze { get; private set; } = null;

        public AudioSource Horror2D { get; private set; } = null;

        public GameObject SCP173Prefab { get; private set; } = null;

        public GameObject MagnetPrefab { get; private set; } = null;

        public GameObject RocketLauncherPrefab { get; private set; } = null;
        public AudioClip[] RocketLauncherSounds { get; private set; } = new AudioClip[2] {
            null, // 0 - launch sound
            null  // 1 - explode sound
        };
        public GameObject RocketProjectilePrefab { get; private set; } = null;

        public GameObject BarnaclePrefab { get; private set; } = null;
        public AudioClip[] BarnacleidleSounds;
        public AudioClip[] BarnaclealertSounds;
        public AudioClip[] BarnaclechewSounds;
        public AudioClip[] BarnacledeathSounds;

        public Texture2D placeHolder;


        #endregion

        #region Campaign Assets & Prefabs
        public AssetBundle ScenesBundle { get; private set; } = null;
        public string[] scenePaths;
        #endregion

        #region Varibles & Enums
        public enum ObjectType
        {
            PhysicObject,
            PhysGun,
        }
        public Version currentVersion => new Version(PluginInfo.Version);
        public static bool isDeveloper;
        private static bool playerOnSteam;
        #endregion
        #region Tests
        public bool onGUITest = true;
        #endregion
        #region Networking
        public const byte SPAWN_OBJECT_EVENT = 71;
        public const byte DESTROY_OBJECT_EVENT = 72;
        public const byte UPDATE_TRANSFORM_EVENT = 73;
        public const byte PHYSICS_INTERACTION_EVENT = 74;
        public const byte AI_STATE_UPDATE_EVENT = 75;
        public const byte WEAPON_ACTION_EVENT = 76;
        public const byte VEHICLE_UPDATE_EVENT = 77;
        public const byte EXPLOSION_EVENT = 78;
        public const byte ACID_SPIT_EVENT = 79;


        // 100% networking related trust me bro
        public List<IGPhysPlugin> customPlugins = new List<IGPhysPlugin>();
        public Dictionary<string, Func<Vector3, Quaternion, GameObject>> customSpawnables = new Dictionary<string, Func<Vector3, Quaternion, GameObject>>();

        public enum NetworkedObjectType
        {
            PhysicObject = 0,
            PhysGun = 1,
            ToolGun = 2,
            Bomb = 3,
            Headcrab = 4,
            Houndeye = 5,
            BullSquid = 6,
            Airboat = 7,
            AcidSpit = 8
        }

        private Dictionary<int, GameObject> networkedObjects = new Dictionary<int, GameObject>();
        private int nextNetworkId = 0;
        #endregion
        #endregion
        #region Initialization
        public void Start() => GorillaTagger.OnPlayerSpawned(Init);

        public void Init()
        {
            Debug.Log("GPhys plugin initializing...");
            Instance = this;
            _ = Init_Async();
        }

        public async Task Init_Async()
        {
            Debug.Log("Initializing GPhys plugin...");

            try
            {
                LoadingScreen.StartLoadingScreen();
                LoadingScreen.UpdateLoadingText("Downloading AssetBundle...");
                var result = await ABUtilsServer_Memory.LoadAssetBundleFromServerAsync(
                    "https://quantumleapstudios.org/gt_bundles/gphys",
                    (progress, estimatedSeconds) =>
                    {
                        LoadingScreen.UpdateLoadingProgress(progress, estimatedSeconds);
                    });
                AssetBundle = result.bundle;
                if (AssetBundle != null)
                {
                    LoadingScreen.UpdateLoadingText($"AssetBundle loaded in {result.estimatedSeconds:F2}s.");
                }
                else
                {
                    LoadingScreen.UpdateLoadingText("Failed to load AssetBundle.");
                }
                await Task.Delay(1000);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to load GPhys asset bundle: {e.Message}");
            }

            while (AssetBundle == null)
            {
                Debug.Log("Waiting for GPhys asset bundle to load...");
                await Task.Delay(1000);
            }

            LoadingScreen.UpdateLoadingText("NChecking content, please wait...");

            Debug.Log("GPhys asset bundle loaded successfully.");


            var allAssets = AssetBundle.LoadAllAssets();
            foreach (var asset in allAssets)
            {
                Debug.Log("Asset in bundle: " + asset.name);
            }

            #region Load Audio
            HitSFX[0] = AssetBundle.LoadAsset<AudioClip>("Hollywoodedge,_Bullet_Hits_Glass_Med_FS026201");
            HitSFX[1] = AssetBundle.LoadAsset<AudioClip>("Hollywoodedge,_Bullet_Hits_Glass_Med_FS026202");
            HitSFX[2] = AssetBundle.LoadAsset<AudioClip>("Hollywoodedge,_Bullet_Hits_Glass_Med_FS026203");
            HitSFX[3] = AssetBundle.LoadAsset<AudioClip>("Hollywoodedge,_Bullet_Hits_Glass_Med_FS026204");
            PhysGunSFX[0] = AssetBundle.LoadAsset<AudioClip>("hold_loop");
            PhysGunSFX[1] = AssetBundle.LoadAsset<AudioClip>("physcannon_charge");
            PhysGunSFX[2] = AssetBundle.LoadAsset<AudioClip>("physcannon_claws_close");
            PhysGunSFX[3] = AssetBundle.LoadAsset<AudioClip>("physcannon_claws_open");
            PhysGunSFX[4] = AssetBundle.LoadAsset<AudioClip>("physcannon_drop");
            PhysGunSFX[5] = AssetBundle.LoadAsset<AudioClip>("physcannon_dryfire");
            PhysGunSFX[6] = AssetBundle.LoadAsset<AudioClip>("physcannon_pickup");
            PhysGunSFX[7] = AssetBundle.LoadAsset<AudioClip>("physcannon_tooheavy");
            PhysGunSFX[8] = AssetBundle.LoadAsset<AudioClip>("superphys_hold_loop");
            PhysGunSFX[9] = AssetBundle.LoadAsset<AudioClip>("superphys_launch1");
            PhysGunSFX[10] = AssetBundle.LoadAsset<AudioClip>("superphys_launch2");
            PhysGunSFX[11] = AssetBundle.LoadAsset<AudioClip>("superphys_launch3");
            PhysGunSFX[12] = AssetBundle.LoadAsset<AudioClip>("superphys_launch4");
            PhysGunSFX[13] = AssetBundle.LoadAsset<AudioClip>("superphys_small_zap1");
            PhysGunSFX[14] = AssetBundle.LoadAsset<AudioClip>("superphys_small_zap2");
            PhysGunSFX[15] = AssetBundle.LoadAsset<AudioClip>("superphys_small_zap3");
            PhysGunSFX[16] = AssetBundle.LoadAsset<AudioClip>("superphys_small_zap4");
            HeadcrabidleSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("idle1"),
                AssetBundle.LoadAsset<AudioClip>("idle2"),
                AssetBundle.LoadAsset<AudioClip>("idle3"),
            };
            HeadcrabattackSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("attack1"),
                AssetBundle.LoadAsset<AudioClip>("attack2"),
                AssetBundle.LoadAsset<AudioClip>("attack3"),
            };
            HeadcrabdeathSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("die1"),
                AssetBundle.LoadAsset<AudioClip>("die2"),
            };
            HoundeyeidleSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("he_idle1"),
                AssetBundle.LoadAsset<AudioClip>("he_idle2"),
                AssetBundle.LoadAsset<AudioClip>("he_idle3"),
                AssetBundle.LoadAsset<AudioClip>("he_idle4"),
                AssetBundle.LoadAsset<AudioClip>("he_pain1"),
                AssetBundle.LoadAsset<AudioClip>("he_pain2"),
                AssetBundle.LoadAsset<AudioClip>("he_pain3"),
                AssetBundle.LoadAsset<AudioClip>("he_hunt4"),
            };
            HoundeyeattackSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("he_attack3"),
                AssetBundle.LoadAsset<AudioClip>("he_attack2"),
                AssetBundle.LoadAsset<AudioClip>("he_attack1"),
            };
            HoundeyedeathSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("he_die1"),
                AssetBundle.LoadAsset<AudioClip>("he_die2"),
            };
            HoundeyechargeSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("he_attack3"),
                AssetBundle.LoadAsset<AudioClip>("he_attack2"),
                AssetBundle.LoadAsset<AudioClip>("he_attack1"),
            };
            HoundeyeboomSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("he_blast1"),
                AssetBundle.LoadAsset<AudioClip>("he_blast2"),
                AssetBundle.LoadAsset<AudioClip>("he_blast3"),
            };

            BullSquidgrowlSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("bc_idle1"),
                AssetBundle.LoadAsset<AudioClip>("bc_idle2"),
                AssetBundle.LoadAsset<AudioClip>("bc_idle3"),
            };

            BullSquidmovementSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("bc_idle4"),
                AssetBundle.LoadAsset<AudioClip>("bc_idle5"),
                AssetBundle.LoadAsset<AudioClip>("bc_idle4"),
            };

            BullSquidroarSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("bc_attackgrowl"),
                AssetBundle.LoadAsset<AudioClip>("bc_attackgrowl2"),
                AssetBundle.LoadAsset<AudioClip>("bc_attackgrowl3"),
            };

            BullSquidspitSound = AssetBundle.LoadAsset<AudioClip>("bc_attack3");
            BullSquidbiteSound = AssetBundle.LoadAsset<AudioClip>("Damage4");

            MusicClips = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("hl1_song11"), // plays when getting the toolgun from the pipe
            };

            PistolshootSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("pistol_fire2"),
            };
            PistolreloadSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("pistol_reload1"),
            };
            PistolemptyClickSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("pistol_empty"),
            };

            scp096Sounds[0] = AssetBundle.LoadAsset<AudioClip>("SCP-096 Ambience");
            scp096Sounds[1] = AssetBundle.LoadAsset<AudioClip>("SCP-096 096_2 Edit");
            scp096Sounds[2] = AssetBundle.LoadAsset<AudioClip>("096chase");

            scp173Sounds[0] = AssetBundle.LoadAsset<AudioClip>("NeckSnap1");
            scp173Sounds[1] = AssetBundle.LoadAsset<AudioClip>("NeckSnap2");
            scp173Sounds[2] = AssetBundle.LoadAsset<AudioClip>("NeckSnap3");
            scp173Sounds[3] = AssetBundle.LoadAsset<AudioClip>("NeckSnap4");
            scp173Sounds[4] = AssetBundle.LoadAsset<AudioClip>("NeckSnap5");

            horrorSFX[0] = AssetBundle.LoadAsset<AudioClip>("Horror0");
            horrorSFX[1] = AssetBundle.LoadAsset<AudioClip>("Horror1");
            horrorSFX[2] = AssetBundle.LoadAsset<AudioClip>("Horror2");
            horrorSFX[3] = AssetBundle.LoadAsset<AudioClip>("Horror3");
            horrorSFX[4] = AssetBundle.LoadAsset<AudioClip>("Horror4");
            horrorSFX[5] = AssetBundle.LoadAsset<AudioClip>("Horror5");
            horrorSFX[6] = AssetBundle.LoadAsset<AudioClip>("Horror6");
            horrorSFX[7] = AssetBundle.LoadAsset<AudioClip>("Horror7");
            horrorSFX[8] = AssetBundle.LoadAsset<AudioClip>("Horror8");
            horrorSFX[9] = AssetBundle.LoadAsset<AudioClip>("Horror9");
            horrorSFX[10] = AssetBundle.LoadAsset<AudioClip>("Horror10");
            horrorSFX[11] = AssetBundle.LoadAsset<AudioClip>("Horror11");
            horrorSFX[12] = AssetBundle.LoadAsset<AudioClip>("Horror12");
            horrorSFX[13] = AssetBundle.LoadAsset<AudioClip>("Horror13");
            horrorSFX[14] = AssetBundle.LoadAsset<AudioClip>("Horror14");
            horrorSFX[15] = AssetBundle.LoadAsset<AudioClip>("Horror15");
            horrorSFX[16] = AssetBundle.LoadAsset<AudioClip>("Horror16");
            horrorSFX[17] = AssetBundle.LoadAsset<AudioClip>("Horror17");
            horrorSFX[18] = AssetBundle.LoadAsset<AudioClip>("horror18");
            horrorSFX[19] = AssetBundle.LoadAsset<AudioClip>("horror19");
            horrorSFX[20] = AssetBundle.LoadAsset<AudioClip>("horror20");

            RocketLauncherSounds[0] = AssetBundle.LoadAsset<AudioClip>("rocketfire1");

            Stasis_Freeze = AssetBundle.LoadAsset<AudioClip>("statiscan_freeze");
            Stasis_Unfreeze = AssetBundle.LoadAsset<AudioClip>("statiscan_unfreeze");
            Stasis_Grab = AssetBundle.LoadAsset<AudioClip>("statiscan_grab");

            BarnacleidleSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("barnacle_pull1"),
                AssetBundle.LoadAsset<AudioClip>("barnacle_pull2"),
                AssetBundle.LoadAsset<AudioClip>("barnacle_pull3"),
            };

            BarnaclealertSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("barnacle_bark1"),
                AssetBundle.LoadAsset<AudioClip>("barnacle_bark2"),
            };

            BarnaclechewSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("barnacle_crunch2"),
                AssetBundle.LoadAsset<AudioClip>("barnacle_crunch3"),
            };

            BarnacledeathSounds = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("barnacle_die1"),
                AssetBundle.LoadAsset<AudioClip>("barnacle_die2"),
            };

            Music2D = new GameObject("GPhys Music Player").AddComponent<AudioSource>();
            Horror2D = new GameObject("GPhys Horror Player").AddComponent<AudioSource>();

            SpawnSFX = AssetBundle.LoadAsset<AudioClip>("airboat_gun_lastshot2");
            boomSFX = AssetBundle.LoadAsset<AudioClip>("explosion-42132");
            RocketLauncherSounds[1] = boomSFX;
            Debug.Log("Loaded audio clips successfully.");
            #endregion

            #region Load Prefabs
            PhysicPrefabs.Add(AssetBundle.LoadAsset<GameObject>("Template"));
            PhysicPrefabs.Add(AssetBundle.LoadAsset<GameObject>("Barrel_P"));
            PhysGunPrefab = AssetBundle.LoadAsset<GameObject>("PhysGun_P");
            BombPrefab = AssetBundle.LoadAsset<GameObject>("Bomb_P");
            ToolGunPrefab = AssetBundle.LoadAsset<GameObject>("ToolGun_P");
            HeadcrabPrefab = AssetBundle.LoadAsset<GameObject>("Headcrab_P");
            HoundeyePrefab = AssetBundle.LoadAsset<GameObject>("Houndeye_P");
            BullsquidPrefab = AssetBundle.LoadAsset<GameObject>("Bullsquid_P");
            HawkTuahPrefab = AssetBundle.LoadAsset<GameObject>("HawkTuah_P"); // used by bullsquid for acid spit, not for toolgun or all prefabs
            AirboatPrefab = AssetBundle.LoadAsset<GameObject>("Airboat_P");
            LavaPrefab = AssetBundle.LoadAsset<GameObject>("RisingLava_P");
            petRockPrefab = AssetBundle.LoadAsset<GameObject>("PetRock_P");
            ScoutCarPrefab = AssetBundle.LoadAsset<GameObject>("ScoutCar_P");
            PistolPrefab = AssetBundle.LoadAsset<GameObject>("Pistol_P");
            BulletHolePrefab = AssetBundle.LoadAsset<GameObject>("GunshotHole_P");
            BulletHoleBloodPrefab = AssetBundle.LoadAsset<GameObject>("GunshotHole_P");
            SCP173Prefab = AssetBundle.LoadAsset<GameObject>("SCP173_P");
            SCP096Prefab = AssetBundle.LoadAsset<GameObject>("SCP096_P");
            MagnetPrefab = AssetBundle.LoadAsset<GameObject>("Magnet_P");
            StasisCannonPrefab = AssetBundle.LoadAsset<GameObject>("StasisCannonGun_P");
            RocketLauncherPrefab = AssetBundle.LoadAsset<GameObject>("RocketLauncher_P");
            RocketProjectilePrefab = AssetBundle.LoadAsset<GameObject>("RocketProjectile_P");
            BarnaclePrefab = AssetBundle.LoadAsset<GameObject>("Barnacle_P");

            allPrefabs.AddRange(PhysicPrefabs);
            allPrefabs.Add(PhysGunPrefab);
            allPrefabs.Add(BombPrefab);
            allPrefabs.Add(HeadcrabPrefab);
            allPrefabs.Add(HoundeyePrefab);
            allPrefabs.Add(BullsquidPrefab);
            allPrefabs.Add(AirboatPrefab);
            allPrefabs.Add(petRockPrefab);
            allPrefabs.Add(ScoutCarPrefab);
            allPrefabs.Add(PistolPrefab);
            allPrefabs.Add(SCP173Prefab);
            allPrefabs.Add(SCP096Prefab);
            allPrefabs.Add(MagnetPrefab);
            allPrefabs.Add(StasisCannonPrefab);
            allPrefabs.Add(RocketLauncherPrefab);
            allPrefabs.Add(BarnaclePrefab);
            Debug.Log($"Loaded {PhysicPrefabs.Count} physic prefabs and Phys Gun prefab successfully.");

            #region Setup Gibs
            GibSystem.Init();
            GibSystem.RegisterGibTypes("GorillaGib", new List<GameObject>(4) {
                AssetBundle.LoadAsset<GameObject>("Gib1_P"),
                AssetBundle.LoadAsset<GameObject>("Gib2_P"),
                AssetBundle.LoadAsset<GameObject>("Gib3_P"),
                AssetBundle.LoadAsset<GameObject>("Gib4_P")
            });
            #endregion

            #endregion

            #region Setup Pipe
            PipeToolGun = Instantiate(AssetBundle.LoadAsset<GameObject>("ToolGunPipe_P"), new Vector3(-63.1053f, 12.912f, -83.4507f), Quaternion.Euler(0f, 90f, 0f));
            ToolGunPipe pipe = PipeToolGun.AddComponent<ToolGunPipe>();
            pipe.LeverTransform = PipeToolGun.transform.GetChild(1);
            pipe.LeverAnimator = PipeToolGun.transform.GetChild(1).GetComponent<Animator>();
            pipe.ToolGunSpawn = PipeToolGun.transform.GetChild(2);
            PipeToolGun.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f);
            #endregion

            LoadingScreen.UpdateLoadingText("Setting up other systems, please wait...");

            GTHealth.SetInstance(GorillaTagger.Instance.AddComponent<GTHealth>());
            GTHealth.Instance.soundPlayer = GorillaTagger.Instance.AddComponent<AudioSource>();

            GPhysGorTag.GameObject = GorillaTagger.Instance.gameObject;
            GPhysGorTag.Transform = GorillaTagger.Instance.transform;

            try
            {
                ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Meat, Vector3.zero, 6, int.MaxValue, false, GorillaTagger.Instance.offlineVRRig.bodyTransform);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to create initial scent: {e.Message}");
            }

            #region Setup GUI
            try
            {
                MapIconsToPrefabs();
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to initialize GUI: {e.Message}");
            }
            #endregion

            #region Setup Damage Sounds
            GTHealth.Instance.deathSound = AssetBundle.LoadAsset<AudioClip>("plyrdeath1");
            GTHealth.Instance.weakDamage = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("pl_pain7"),
            };
            GTHealth.Instance.mediumDamage = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("pl_pain6"),
                AssetBundle.LoadAsset<AudioClip>("pl_pain5"),
            };
            GTHealth.Instance.strongDamage = new AudioClip[]
            {
                AssetBundle.LoadAsset<AudioClip>("pl_fallpain1"),
                AssetBundle.LoadAsset<AudioClip>("pl_fallpain3"),
            };
            #endregion

            UpdateWaterVols();
            SceneManager.sceneLoaded += OnSceneLoaded;

            Debug.Log("GPhys plugin initialized successfully.");

            try
            {
                HarmonyPatches.ApplyHarmonyPatches();
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to apply Harmony patches: {e.Message}");
            }

            #region Setup Campaign Managers
            CampaignManager managerCamp = new GameObject("CampaignManager").AddComponent<CampaignManager>();
            managerCamp.Init();

            #region Load Test Room
            var result2 = await ABUtilsServer_Memory.LoadAssetBundleFromServerAsync(
    "https://quantumleapstudios.org/gt_bundles/camp_scenes",
    (progress, estimatedSeconds) =>
    {
        LoadingScreen.UpdateLoadingProgress(progress, estimatedSeconds);
    });
            ScenesBundle = result2.bundle;
            if (AssetBundle != null)
            {
                LoadingScreen.UpdateLoadingText($"TestRoom1Bundle loaded in {result2.estimatedSeconds:F2}s.");
            }
            else
            {
                LoadingScreen.UpdateLoadingText("Failed to load TestRoom1Bundle.");
            }
            scenePaths = ScenesBundle.GetAllScenePaths();
            #endregion

            #endregion

            LoadingScreen.UpdateLoadingText("initializing, this may take a second...");

            await Task.Delay(4200);

            isDeveloper = await GPhys_Server.IsDeveloperAsync(NetworkSystem.Instance.LocalPlayer.UserId);
            playerOnSteam = Traverse.Create(PlayFabAuthenticator.instance).Field("platform").GetValue().ToString().ToLower() == "steam";
            Debug.Log(NetworkSystem.Instance.LocalPlayer.UserId);
            Debug.Log($"Is developer: {isDeveloper}");

            LoadingScreen.UpdateLoadingText("Loading custom plugins...");

            string pluginsPath = Path.Combine(Paths.PluginPath, "GPhysPlugins"); // insert half life 2 combine joke here
            PluginLoader.LoadPluginsFromDirectory(pluginsPath, this);

            LoadingScreen.StopLoadingScreen();
        }

        #endregion
        #region Functions
        public void UpdateWaterVols() =>
            GameObject.FindObjectsOfType<WaterVolume>().ForEach(water =>
            {
                if (water.gameObject.GetComponent<GPhysWaterVolume>() == null)
                {
                    water.gameObject.AddComponent<GPhysWaterVolume>().water = water;
                    allWaterVolumes.Add(water.gameObject.GetComponent<GPhysWaterVolume>());
                }
            });

        public void Update()
        {
            if (UnityInput.Current.GetKey(menuKey))
            {
                menuEnabled = true;
            }
            else
            {
                menuEnabled = false;
            }

           /* foreach (var plugin in customPlugins) // this might lag, optimize later with either customPlugins.ForEach or for i in customPlugins
            {
                try
                {
                    plugin.Update();
                }
                catch (Exception e)
                {
                    Debug.LogError($"Error updating plugin {plugin.PluginName}: {e.Message}");
                }
            }*/

            customPlugins.ForEach(plugin => plugin.Update());
        }

        public void SpawnPhysicObject(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null)
            {
                Debug.LogError("Prefab is null. Cannot spawn physic object.");
                return;
            }
            GameObject physicObject = Instantiate(prefab, position, rotation);
            if (physicObject == null)
            {
                Debug.LogError("Failed to instantiate physic object.");
                return;
            }

            physicObject.AddComponent<PhysicObject>();
            physicObject.GetComponent<PhysicObject>().source = physicObject.GetComponent<AudioSource>();
            physicObject.GetComponent<PhysicObject>().rb = physicObject.GetComponent<Rigidbody>();

            if (prefab == PhysicPrefabs[1])
            {
                ExplosiveObject obj = physicObject.AddComponent<ExplosiveObject>();
                obj.manualDetonation = true;
                obj.source = physicObject.transform.GetChild(0).gameObject.GetComponent<AudioSource>();
                obj.effect = physicObject.transform.GetChild(0).gameObject.GetComponent<ParticleSystem>();
            }

            Collider col = physicObject.GetComponent<Collider>();
            Debug.Log($"Spawned physic object: {physicObject.name} at {position}");

            createdObjects.Add(physicObject);
        }

        public void SpawnPhysGun(Vector3 position, Quaternion rotation)
        {
            GameObject physGun = Instantiate(PhysGunPrefab, position, rotation);
            if (physGun == null)
            {
                Debug.LogError("Failed to instantiate Phys Gun.");
                return;
            }
            physGun.AddComponent<PhysGun>();
            physGun.GetComponent<PhysGun>().gunPoint = physGun.transform.GetChild(1);
            physGun.GetComponent<PhysGun>().lineRenderer = physGun.GetComponentInChildren<LineRenderer>();
            physGun.AddComponent<DevHoldable>();
            physGun.GetComponent<PhysGun>().sfxSource = physGun.GetComponent<AudioSource>();
            AudioSource source = physGun.GetComponent<PhysGun>().loopsfxSource = physGun.AddComponent<AudioSource>();
            source.clip = PhysGunSFX[8];        
            source.loop = true;
            physGun.GetComponent<PhysGun>().launchParticles = physGun.transform.GetChild(1).GetChild(0).GetChild(0).gameObject.GetComponent<ParticleSystem>();
            physGun.layer = 18;
            IgnoreObject(physGun.GetComponents<Collider>()[0]);
            IgnoreObject(physGun.GetComponents<Collider>()[1]);
            Debug.Log("Spawned Phys Gun");

            createdObjects.Add(physGun);
        }

        public void SpawnStasisCannon(Vector3 position, Quaternion rotation)
        {
            GameObject stasisCann = Instantiate(StasisCannonPrefab, position, rotation);
            if (stasisCann == null)
            {
                Debug.LogError("Failed to instantiate Stasis Cannon Gun Thingy.");
                return;
            }
            stasisCann.AddComponent<StasisCannon>();
            stasisCann.GetComponent<StasisCannon>().gunPoint = stasisCann.transform.GetChild(1);
            stasisCann.GetComponent<StasisCannon>().lineRenderer = stasisCann.GetComponentInChildren<LineRenderer>();
            stasisCann.AddComponent<DevHoldable>();
            stasisCann.GetComponent<StasisCannon>().sfxSource = stasisCann.GetComponent<AudioSource>();
            stasisCann.GetComponent<StasisCannon>().freezeParticles = stasisCann.transform.GetChild(1).GetChild(0).GetChild(0).gameObject.GetComponent<ParticleSystem>();
            stasisCann.GetComponent<StasisCannon>().unfreezeParticles = stasisCann.transform.GetChild(1).GetChild(0).GetChild(0).gameObject.GetComponent<ParticleSystem>();

            stasisCann.GetComponent<StasisCannon>().freeze = Stasis_Freeze;
            stasisCann.GetComponent<StasisCannon>().unfreeze = Stasis_Unfreeze;
            stasisCann.GetComponent<StasisCannon>().grab = Stasis_Grab;

            stasisCann.layer = 18;
            IgnoreObject(stasisCann.GetComponents<Collider>()[0]);
            IgnoreObject(stasisCann.GetComponents<Collider>()[1]);
            Debug.Log("Spawned Stasis Cannon");

            createdObjects.Add(stasisCann);
        }

        public void SpawnRocketLauncher(Vector3 position, Quaternion rotation)
        {
            if (RocketLauncherPrefab == null)
            {
                Debug.LogError("Rocket Launcher prefab is null. Cannot spawn Rocket Launcher.");
                return;
            }
            GameObject rocketLauncher = Instantiate(RocketLauncherPrefab, position, rotation);
            if (rocketLauncher == null)
            {
                Debug.LogError("Failed to instantiate Rocket Launcher.");
                return;
            }
            rocketLauncher.AddComponent<RocketLauncher>();
            rocketLauncher.GetComponent<RocketLauncher>().launchPoint = rocketLauncher.transform.GetChild(1);
            rocketLauncher.GetComponent<RocketLauncher>().rocketPrefab = RocketProjectilePrefab;
            rocketLauncher.AddComponent<DevHoldable>();
            rocketLauncher.GetComponent<RocketLauncher>().sfxSource = rocketLauncher.GetComponent<AudioSource>();
            rocketLauncher.GetComponent<RocketLauncher>().launchParticles = rocketLauncher.transform.GetChild(1).GetChild(0).GetComponent<ParticleSystem>();
            rocketLauncher.GetComponent<RocketLauncher>().launchFireClip = RocketLauncherSounds[0];
            rocketLauncher.GetComponent<RocketLauncher>().rocketExplode = RocketLauncherSounds[1];

            rocketLauncher.layer = 18;
            IgnoreObject(rocketLauncher.GetComponents<Collider>()[0]);
            IgnoreObject(rocketLauncher.GetComponents<Collider>()[1]);
            Debug.Log("Spawned Rocket Launcher");

            createdObjects.Add(rocketLauncher);
        }

        public void SpawnMagnet(Vector3 position, Quaternion rotation)
        {
            GameObject magnet = Instantiate(MagnetPrefab, position, rotation);
            if (magnet == null)
            {
                Debug.LogError("Failed to instantiate Magnet.");
                return;
            }
            magnet.AddComponent<Magnet>();
            magnet.AddComponent<DevHoldable>();
            magnet.GetComponent<Magnet>().magnetPoint = magnet.transform;
            magnet.layer = 18;
            IgnoreObject(magnet.GetComponents<Collider>()[0]);
            IgnoreObject(magnet.GetComponents<Collider>()[1]);
            Debug.Log("Spawned Magnet");
            createdObjects.Add(magnet);
        }

        public void SpawnToolGun(Vector3 position, Quaternion rotation)
        {
            GameObject toolGun = Instantiate(ToolGunPrefab, position, rotation);
            if (toolGun == null)
            {
                Debug.LogError("Failed to instantiate Tool Gun.");
                return;
            }
            toolGun.AddComponent<ToolGun>();
            toolGun.GetComponent<ToolGun>().gunPoint = toolGun.transform.GetChild(1);
            toolGun.GetComponent<ToolGun>().lineRenderer = toolGun.GetComponentInChildren<LineRenderer>();
            toolGun.AddComponent<DevHoldable>();
            toolGun.GetComponent<ToolGun>().sfxSource = toolGun.GetComponent<AudioSource>();
            toolGun.GetComponent<ToolGun>().spawnParticle = toolGun.transform.GetChild(1).GetChild(0).GetChild(0).gameObject.GetComponent<ParticleSystem>();
            toolGun.GetComponent<ToolGun>().objectTypeText = toolGun.GetComponentInChildren<TextMeshProUGUI>();
            toolGun.layer = 18;
            IgnoreObject(toolGun.GetComponents<Collider>()[0]);
            IgnoreObject(toolGun.GetComponents<Collider>()[1]);
            IgnoreObject(toolGun.GetComponents<Collider>()[0], PipeToolGun.transform.GetChild(0).GetComponent<MeshCollider>());
            IgnoreObject(toolGun.GetComponents<Collider>()[1], PipeToolGun.transform.GetChild(0).GetComponent<MeshCollider>());
            Debug.Log("Spawned Tool Gun");

            createdObjects.Add(toolGun);
        }

        public void SpawnPistol(Vector3 position, Quaternion rotation)
        {
            GameObject pistol = Instantiate(PistolPrefab, position, rotation);
            if (pistol == null)
            {
                Debug.LogError("Failed to instantiate Tool Gun.");
                return;
            }
            pistol.AddComponent<Pistol>();
            pistol.GetComponent<Pistol>().shootPoint = pistol.transform.GetChild(0);
            pistol.AddComponent<DevHoldable>();
            pistol.GetComponent<Pistol>().audioSource = pistol.GetComponent<AudioSource>();
            pistol.GetComponent<Pistol>().shootEffect = pistol.transform.GetChild(0).GetChild(0).GetChild(0).gameObject.GetComponent<ParticleSystem>();
            pistol.GetComponent<Pistol>().shootSounds = (AudioClip[])PistolshootSounds.Clone();
            pistol.GetComponent<Pistol>().reloadSounds = (AudioClip[])PistolreloadSounds.Clone();
            pistol.GetComponent<Pistol>().emptyClickSounds = (AudioClip[])PistolemptyClickSounds.Clone();
            pistol.GetComponent<Pistol>().bulletHolePrefab = BulletHolePrefab;
            pistol.GetComponent<Pistol>().bulletHoleBloodPrefab = BulletHoleBloodPrefab;
            pistol.layer = 18;
            IgnoreObject(pistol.GetComponents<Collider>()[0]);
            IgnoreObject(pistol.GetComponents<Collider>()[1]);
            IgnoreObject(pistol.GetComponents<Collider>()[0], PipeToolGun.transform.GetChild(0).GetComponent<MeshCollider>());
            IgnoreObject(pistol.GetComponents<Collider>()[1], PipeToolGun.transform.GetChild(0).GetComponent<MeshCollider>());
            Debug.Log("Spawned Pistol");

            createdObjects.Add(pistol);
        }

        public void SpawnAirboat(Vector3 position, Quaternion rotation)
        {
            if (AirboatPrefab == null)
            {
                Debug.LogError("Airboat prefab is null. Cannot spawn Airboat.");
                return;
            }

            GameObject airboat = Instantiate(AirboatPrefab, position, rotation);
            if (airboat == null)
            {
                Debug.LogError("Failed to instantiate Airboat.");
                return;
            }

            var airboatController = airboat.AddComponent<AirboatController>();
            airboatController.rb = airboat.GetComponent<Rigidbody>();
            airboatController.audioSource = airboat.GetComponent<AudioSource>();
            if (airboatController.audioSource == null)
                airboatController.audioSource = airboat.AddComponent<AudioSource>();

            airboat.layer = 18;

            airboat.GetComponent<Collider>().includeLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
            airboat.GetComponent<Collider>().excludeLayers = LayerMask.GetMask("Gorilla Head", "GorillaEquipmentContainer");

            airboatController.seat = airboat.transform.GetChild(1);

            try
            {
                IgnoreObject(airboat.GetComponent<Collider>());
                IgnoreObject(VRRig.LocalRig.gameObject.GetComponent<Collider>(), airboat.GetComponent<Collider>());
                IgnoreObject(airboat.gameObject.GetComponent<Collider>(), airboat.GetComponent<Collider>());
                try
                {
                    IgnoreObject(GameObject.Find("Local Gorilla Player").gameObject.GetComponent<Collider>(), airboat.GetComponent<Collider>());
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"Failed to ignore Local Gorilla Player collider: {ex.Message}");
                }

                Collider airboatCol = airboat.GetComponent<Collider>();
                if (airboatCol != null) IgnoreObject(airboatCol, airboat.GetComponent<Collider>());

                if (VRRig.LocalRig != null)
                {
                    Collider rigCol = VRRig.LocalRig.gameObject.GetComponent<Collider>();
                    if (rigCol != null) IgnoreObject(rigCol);

                    foreach (Transform child in VRRig.LocalRig.transform)
                    {
                        Collider childCol = child.GetComponent<Collider>();
                        if (childCol != null) IgnoreObject(childCol, airboat.GetComponent<Collider>());
                    }
                }

                if (GTPlayer.Instance != null)
                {
                    foreach (Transform child in GTPlayer.Instance.transform)
                    {
                        Collider childCol = child.GetComponent<Collider>();
                        if (childCol != null) IgnoreObject(childCol, airboat.GetComponent<Collider>());
                    }
                }
            }
            catch(Exception e)
            {
                Debug.LogException(e, this);
                Debug.LogWarning($"Failed to ignore Local Gorilla Player collider: {e.Message}");
            }

            IgnoreAllPlayerColliders(GameObject.Find("Local Gorilla Player"), airboat.GetComponent<Collider>());
            IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, airboat.GetComponent<Collider>());

            Debug.Log($"Spawned Airboat at {position}");
            createdObjects.Add(airboat);
        }

        public void SpawnScoutCar(Vector3 position, Quaternion rotation)
        {
            if (ScoutCarPrefab == null)
            {
                Debug.LogError("scoutcar prefab is null. Cannot spawn scoutcar.");
                return;
            }

            GameObject scoutcar = Instantiate(ScoutCarPrefab, position, rotation);
            if (scoutcar == null)
            {
                Debug.LogError("Failed to instantiate scoutcar.");
                return;
            }

            var scoutcarController = scoutcar.AddComponent<ScoutCar>();

            scoutcar.layer = 18;

            scoutcar.GetComponent<Collider>().includeLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
            scoutcar.GetComponent<Collider>().excludeLayers = LayerMask.GetMask("Gorilla Head", "GorillaEquipmentContainer");

            scoutcarController.frontLeftWheel = scoutcar.transform.GetChild(0).GetChild(0).GetChild(0).GetChild(0).GetChild(0).GetComponent<WheelCollider>();
            scoutcarController.frontRightWheel = scoutcar.transform.GetChild(0).GetChild(0).GetChild(1).GetChild(0).GetChild(0).GetComponent<WheelCollider>();
            scoutcarController.rearLeftWheel = scoutcar.transform.GetChild(0).GetChild(0).GetChild(2).GetChild(1).GetComponent<WheelCollider>();
            scoutcarController.rearRightWheel = scoutcar.transform.GetChild(0).GetChild(0).GetChild(3).GetChild(1).GetComponent<WheelCollider>();

            scoutcarController.frontLeftWheel.includeLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
            scoutcarController.frontRightWheel.includeLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
            scoutcarController.rearLeftWheel.includeLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
            scoutcarController.rearRightWheel.includeLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
            scoutcarController.frontLeftWheel.excludeLayers = LayerMask.GetMask("Gorilla Head", "GorillaEquipmentContainer");
            scoutcarController.frontRightWheel.excludeLayers = LayerMask.GetMask("Gorilla Head", "GorillaEquipmentContainer");
            scoutcarController.rearLeftWheel.excludeLayers = LayerMask.GetMask("Gorilla Head", "GorillaEquipmentContainer");
            scoutcarController.rearRightWheel.excludeLayers = LayerMask.GetMask("Gorilla Head", "GorillaEquipmentContainer");

    
            var boostEffects = new List<ParticleSystem>();
            void FindBoostEffects(Transform parent, HashSet<Transform> foundParents)
            {
                foreach (Transform child in parent)
                {
                    if (child.name == "BoostEffect_P" && !foundParents.Contains(child.parent))
                    {
                        var ps = child.GetComponentInChildren<ParticleSystem>();
                        if (ps != null)
                        {
                            boostEffects.Add(ps);
                            foundParents.Add(child.parent);
                            if (boostEffects.Count == 2) return;
                        }
                    }
                    if (boostEffects.Count < 2)
                        FindBoostEffects(child, foundParents);
                    if (boostEffects.Count == 2) return;
                }
            }
            boostEffects.Clear();
            FindBoostEffects(scoutcar.transform, new HashSet<Transform>());
            scoutcarController.boostParticles = boostEffects.ToArray();

            scoutcarController.frontLeftWheelTransform = scoutcarController.frontLeftWheel.transform;
            scoutcarController.frontRightWheelTransform = scoutcarController.frontRightWheel.transform;
            scoutcarController.rearLeftWheelTransform = scoutcarController.rearLeftWheel.transform;
            scoutcarController.rearRightWheelTransform = scoutcarController.rearRightWheel.transform;

            scoutcarController.engineAudio = scoutcar.GetComponent<AudioSource>();

            scoutcarController.seatTransform = scoutcar.transform.GetChild(1);

            IgnoreObject(scoutcar.GetComponent<Collider>(), scoutcarController.frontLeftWheel);
            IgnoreObject(scoutcar.GetComponent<Collider>(), scoutcarController.frontRightWheel);
            IgnoreObject(scoutcar.GetComponent<Collider>(), scoutcarController.rearLeftWheel);
            IgnoreObject(scoutcar.GetComponent<Collider>(), scoutcarController.rearRightWheel);

            scoutcarController.SetupWheelCollider(scoutcarController.frontLeftWheel);
            scoutcarController.SetupWheelCollider(scoutcarController.frontRightWheel);
            scoutcarController.SetupWheelCollider(scoutcarController.rearLeftWheel);
            scoutcarController.SetupWheelCollider(scoutcarController.rearRightWheel);

            try
            {
                IgnoreObject(scoutcar.GetComponent<Collider>(), null, scoutcar.transform);
                IgnoreObject(VRRig.LocalRig.gameObject.GetComponent<Collider>(), scoutcar.GetComponent<Collider>(), scoutcar.transform);
                IgnoreObject(scoutcar.gameObject.GetComponent<Collider>(), scoutcar.GetComponent<Collider>(), scoutcar.transform);
                try
                {
                    IgnoreObject(GameObject.Find("Local Gorilla Player").gameObject.GetComponent<Collider>(), scoutcar.GetComponent<Collider>(), scoutcar.transform);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"Failed to ignore Local Gorilla Player collider: {ex.Message}");
                }

                Collider scoutcarCol = scoutcar.GetComponent<Collider>();
                if (scoutcarCol != null) IgnoreObject(scoutcarCol, scoutcar.GetComponent<Collider>(), scoutcar.transform);

                if (VRRig.LocalRig != null)
                {
                    Collider rigCol = VRRig.LocalRig.gameObject.GetComponent<Collider>();
                    if (rigCol != null) IgnoreObject(rigCol, null, scoutcar.transform);

                    foreach (Transform child in VRRig.LocalRig.transform)
                    {
                        Collider childCol = child.GetComponent<Collider>();
                        if (childCol != null) IgnoreObject(childCol, scoutcar.GetComponent<Collider>(), scoutcar.transform);
                    }
                }

                if (GTPlayer.Instance != null)
                {
                    foreach (Transform child in GTPlayer.Instance.transform)
                    {
                        Collider childCol = child.GetComponent<Collider>();
                        if (childCol != null) IgnoreObject(childCol, scoutcar.GetComponent<Collider>(), scoutcar.transform);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                Debug.LogWarning($"Failed to ignore Local Gorilla Player collider: {e.Message}");
            }

            IgnoreAllPlayerColliders(GameObject.Find("Local Gorilla Player"), scoutcar.GetComponent<Collider>(), scoutcar.transform);
            IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, scoutcar.GetComponent<Collider>(), scoutcar.transform);

            Debug.Log($"Spawned scoutcar at {position}");
            createdObjects.Add(scoutcar);
        }

        public void SpawnBomb(Vector3 position, Quaternion rotation)
        {
            GameObject bomb = Instantiate(BombPrefab, position, rotation);
            if (bomb == null)
            {
                Debug.LogError("Failed to instantiate Bomb.");
                return;
            }
            bomb.AddComponent<ExplosiveObject>();
            bomb.AddComponent<DevHoldable>();
            bomb.GetComponent<ExplosiveObject>().source = bomb.transform.GetChild(0).gameObject.GetComponent<AudioSource>();
            bomb.GetComponent<ExplosiveObject>().effect = bomb.transform.GetChild(0).gameObject.GetComponent<ParticleSystem>();
            bomb.AddComponent<PhysicObject>();
            bomb.GetComponent<PhysicObject>().source = bomb.AddComponent<AudioSource>();
            bomb.GetComponent<PhysicObject>().rb = bomb.GetComponent<Rigidbody>();
            IgnoreObject(bomb.GetComponents<Collider>()[0]);
            IgnoreObject(bomb.GetComponents<Collider>()[1]);
            Debug.Log($"Spawned Bomb: {bomb.name} at {position}");

            createdObjects.Add(bomb);
        }

        public void SpawnPetRock(Vector3 position, Quaternion rotation)
        {
            if (petRockPrefab == null)
            {
                Debug.LogError("Pet Rock prefab is null. Cannot spawn Pet Rock.");
                return;
            }
            GameObject petRock = Instantiate(petRockPrefab, position, rotation);
            if (petRock == null)
            {
                Debug.LogError("Failed to instantiate Pet Rock.");
                return;
            }
            petRock.AddComponent<PetRock>();

            petRock.GetComponent<PetRock>().player = GorillaTagger.Instance.bodyCollider.transform;

            Debug.Log($"Spawned Pet Rock: {petRock.name} at {position}");
            createdObjects.Add(petRock);
        }
        public void RegisterCustomPlugin(IGPhysPlugin plugin)
        {
            if (plugin == null)
            {
                Debug.LogError("Cannot register null plugin");
                return;
            }

            customPlugins.Add(plugin);
            plugin.Initialize(this);
            plugin.RegisterSpawnables();
            Debug.Log($"Registered custom plugin: {plugin.PluginName} v{plugin.Version}");
        }

        public void RegisterCustomSpawnable(string name, Func<Vector3, Quaternion, GameObject> spawnFunction)
        {
            if (string.IsNullOrEmpty(name) || spawnFunction == null)
            {
                Debug.LogError("Invalid spawnable registration");
                return;
            }

            customSpawnables[name] = spawnFunction;
            Debug.Log($"Registered custom spawnable: {name}");
        }

        public GameObject SpawnCustomObject(string name, Vector3 position, Quaternion rotation)
        {
            if (customSpawnables.TryGetValue(name, out var spawnFunction))
            {
                GameObject obj = spawnFunction(position, rotation);
                if (obj != null)
                {
                    createdObjects.Add(obj);
                    return obj;
                }
            }
            Debug.LogError($"Custom spawnable '{name}' not found");
            return null;
        }

        public void SpawnSCP096(Vector3 position, Quaternion rotation)
        {
            if (SCP096Prefab == null)
            {
                Debug.LogError("SCP-096 prefab is null. Cannot spawn SCP-096.");
                return;
            }
            GameObject scp096 = Instantiate(SCP096Prefab, position, rotation);
            if (scp096 == null)
            {
                Debug.LogError("Failed to instantiate SCP-096.");
                return;
            }
            SCP096 scp096AI = scp096.AddComponent<SCP096>();
            scp096AI.InitiateBoom();
            scp096AI.calmBreathing = scp096Sounds[0];
            scp096AI.triggerScream = scp096Sounds[1];
            scp096AI.rageRunning = scp096Sounds[2];
            createdObjects.Add(scp096);
        }

        public void SpawnSCP173(Vector3 position, Quaternion rotation)
        {
            if(SCP173Prefab == null)
            {
                Debug.LogError("SCP-173 prefab is null. Cannot spawn SCP-173.");
                return;
            }
            GameObject scp173 = Instantiate(SCP173Prefab, position, rotation);
            if (scp173 == null)
            {
                Debug.LogError("Failed to instantiate SCP-173.");
                return;
            }
            SCP173 scp173AI = scp173.AddComponent<SCP173>();
            scp173AI.target = Camera.main.transform;

            createdObjects.Add(scp173);
        }

        public void SpawnHeadcrab(Vector3 position, Quaternion rotation, HeadcrabType type = HeadcrabType.Normal)
        {
            if (HeadcrabPrefab == null)
            {
                Debug.LogError("Headcrab prefab is null. Cannot spawn headcrab.");
                return;
            }

            GameObject headcrab = Instantiate(HeadcrabPrefab, position, rotation);
            if (headcrab == null)
            {
                Debug.LogError("Failed to instantiate Headcrab.");
                return;
            }

            HeadcrabAI ai = headcrab.AddComponent<HeadcrabAI>();

            ai.player = GorillaTagger.Instance.bodyCollider.transform;

            ai.rb = headcrab.GetComponent<Rigidbody>();
            ai.bodyCollider = headcrab.GetComponent<Collider>();
            ai.animator = headcrab.GetComponentInChildren<Animator>();

            ai.audioSource = headcrab.GetComponent<AudioSource>();
            if (ai.audioSource == null)
                ai.audioSource = headcrab.AddComponent<AudioSource>();

            ai.groundCheckPoint = headcrab.transform;

            if (ai.jumpCurve == null || ai.jumpCurve.length == 0)
                ai.jumpCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

            ai.headcrabType = type;
            ai.ApplyHeadcrab();

            Debug.Log($"Spawned Headcrab: {headcrab.name} at {position}");

            createdObjects.Add(headcrab);
        }

        public void SpawnHoundeye(Vector3 position, Quaternion rotation)
        {
            if(HoundeyePrefab == null)
            {
                Debug.LogError("Houndeye prefab is null. Cannot spawn Houndeye.");
                return;
            }

            GameObject houndeye = Instantiate(HoundeyePrefab, position, rotation);
            if (houndeye == null)
            {
                Debug.LogError("Failed to instantiate Houndeye.");
                return;
            }

            Houndeye ai = houndeye.AddComponent<Houndeye>();

            if (ai.player == null && GorillaTagger.Instance != null)
                ai.player = GorillaTagger.Instance.bodyCollider.transform;

            ai.sonicChargeEffect = ai.GetComponentInChildren<ParticleSystem>();

            ai.animator = houndeye.transform.GetChild(0).GetComponent<Animator>();

            if (ai.rb == null)
                ai.rb = GetComponent<Rigidbody>();
            if (ai.bodyCollider == null)
                ai.bodyCollider = GetComponent<Collider>();
            if (ai.audioSource == null)
                ai.audioSource = GetComponent<AudioSource>();
            if (ai.audioSource == null)
                ai.audioSource = gameObject.AddComponent<AudioSource>();
            if (ai.groundCheckPoint == null)
                ai.groundCheckPoint = transform;

            if (ai.sonicChargeEffect != null)
                ai.sonicChargeEffect.Stop();
            if (ai.sonicChargeLight != null)
                ai.sonicChargeLight.enabled = false;

            if (ai.sonicChargeCurve == null || ai.sonicChargeCurve.length == 0)
                ai.sonicChargeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

            createdObjects.Add(houndeye);
        }

        public void SpawnBarnacle(Vector3 position, Quaternion rotation, BarnacleType type)
        {
            if (BarnaclePrefab == null)
            {
                Debug.LogError("Barnacle prefab is null. Cannot spawn Barnacle.");
                return;
            }
            GameObject barnacle = Instantiate(BarnaclePrefab, position, rotation);
            if (barnacle == null)
            {
                Debug.LogError("Failed to instantiate Barnacle.");
                return;
            }
            Barnacle barnacleAI = barnacle.AddComponent<Barnacle>();
            barnacleAI.BarnacleType = type;
            barnacleAI.Init();

            IgnoreObject(barnacle.GetComponent<Collider>());
            IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, barnacle.GetComponent<Collider>());
            IgnoreAllPlayerColliders(GameObject.Find("Local Gorilla Player"), barnacle.GetComponent<Collider>());
            IgnoreAllPlayerColliders(GorillaTagger.Instance.bodyCollider.gameObject, barnacle.GetComponent<Collider>());
            IgnoreObject(barnacle.GetComponent<Collider>(), null, barnacle.transform);

            barnacleAI.alertSounds = BarnaclealertSounds != null ? (AudioClip[])BarnaclealertSounds.Clone() : new AudioClip[0];
            barnacleAI.chewSounds = BarnaclechewSounds != null ? (AudioClip[])BarnaclechewSounds.Clone() : new AudioClip[0];
            barnacleAI.idleSounds = BarnacleidleSounds != null ? (AudioClip[])BarnacleidleSounds.Clone() : new AudioClip[0];
            barnacleAI.deathSounds = BarnacledeathSounds != null ? (AudioClip[])BarnacledeathSounds.Clone() : new AudioClip[0];

            barnacle.layer = 18;

            if (barnacleAI.audioSource == null)
                barnacleAI.audioSource = barnacle.AddComponent<AudioSource>();
            Debug.Log($"Spawned Barnacle: {barnacle.name} at {position}");

            createdObjects.Add(barnacle);
        }

        public void SpawnBullSquid(Vector3 position, Quaternion rotation)
        {
            if (BullsquidPrefab == null)
            {
                Debug.LogError("Bullsquid prefab is null. Cannot spawn BullSquid.");
                return;
            }

            GameObject bullSquid = Instantiate(BullsquidPrefab, position, rotation);
            if (bullSquid == null)
            {
                Debug.LogError("Failed to instantiate BullSquid.");
                return;
            }

            BullSquid ai = bullSquid.AddComponent<BullSquid>();

            if (ai.GetComponent<Rigidbody>() != null)
                ai.rb = ai.GetComponent<Rigidbody>();
            else
                ai.rb = bullSquid.AddComponent<Rigidbody>();

            ai.acidSpitPrefab = HawkTuahPrefab;

            ai.biteSound = BullSquidbiteSound;
            ai.spitSound = BullSquidspitSound;
            ai.growlSounds = BullSquidgrowlSounds != null ? (AudioClip[])BullSquidgrowlSounds.Clone() : new AudioClip[0];
            ai.movementSounds = BullSquidmovementSounds != null ? (AudioClip[])BullSquidmovementSounds.Clone() : new AudioClip[0];
            ai.roarSounds = BullSquidroarSounds != null ? (AudioClip[])BullSquidroarSounds.Clone() : new AudioClip[0];

            Transform spitOrigin = bullSquid.transform;
            spitOrigin = spitOrigin.GetChild(0);
            spitOrigin = spitOrigin.GetChild(1);
            spitOrigin = spitOrigin.GetChild(0);
            spitOrigin = spitOrigin.GetChild(0);
            spitOrigin = spitOrigin.GetChild(0);
            spitOrigin = spitOrigin.GetChild(0);
            ai.spitOrigin = spitOrigin;

            Debug.Log($"Spawned BullSquid: {bullSquid.name} at {position}");

            createdObjects.Add(bullSquid);
        }

        public GameObject GetPrefab(int index)
        {
            if (allPrefabs == null || allPrefabs.Count == 0)
            {
                Debug.LogError("Prefab list is empty. Cannot get prefab.");
                return null;
            }
            if (index < 0 || index >= allPrefabs.Count)
            {
                Debug.LogError($"Index {index} is out of range. Valid range: 0 to {allPrefabs.Count - 1}.");
                return null;
            }
            return allPrefabs[index];
        }

        public void Cleanup()
        {
            createdObjects.ForEach(GameObject.Destroy);
        }

        public void IgnoreAllPlayerColliders(GameObject playerObject, Collider airboatCollider, Transform parent = null)
        {
            if (playerObject == null || airboatCollider == null)
                return;

            Collider[] playerColliders = playerObject.GetComponentsInChildren<Collider>(true);
            Collider[] parentColliders = parent != null ? parent.GetComponentsInChildren<Collider>() : Array.Empty<Collider>();

            int parentCollidersLen = parentColliders.Length;
            for (int i = 0, len = playerColliders.Length; i < len; i++)
            {
                var playerCol = playerColliders[i];
                Physics.IgnoreCollision(playerCol, airboatCollider, true);

                for (int j = 0; j < parentCollidersLen; j++)
                {
                    var child = parentColliders[j];
                    if (child != airboatCollider && child != playerCol)
                    {
                        Physics.IgnoreCollision(child, playerCol, true);
                    }
                }
            }
        }

        public void IgnoreObject(Collider col, Collider col2 = null, Transform parent = null)
        {
            if (col == null)
            {
                Debug.LogError("Collider is null. Cannot ignore object.");
                return;
            }

            Collider[] parentColliders = parent != null ? parent.GetComponentsInChildren<Collider>() : Array.Empty<Collider>();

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


        #endregion

        // Worst code ever, mostly AI generated, just terrible, dont even try looking at it.
        #region GUI
        public bool menuEnabled = false;
        public KeyCode menuKey = KeyCode.R;
        public Texture2D[] objectIcons;
        private Dictionary<string, Texture2D> iconDictionary = new Dictionary<string, Texture2D>();

        private GUIStyle headerStyle;
        private GUIStyle categoryStyle;
        private GUIStyle itemButtonStyle;
        private GUIStyle utilityButtonStyle;
        private GUIStyle infoStyle;
        private enum MenuTab { Spawnables, Addons }
        private MenuTab currentTab = MenuTab.Spawnables;
        private Vector2 addonsScrollPosition;
        private List<AddonInfo> availableAddons = new List<AddonInfo>();
        private GUIStyle tabButtonStyle;
        private GUIStyle addonButtonStyle;

        [System.Serializable]
        public class AddonInfo
        {
            public string name;
            public string author;
            public float[] iconColor;
            public bool isInstalled;
            public string description;
            public string downloadPath;
            public Texture2D icon;
        }

        [System.Serializable]
        public class AddonList
        {
            public AddonInfo[] addons;
        }

        private Vector2 spawnablesScrollPosition;

        public string jsonUrl = "https://quantumleapstudios.org/gphys_serv/adns/addons.json.php";

        private void MapIconsToPrefabs()
        {
            string[] objectNames = new string[]
            {
            "Template", "Barrel", "PhysGun", "Bomb", "ToolGun", "Headcrab", "Houndeye",
            "BullSquid", "Airboat", "PetRock", "ScoutCar", "Pistol", "RocketLauncher",
            "SCP173", "SCP096", "Magnet", "StasisCannon", "Barnacle"
            };

            for (int i = 0; i < objectNames.Length; i++)
            {
                if (i < objectIcons.Length)
                    iconDictionary[objectNames[i]] = objectIcons[i];
                else
                    iconDictionary[objectNames[i]] = null;
            }
        }

        private void InitializeStyles()
        {
            LoadSampleAddons();

            headerStyle = new GUIStyle()
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white },
                margin = new RectOffset(0, 0, 10, 15)
            };

            categoryStyle = new GUIStyle()
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = Color.white },
                margin = new RectOffset(5, 0, 5, 10)
            };

            itemButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 12,
                alignment = TextAnchor.LowerCenter,
                imagePosition = ImagePosition.ImageAbove,
                fixedWidth = 100,
                fixedHeight = 100,
                margin = new RectOffset(5, 5, 5, 5),
                padding = new RectOffset(5, 5, 5, 25)
            };

            utilityButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter,
                fixedHeight = 30,
                margin = new RectOffset(5, 5, 5, 5)
            };

            infoStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 12,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(6, 6, 6, 6),
                richText = true
            };

            tabButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                fixedHeight = 30,
                margin = new RectOffset(2, 2, 0, 5),
                padding = new RectOffset(10, 10, 5, 5)
            };

            addonButtonStyle = new GUIStyle(itemButtonStyle)
            {
                fontSize = 14,
                alignment = TextAnchor.LowerCenter,
                fixedWidth = 150,
                fixedHeight = 150
            };
        }

        private void LoadSampleAddons()
        {
            StartCoroutine(LoadAddons());
            /*availableAddons.Add(new AddonInfo
            {
                name = "Enhanced Physics",
                author = "PhysicsDev",
                icon = MakeTexture(new Color(0.3f, 0.6f, 0.9f)),
                isInstalled = true,
                description = "Improves physics interactions with more realistic behavior.",
                downloadPath = "https://example.com/enhanced-physics"
            });

            availableAddons.Add(new AddonInfo
            {
                name = "Extra Weapons",
                author = "WeaponMaster",
                icon = MakeTexture(new Color(0.8f, 0.3f, 0.3f)),
                isInstalled = false,
                description = "Adds 10 new weapon types with unique effects.",
                downloadPath = "https://example.com/extra-weapons"
            });

            availableAddons.Add(new AddonInfo
            {
                name = "Creature Pack",
                author = "CreatureCrafter",
                icon = MakeTexture(new Color(0.4f, 0.8f, 0.4f)),
                isInstalled = true,
                description = "Includes 15 new creatures with AI behaviors.",
                downloadPath = "https://example.com/creature-pack"
            });

            availableAddons.Add(new AddonInfo
            {
                name = "Map Extensions",
                author = "MapMaker",
                icon = MakeTexture(new Color(0.7f, 0.7f, 0.3f)),
                isInstalled = false,
                description = "Extends existing maps with new areas and terrain types.",
                downloadPath = "https://example.com/map-extensions"
            });*/
        }

        // Add this field to the Plugin class (preferably near other GUI/addon fields)
        private bool loadAddonsFailed = false;

        IEnumerator LoadAddons()
        {
            // Prevent re-running if it failed before
            if (loadAddonsFailed)
            {
                Debug.LogWarning("LoadAddons previously failed. Skipping further attempts.");
                yield break;
            }

            UnityWebRequest www = UnityWebRequest.Get(jsonUrl);
            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.Success)
            {
                string raw = www.downloadHandler.text;
                Debug.Log("Raw JSON response: " + raw);

                if (string.IsNullOrWhiteSpace(raw) || raw.Trim() == "[]")
                {
                    Debug.LogError("Failed to load addons: Received no data in response");
                    loadAddonsFailed = true;
                    yield break;
                }

                try
                {
                    string json;
                    if (raw.TrimStart().StartsWith("["))
                    {
                        json = "{\"addons\":" + raw + "}";
                        Debug.Log("Received JSON array, wrapping in object: " + json);
                    }
                    else
                    {
                        json = raw;
                    }

                    AddonList list = JsonUtility.FromJson<AddonList>(json);
                    Debug.Log($"Parsed list: {(list != null ? "Success" : "Null")}, Addons count: {(list?.addons?.Length ?? -1)}");

                    if (list == null || list.addons == null)
                    {
                        Debug.LogError("Failed to load addons: Parsed list is null - trying alternative parsing");

                        // Try parsing as direct array
                        if (raw.TrimStart().StartsWith("["))
                        {
                            // Parse each addon individually
                            string arrayContent = raw.Trim().Substring(1, raw.Trim().Length - 2); // Remove [ and ]
                            if (!string.IsNullOrEmpty(arrayContent))
                            {
                                // Split by },{ pattern and parse each addon
                                string[] addonStrings = arrayContent.Split(new string[] { "},{" }, System.StringSplitOptions.RemoveEmptyEntries);

                                for (int i = 0; i < addonStrings.Length; i++)
                                {
                                    string addonJson = addonStrings[i];
                                    if (!addonJson.StartsWith("{")) addonJson = "{" + addonJson;
                                    if (!addonJson.EndsWith("}")) addonJson = addonJson + "}";

                                    try
                                    {
                                        AddonInfo addon = JsonUtility.FromJson<AddonInfo>(addonJson);
                                        if (addon != null)
                                        {
                                            if (addon.iconColor != null && addon.iconColor.Length >= 3)
                                            {
                                                float r = addon.iconColor[0] / 255f;
                                                float g = addon.iconColor[1] / 255f;
                                                float b = addon.iconColor[2] / 255f;
                                                addon.icon = MakeTexture(new Color(r, g, b));
                                            }
                                            else
                                            {
                                                addon.icon = MakeTexture(Color.gray);
                                            }
                                            availableAddons.Add(addon);
                                        }
                                    }
                                    catch (System.Exception e)
                                    {
                                        Debug.LogError($"Failed to parse individual addon: {e.Message}");
                                    }
                                }

                                if (availableAddons.Count > 0)
                                {
                                    Debug.Log($"Successfully loaded {availableAddons.Count} addons using alternative parsing");
                                    yield break;
                                }
                            }
                        }

                        loadAddonsFailed = true;
                        yield break;
                    }

                    foreach (var addon in list.addons)
                    {
                        if (addon.iconColor != null && addon.iconColor.Length >= 3)
                        {
                            float r = addon.iconColor[0] / 255f;
                            float g = addon.iconColor[1] / 255f;
                            float b = addon.iconColor[2] / 255f;
                            addon.icon = MakeTexture(new Color(r, g, b));
                        }
                        else
                        {
                            addon.icon = MakeTexture(Color.gray);
                        }
                        availableAddons.Add(addon);
                    }

                    Debug.Log($"Successfully loaded {availableAddons.Count} addons");
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"Exception while parsing addons: {e.Message}");
                    loadAddonsFailed = true;
                }
            }
            else
            {
                Debug.LogError("Failed to load addons: " + www.error);
                loadAddonsFailed = true;
            }
        }


        public void OnGUI()
        {
            if (!menuEnabled) return;

            if (infoStyle == null || headerStyle == null || categoryStyle == null || itemButtonStyle == null || utilityButtonStyle == null || tabButtonStyle == null)
            {
                InitializeStyles();
            }

            // Darken the background
            GUI.Box(new Rect(0, 0, Screen.width, Screen.height), "", new GUIStyle()
            {
                normal = { background = MakeTexture(new Color(0, 0, 0, 0.8f)) }
            });

            // Main container
            GUI.Box(new Rect(20, 20, Screen.width - 40, Screen.height - 40), "", new GUIStyle(GUI.skin.box));

            // Header
            GUI.Label(new Rect(20, 30, Screen.width - 40, 30), "GPhys Spawn Menu", headerStyle);

            // Tab buttons
            DrawTabButtons();

            // Main content area
            GUI.Box(new Rect(40, 70, Screen.width - 80, Screen.height - 180), "", new GUIStyle(GUI.skin.box));

            // Display the current tab content
            if (currentTab == MenuTab.Spawnables)
            {
                GUI.Label(new Rect(50, 75, 200, 25), "Spawnables", categoryStyle);
                DrawSpawnablesContent();
            }
            else
            {
                GUI.Label(new Rect(50, 75, 200, 25), "Addons", categoryStyle);
                DrawAddonsContent();
            }

            // Utilities section (always visible)
            GUI.Box(new Rect(40, Screen.height - 100, Screen.width - 80, 60), "", new GUIStyle(GUI.skin.box));
            GUI.Label(new Rect(50, Screen.height - 95, 200, 25), "Utilities", categoryStyle);

            DrawUtilityButtons();

            // Display scent information
            Vector3 scentPos = GorillaTagger.Instance.offlineVRRig.bodyTransform.position;
            ScentManager.GetScentFromPosition(scentPos, int.MaxValue, out ScentManager.Scent scent);
            ScentManager.GetScentFromPosition(scentPos, 15f, out ScentManager.Scent scentc);

            string scentText = scent != null
                ? $"<b>Strongest Scent:</b> {scent.ScentKind}\n<b>Strength:</b> {scent.Strength}"
                : "No scent found";

            if (scentc != null)
            {
                scentText += $"\n<b>Closest Scent:</b> {scentc.ScentKind}\n<b>Strength:</b> {scentc.Strength}";
            }

            GUI.Label(new Rect(Screen.width - 250, Screen.height - 100, 200, 60), scentText, infoStyle);

            // Run plugin GUI methods
            customPlugins.ForEach(plugin => plugin.OnGUI());
        }

        private void DrawTabButtons()
        {
            int tabWidth = 150;
            int tabsAreaWidth = tabWidth * 2 + 10;
            int startX = (Screen.width - tabsAreaWidth) / 2;

            GUIStyle activeTabStyle = new GUIStyle(tabButtonStyle);
            activeTabStyle.normal.background = MakeTexture(new Color(0.6f, 0.6f, 0.6f));

            if (GUI.Button(new Rect(startX, 65, tabWidth, 30), "Spawnables",
                currentTab == MenuTab.Spawnables ? activeTabStyle : tabButtonStyle))
            {
                currentTab = MenuTab.Spawnables;
            }

            if (GUI.Button(new Rect(startX + tabWidth + 10, 65, tabWidth, 30), "Addons",
                currentTab == MenuTab.Addons ? activeTabStyle : tabButtonStyle))
            {
                currentTab = MenuTab.Addons;
            }
        }

        private void DrawSpawnablesContent()
        {
            // Scrollable area for spawnables
            Rect viewRect = new Rect(50, 110, Screen.width - 100, Screen.height - 200);
            Rect contentRect = new Rect(0, 0, Screen.width - 120, 400);

            spawnablesScrollPosition = GUI.BeginScrollView(viewRect, spawnablesScrollPosition, contentRect);

            DrawSpawnableButtons();

            GUI.EndScrollView();
        }

        private void DrawAddonsContent()
        {
            // Scrollable area for addons
            Rect viewRect = new Rect(50, 110, Screen.width - 100, Screen.height - 200);
            Rect contentRect = new Rect(0, 0, Screen.width - 120, 800);

            addonsScrollPosition = GUI.BeginScrollView(viewRect, addonsScrollPosition, contentRect);

            DrawAddonListAsync();

            GUI.EndScrollView();
        }

        private async Task DrawAddonListAsync()
        {
            int buttonWidth = 150;
            int buttonHeight = 150;
            int margin = 20;
            int buttonsPerRow = Mathf.FloorToInt((Screen.width - 120) / (buttonWidth + margin));

            // Ensure we have sample addons
            if (availableAddons.Count == 0)
            {
                LoadSampleAddons();
            }

            for (int i = 0; i < availableAddons.Count; i++)
            {
                AddonInfo addon = availableAddons[i];
                int column = i % buttonsPerRow;
                int row = i / buttonsPerRow;

                int x = column * (buttonWidth + margin);
                int y = row * (buttonHeight + margin);

                // Draw addon button with icon
                if (GUI.Button(new Rect(x, y, buttonWidth, buttonHeight),
                    new GUIContent(addon.icon), addonButtonStyle))
                {
                    // Show addon details or install/uninstall
                    Debug.Log($"Selected addon: {addon.name}");
                    if (addon.isInstalled)
                    {
                        Debug.Log($"Addon {addon.name} is already installed.");
                    }
                    else
                    {
                        Debug.Log($"Installing addon: {addon.name}");
                        // Here you would implement the installation logic
                        try
                        {
                            // Download the addon file (assuming downloadPath is a direct link to a .dll or .zip)
                            string downloadUrl = addon.downloadPath;
                            string pluginsDir = Path.Combine(Paths.PluginPath, "GPhysPlugins");
                            if (!Directory.Exists(pluginsDir))
                                Directory.CreateDirectory(pluginsDir);

                            string fileName = Path.GetFileName(new Uri(downloadUrl).LocalPath);
                            string destPath = Path.Combine(pluginsDir, fileName);

                            Debug.Log(addon.downloadPath);

                            using (UnityWebRequest req = UnityWebRequest.Get(downloadUrl))
                            {
                                var op = req.SendWebRequest();
                                while (!op.isDone)
                                    await Task.Yield();

                                if (req.result == UnityWebRequest.Result.Success)
                                {
                                    File.WriteAllBytes(destPath, req.downloadHandler.data);
                                    Debug.Log($"Downloaded addon to {destPath}");

                                    // Optionally, reload plugins (or prompt user to restart)
                                    PluginLoader.LoadPluginsFromDirectory(pluginsDir, this);
                                    addon.isInstalled = true;
                                }
                                else
                                {
                                    Debug.LogError($"Failed to download addon: {req.error}");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.LogError($"Addon installation failed: {ex.Message}");
                        }
                    }
                }

                // Draw addon name and author below the button
                Rect labelRect = new Rect(x, y + buttonHeight - 40, buttonWidth, 20);
                GUI.Label(labelRect, $"{addon.name}", new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = Color.white }
                });

                Rect authorRect = new Rect(x, y + buttonHeight - 20, buttonWidth, 20);
                GUI.Label(authorRect, $"by {addon.author}", new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 12,
                    normal = { textColor = Color.white }
                });

                // Status indicator (installed or not)
                Color statusColor = addon.isInstalled ? Color.green : Color.gray;
                GUI.Box(new Rect(x + buttonWidth - 20, y + 5, 15, 15), "", new GUIStyle(GUI.skin.box)
                {
                    normal = { background = MakeTexture(statusColor) }
                });
            }
        }
        private void DrawSpawnableButtons()
        {
            Vector3 basePos = GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0, 0.4f, 0);

            int buttonWidth = 100;
            int buttonHeight = 100;
            int buttonsPerRow = Mathf.FloorToInt((Screen.width - 120) / (buttonWidth + 10));

            int currentIndex = 0;

            // Objects with spawn functions
            DrawImageButton("Template", currentIndex++, 0, () => SpawnPhysicObject(PhysicPrefabs[0], basePos, Quaternion.identity));
            DrawImageButton("Barrel", currentIndex++, 0, () => SpawnPhysicObject(PhysicPrefabs[1], basePos, Quaternion.identity));
            DrawImageButton("PhysGun", currentIndex++, 0, () => SpawnPhysGun(basePos, Quaternion.identity));
            DrawImageButton("Bomb", currentIndex++, 0, () => SpawnBomb(basePos, Quaternion.identity));
            DrawImageButton("ToolGun", currentIndex++, 0, () => SpawnToolGun(basePos, Quaternion.identity));
            DrawImageButton("Headcrab", currentIndex++, 0, () => SpawnHeadcrab(basePos, Quaternion.identity));
            DrawImageButton("Houndeye", currentIndex++, 0, () => SpawnHoundeye(basePos, Quaternion.identity));
            DrawImageButton("BullSquid", currentIndex++, 0, () => SpawnBullSquid(basePos, Quaternion.identity));
            DrawImageButton("Airboat", currentIndex++, 0, () => SpawnAirboat(basePos, Quaternion.identity));
            DrawImageButton("PetRock", currentIndex++, 0, () => SpawnPetRock(basePos, Quaternion.identity));
            DrawImageButton("ScoutCar", currentIndex++, 0, () => SpawnScoutCar(basePos, Quaternion.identity));
            DrawImageButton("Pistol", currentIndex++, 0, () => SpawnPistol(basePos, Quaternion.identity));
            DrawImageButton("RocketLauncher", currentIndex++, 0, () => SpawnRocketLauncher(basePos, Quaternion.identity));
            DrawImageButton("SCP173", currentIndex++, 0, () => SpawnSCP173(basePos + new Vector3(0, 0, 3), Quaternion.identity));
            DrawImageButton("SCP096", currentIndex++, 0, () => SpawnSCP096(basePos + new Vector3(0, 0, 3), Quaternion.identity));
            DrawImageButton("Magnet", currentIndex++, 0, () => SpawnMagnet(basePos + new Vector3(0, 8.6f, 0), Quaternion.identity));
            DrawImageButton("StasisCannon", currentIndex++, 0, () => SpawnStasisCannon(basePos, Quaternion.identity));
            DrawImageButton("Barnacle", currentIndex++, 0, () =>
            {
                Vector3 origin = basePos + new Vector3(0, 0, 2);
                Vector3 direction = Vector3.up;
                float maxDistance = 100f;
                int layerMask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
                if (Physics.Raycast(origin, direction, out RaycastHit hit, maxDistance, layerMask))
                {
                    SpawnBarnacle(hit.point, Quaternion.identity, BarnacleType.Default);
                }
                else
                {
                    Debug.LogWarning("No valid surface found above player to spawn Barnacle.");
                }
            });
            /*DrawImageButton("Fast Barnacle", 18, 0, () =>
            {
                Vector3 origin = basePos + new Vector3(0, 0, 2);
                Vector3 direction = Vector3.up;
                float maxDistance = 100f;
                int layerMask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
                if (Physics.Raycast(origin, direction, out RaycastHit hit, maxDistance, layerMask))
                {
                    SpawnBarnacle(hit.point, Quaternion.identity, BarnacleType.FastBarnacle);
                }
                else
                {
                    Debug.LogWarning("No valid surface found above player to spawn Barnacle.");
                }
            });*/
            foreach (var customSpawnable in customSpawnables)
            {
                string spawnableName = customSpawnable.Key;
                DrawImageButton(spawnableName, currentIndex++, 0, () => SpawnCustomObject(spawnableName, basePos, Quaternion.identity));
            }
        }

        private void DrawUtilityButtons()
        {
            int buttonWidth = 150;
            int buttonCount = 7;
            int totalWidth = buttonWidth * buttonCount + 10 * (buttonCount - 1);
            int startX = (Screen.width - totalWidth) / 2;
            int y = Screen.height - 80;

            if (GUI.Button(new Rect(startX, y, buttonWidth, 30), "Kill Player", utilityButtonStyle))
            {
                if (GTHealth.Instance != null)
                {
                    try { GTHealth.Instance.Damage(1000f); }
                    catch (Exception e) { Debug.LogError($"Failed to kill player: {e.Message}"); }
                }
                else
                {
                    Debug.LogWarning("Cannot kill player: GTHealth.Instance is null");
                }
            }

            if (GUI.Button(new Rect(startX + buttonWidth + 10, y, buttonWidth, 30), "Test Campaign", utilityButtonStyle))
            {
                CampaignManager.EnterCampaignMode();
            }

            if (GUI.Button(new Rect(startX + (buttonWidth + 10) * 2, y, buttonWidth, 30), "Exit Campaign", utilityButtonStyle))
            {
                CampaignManager.ExitCampaignMode();
            }

            if (GUI.Button(new Rect(startX + (buttonWidth + 10) * 3, y, buttonWidth, 30), "Spawn Gibs", utilityButtonStyle))
            {
                GibSystem.SpawnGib("GorillaGib", GorillaTagger.Instance.offlineVRRig.bodyTransform.position, Quaternion.identity);
            }

            if (GUI.Button(new Rect(startX + (buttonWidth + 10) * 4, y, buttonWidth, 30), "Explosion Gibs", utilityButtonStyle))
            {
                GibSystem.SpawnGibExplosion("GorillaGib", GorillaTagger.Instance.offlineVRRig.bodyTransform.position, 5, 15, 10);
            }

            if (GUI.Button(new Rect(startX + (buttonWidth + 10) * 5, y, buttonWidth, 30), "Play Horror Sound", utilityButtonStyle))
            {
                HorrorSoundManager.PlayHorror(UnityEngine.Random.Range(0, horrorSFX.Length));
            }

            if (GUI.Button(new Rect(startX + (buttonWidth + 10) * 6, y, buttonWidth, 30), "Spooky Map", utilityButtonStyle))
            {
                MapEffects.SetTime(-2500);
            }

            if (GUI.Button(new Rect(startX + (buttonWidth + 10) * 7, y, buttonWidth, 30), "Cleanup", utilityButtonStyle))
            {
                Cleanup();
            }
        }

        private void DrawImageButton(string name, int index, int row, Action action)
        {
            int buttonWidth = 100;
            int buttonHeight = 100;
            int margin = 10;
            int buttonsPerRow = Mathf.FloorToInt((Screen.width - 120) / (buttonWidth + margin));

            int column = index % buttonsPerRow;
            row = index / buttonsPerRow;

            int x = column * (buttonWidth + margin);
            int y = row * (buttonHeight + margin);

            Texture2D icon = null;
            if (iconDictionary.TryGetValue(name, out icon) && icon == null)
            {
                // If we don't have an icon, use default
                icon = MakeTexture(Color.gray);
            }

            GUIContent content = new GUIContent(name, icon);

            if (GUI.Button(new Rect(x, y, buttonWidth, buttonHeight), content, itemButtonStyle))
            {
                action();
            }
        }
        private Texture2D MakeTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }

        #endregion
        // You survived.

        #region Helpers
        public static Vector2 GetJoystickAxis(bool left)
        {
            if (playerOnSteam)
            {
                return left ? SteamVR_Actions.gorillaTag_LeftJoystick2DAxis.GetAxis(left ? SteamVR_Input_Sources.LeftHand : SteamVR_Input_Sources.RightHand) : SteamVR_Actions.gorillaTag_RightJoystick2DAxis.GetAxis(left ? SteamVR_Input_Sources.LeftHand : SteamVR_Input_Sources.RightHand);
            }
            Vector2 Joystick = default;
            if(left)
                ControllerInputPoller.instance.leftControllerDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Joystick);
            else
                ControllerInputPoller.instance.rightControllerDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Joystick);
            return Joystick;
        }
        #endregion

        #region Callbacks
        public void OnSceneLoaded(Scene scene, LoadSceneMode mode) => UpdateWaterVols(); 
        #endregion
    }

    public class PluginInfo
    {
        internal const string
            GUID = "Steve.GPhys",      
            Name = "GPhys",      
            Version = "0.1";      
    }
}
