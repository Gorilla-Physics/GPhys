using System;
using BepInEx; 
using Photon.Pun;
using UnityEngine;
using ABUtils.Utils;
using System.Threading.Tasks;
using System.Collections.Generic;
using GPhys.Types;
using TMPro;
using GPhys.Types.Networking;
using CSCore;
using Valve.VR.InteractionSystem;
using GorillaLocomotion.Swimming;
using UnityEngine.SceneManagement;
using GorillaLocomotion;

namespace GPhys
{
    [BepInDependency("Steve.ABUtils")]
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

        public List<GameObject> allPrefabs { get; private set; } = new List<GameObject>();
        public List<GameObject> createdObjects { get; private set; } = new List<GameObject>();
        public List<GPhysWaterVolume> allWaterVolumes { get; private set; } = new List<GPhysWaterVolume>();

        #endregion
        #region Varibles & Enums
        public enum ObjectType
        {
            PhysicObject,
            PhysGun,
        }
        public Version currentVersion => new Version(PluginInfo.Version);          
        #endregion
        #region Tests
        public bool onGUITest = true;
        #endregion
        #region Networking
        private const byte SPAWN_OBJECT_EVENT = 71;
        private const byte DESTROY_OBJECT_EVENT = 72;
        private const byte UPDATE_TRANSFORM_EVENT = 73;
        private const byte PHYSICS_INTERACTION_EVENT = 74;

        private Dictionary<int, GameObject> networkedObjects = new Dictionary<int, GameObject>();
        #endregion
        #endregion
        #region Initialization
        public void Start() => GorillaTagger.OnPlayerSpawned(Init);

        public void Init()
        {
            Instance = this;
            _ = Init_Async();
        }

        public async Task Init_Async()
        {
            AssetBundle = await ABUtils.Utils.Server.Memory.ABUtilsServer_Memory.LoadAssetBundleFromServerAsync("https://quantumleapstudios.org/gt_bundles/gphys");
            if (AssetBundle == null)
            {
                Debug.LogError("Failed to load GPhys asset bundle.");
                return;
            }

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

            BullSquidspitSound = AssetBundle.LoadAsset<AudioClip>("bc_acid1");
            BullSquidbiteSound = AssetBundle.LoadAsset<AudioClip>("bc_spithit3");

            SpawnSFX = AssetBundle.LoadAsset<AudioClip>("airboat_gun_lastshot2");
            boomSFX = AssetBundle.LoadAsset<AudioClip>("explosion-42132");
            Debug.Log("Loaded audio clips successfully.");
            #endregion

            #region Load Prefabs
            PhysicPrefabs.Add(AssetBundle.LoadAsset<GameObject>("Template"));
            PhysGunPrefab = AssetBundle.LoadAsset<GameObject>("PhysGun_P");
            BombPrefab = AssetBundle.LoadAsset<GameObject>("Bomb_P");
            ToolGunPrefab = AssetBundle.LoadAsset<GameObject>("ToolGun_P");
            HeadcrabPrefab = AssetBundle.LoadAsset<GameObject>("Headcrab_P");
            HoundeyePrefab = AssetBundle.LoadAsset<GameObject>("Houndeye_P");
            BullsquidPrefab = AssetBundle.LoadAsset<GameObject>("Bullsquid_P");
            HawkTuahPrefab = AssetBundle.LoadAsset<GameObject>("HawkTuah_P"); // used by bullsquid for acid spit
            AirboatPrefab = AssetBundle.LoadAsset<GameObject>("Airboat_P");

            allPrefabs.AddRange(PhysicPrefabs);
            allPrefabs.Add(PhysGunPrefab);
            allPrefabs.Add(BombPrefab);
            allPrefabs.Add(HeadcrabPrefab);
            allPrefabs.Add(HoundeyePrefab);
            allPrefabs.Add(BullsquidPrefab);
            allPrefabs.Add(AirboatPrefab);
            Debug.Log($"Loaded {PhysicPrefabs.Count} physic prefabs and Phys Gun prefab successfully.");
            #endregion

            UpdateWaterVols();
            SceneManager.sceneLoaded += OnSceneLoaded;

            Debug.Log("GPhys plugin initialized successfully.");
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
            physicObject.AddComponent<Types.PhysicObject>();
            physicObject.GetComponent<Types.PhysicObject>().source = physicObject.GetComponent<AudioSource>();
            physicObject.GetComponent<Types.PhysicObject>().rb = physicObject.GetComponent<Rigidbody>();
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
            physGun.AddComponent<Types.PhysGun>();
            physGun.GetComponent<Types.PhysGun>().gunPoint = physGun.transform.GetChild(1);
            physGun.GetComponent<Types.PhysGun>().lineRenderer = physGun.GetComponentInChildren<LineRenderer>();
            physGun.AddComponent<Types.DevHoldable>();
            physGun.GetComponent<Types.PhysGun>().sfxSource = physGun.GetComponent<AudioSource>();
            AudioSource source = physGun.GetComponent<Types.PhysGun>().loopsfxSource = physGun.AddComponent<AudioSource>();
            source.clip = PhysGunSFX[8];        
            source.loop = true;
            physGun.GetComponent<Types.PhysGun>().launchParticles = physGun.transform.GetChild(1).GetChild(0).GetChild(0).gameObject.GetComponent<ParticleSystem>();
            physGun.layer = 18;
            IgnoreObject(physGun.GetComponents<Collider>()[0]);
            IgnoreObject(physGun.GetComponents<Collider>()[1]);
            Debug.Log("Spawned Phys Gun");

            createdObjects.Add(physGun);
        }

        public void SpawnToolGun(Vector3 position, Quaternion rotation)
        {
            GameObject toolGun = Instantiate(ToolGunPrefab, position, rotation);
            if (toolGun == null)
            {
                Debug.LogError("Failed to instantiate Tool Gun.");
                return;
            }
            toolGun.AddComponent<Types.ToolGun>();
            toolGun.GetComponent<Types.ToolGun>().gunPoint = toolGun.transform.GetChild(1);
            toolGun.GetComponent<Types.ToolGun>().lineRenderer = toolGun.GetComponentInChildren<LineRenderer>();
            toolGun.AddComponent<Types.DevHoldable>();
            toolGun.GetComponent<Types.ToolGun>().sfxSource = toolGun.GetComponent<AudioSource>();
            toolGun.GetComponent<Types.ToolGun>().spawnParticle = toolGun.transform.GetChild(1).GetChild(0).GetChild(0).gameObject.GetComponent<ParticleSystem>();
            toolGun.GetComponent<Types.ToolGun>().objectTypeText = toolGun.GetComponentInChildren<TextMeshProUGUI>();
            toolGun.layer = 18;
            IgnoreObject(toolGun.GetComponents<Collider>()[0]);
            IgnoreObject(toolGun.GetComponents<Collider>()[1]);
            Debug.Log("Spawned Tool Gun");

            createdObjects.Add(toolGun);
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

            var airboatController = airboat.AddComponent<Types.AirboatController>();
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

        public void SpawnBomb(Vector3 position, Quaternion rotation)
        {
            GameObject bomb = Instantiate(BombPrefab, position, rotation);
            if (bomb == null)
            {
                Debug.LogError("Failed to instantiate Bomb.");
                return;
            }
            bomb.AddComponent<Types.ExplosiveObject>();
            bomb.AddComponent<Types.DevHoldable>();
            bomb.GetComponent<Types.ExplosiveObject>().source = bomb.transform.GetChild(0).gameObject.GetComponent<AudioSource>();
            bomb.GetComponent<Types.ExplosiveObject>().rb = bomb.GetComponent<Rigidbody>();
            bomb.GetComponent<Types.ExplosiveObject>().effect = bomb.transform.GetChild(0).gameObject.GetComponent<ParticleSystem>();
            bomb.AddComponent<Types.PhysicObject>();
            bomb.GetComponent<Types.PhysicObject>().source = bomb.AddComponent<AudioSource>();
            bomb.GetComponent<Types.PhysicObject>().rb = bomb.GetComponent<Rigidbody>();
            IgnoreObject(bomb.GetComponents<Collider>()[0]);
            IgnoreObject(bomb.GetComponents<Collider>()[1]);
            Debug.Log($"Spawned Bomb: {bomb.name} at {position}");

            createdObjects.Add(bomb);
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

            Types.HeadcrabAI ai = headcrab.AddComponent<Types.HeadcrabAI>();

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

            Types.Houndeye ai = houndeye.AddComponent<Types.Houndeye>();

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

            Types.BullSquid ai = bullSquid.AddComponent<Types.BullSquid>();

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

        public void IgnoreAllPlayerColliders(GameObject playerObject, Collider airboatCollider)
        {
            if (playerObject == null || airboatCollider == null)
                return;

            Collider[] playerColliders = playerObject.GetComponentsInChildren<Collider>(true);
            foreach (var playerCol in playerColliders)
            {
                Physics.IgnoreCollision(playerCol, airboatCollider, true);
                Debug.Log($"Ignored collision between {playerCol.name} and {airboatCollider.name}");
            }
        }

        public void IgnoreObject(Collider col, Collider col2 = null)
        {
            if (col == null)
            {
                Debug.LogError("Collider is null. Cannot ignore object.");
                return;
            }

            if (col2 == null)
            {
                Physics.IgnoreCollision(GorillaTagger.Instance.bodyCollider, col, true);
                Physics.IgnoreCollision(GorillaTagger.Instance.headCollider, col, true);
                Debug.Log($"Ignored collision with {col.name}");
            }
            else
            {
                Physics.IgnoreCollision(col, col2, true);
                Debug.Log($"Ignored collision between {col.name} and {col2.name}");
            }
        }

        #endregion

        #region Tests
        public void OnGUI()
        {
            if (!onGUITest) return;
            GUILayout.BeginArea(new Rect(10, 10, 200, 700));
            GUILayout.Label("GPhys Test Menu");
            if (GUILayout.Button("Spawn Physic Object"))
            {
                SpawnPhysicObject(PhysicPrefabs[0], GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0, 0.4f, 0), Quaternion.identity);
            }
            if (GUILayout.Button("Spawn Phys Gun"))
            {
                SpawnPhysGun(GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0, 0.4f, 0), Quaternion.identity);
            }
            if (GUILayout.Button("Spawn Bomb"))
            {
                SpawnBomb(GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0, 0.4f, 0), Quaternion.identity);
            }
            if (GUILayout.Button("Spawn Tool Gun"))
            {
                SpawnToolGun(GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0, 0.4f, 0), Quaternion.identity);
            }
            if (GUILayout.Button("Spawn Headcrab"))
            {
                SpawnHeadcrab(GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0, 0.4f, 0), Quaternion.identity);
            }
            if (GUILayout.Button("Spawn Houndeye"))
            {
                SpawnHoundeye(GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0, 0.4f, 0), Quaternion.identity);
            }
            if (GUILayout.Button("Spawn BullSquid"))
            {
                SpawnBullSquid(GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0, 0.4f, 0), Quaternion.identity);
            }
            if (GUILayout.Button("Spawn Airboat"))
            {
                SpawnAirboat(GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0, 0.4f, 0), Quaternion.identity);
            }
            if (GUILayout.Button("Cleanup"))
            {
                createdObjects.ForEach(GameObject.Destroy);
            }
            GUILayout.EndArea();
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
