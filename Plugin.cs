using BepInEx;
using BepInEx.Configuration;
using GorillaLocomotion;
using GorillaLocomotion.Swimming;
using GorillaNetworking;
using GorillaTag.Reactions;
using GPhys.Abstracts;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Achievements;
using GPhys.Types.Campaign;
using GPhys.Types.Campaign.Xen.Chapters;
using GPhys.Types.DISRPC.DiscordRPC;
using GPhys.Types.GameModes;
using GPhys.Types.HEVModules;
using GPhys.Types.Networking;
using GPhys.Types.Objects;
using GPhys.Types.Objects.BossNPCs;
using GPhys.Types.Objects.Extensions;
using GPhys.Types.Objects.FishNPCs;
using GPhys.Types.Objects.FlyingNPCs; 
using GPhys.Types.Objects.Healers;
using GPhys.Types.Objects.Insect;
using GPhys.Types.Objects.RaceX;
using GPhys.Types.Objects.RaceX.PitFamily;
using GPhys.Types.Objects.RaceX.ShockFamily;
using GPhys.Types.Objects.RaceX.ShockFamily.Heavy;
using GPhys.Types.Objects.RaceX.StandFamily;
using GPhys.Types.Objects.SCPs;
using GPhys.Types.Objects.Vehicles;
using HarmonyLib;
using Newtonsoft.Json;
using Photon.Pun;
using Photon.Realtime;
using Photon.Voice;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.Pool;
using UnityEngine.SceneManagement;
using UnityEngine.SocialPlatforms;
using UnityEngine.UI;
using Valve.VR;
using Color = UnityEngine.Color;
using Debug = UnityEngine.Debug;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using Plane = GPhys.Types.Objects.Vehicles.Plane;
using Sprite = GPhys.Types.Objects.RaceX.ShockFamily.Sprite;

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

        // this causes huge file size, too bad!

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
        public GameObject HeadcrabPrefab = null;
        public GameObject HeadcrabSlowPrefab = null; // for the slow headcrab, yuh
        public GameObject HeadcrabPoisionPrefab = null; // for the poison headcrab, spooky ass headcrab
        public GameObject HeadcrabBabyPrefab = null;
        public AudioClip[] HeadcrabidleSounds;
        public AudioClip[] HeadcrabattackSounds;
        public AudioClip[] HeadcrabdeathSounds;
        public AudioClip[] HeadcrabSlowidleSounds;
        public AudioClip[] HeadcrabSlowattackSounds;
        public AudioClip[] HeadcrabSlowdeathSounds;
        public AudioClip[] HeadcrabPoisonidleSounds;
        public AudioClip[] HeadcrabPoisonattackSounds;
        public AudioClip[] HeadcrabPoisondeathSounds;
        public GameObject HoundeyePrefab;
        public GameObject HotDogHoundeyePrefab;
        public GameObject KnockbackHoundeyePrefab;
        public GameObject StarvedHoundeyePrefab;
        public AudioClip[] HoundeyeidleSounds;
        public AudioClip[] HoundeyeattackSounds;
        public AudioClip[] HoundeyedeathSounds;
        public AudioClip[] HoundeyechargeSounds;
        public AudioClip[] HoundeyeboomSounds;

        public AudioClip[] HoundeyeAltidleSounds;
        public AudioClip[] HoundeyeAltattackSounds;
        public AudioClip[] HoundeyeAltdeathSounds;
        public AudioClip[] HoundeyeAltchargeSounds;
        public AudioClip[] HoundeyeAltboomSounds;

        public GameObject BullsquidPrefab { get; private set; } = null;
        public GameObject HawkTuahPrefab { get; private set; } = null; // hawk, tuah!

        public AudioClip[] BullSquidgrowlSounds;
        public AudioClip[] BullSquidmovementSounds;
        public AudioClip[] BullSquidroarSounds;
        public AudioClip[] BullSquidDeathsounds;
        public AudioClip[] BullSquidPainSounds;
        public AudioClip BullSquidspitSound;
        public AudioClip BullSquidbiteSound;
        public GameObject AirboatPrefab { get; private set; }
        public AudioClip[] AirboatEngineSounds { get; private set; }
        public AudioClip[] AirboatGunSounds { get; private set; }
        public AudioClip[] MusicClips;
        public AudioSource Music2D;

        public AudioClip[] SuspenceClips;
        public AudioSource Suspence2D;

        public GameObject ScoutCarPrefab;

        public class GPhysObject
        {
            public class Data
            {
                public string NickName;
                public string ObjectType;
            }
            public GameObject Prefab;
            public Action<Vector3, Quaternion> SpawnAction;
            public Action<Vector3>? RaycastedSpawnAction;
            public Func<Vector3, Quaternion, GameObject> SpawnFunc;
            public Data Info;
        }

        public List<GPhysObject> allPrefabs { get; private set; } = new List<GPhysObject>();
        public List<GameObject> createdObjects { get; private set; } = new List<GameObject>();

        public List<GPhysWaterVolume> allWaterVolumes { get; private set; } =
            new List<GPhysWaterVolume>();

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

        public AudioClip[] scp096Sounds { get; private set; } =
            new AudioClip[3]
            {
                null, // 0
                null, // 1
                null, // 2
            };

        public AudioClip[] scp173Sounds { get; private set; } =
            new AudioClip[5] { null, null, null, null, null };

        public AudioClip[] horrorSFX { get; private set; } =
            new AudioClip[21]
            {
                null, // 0
                null, // 1
                null, // 2
                null, // 3
                null, // 4
                null, // 5
                null, // 6
                null, // 7
                null, // 8
                null, // 9
                null, // 10
                null, // 11
                null, // 12
                null, // 13
                null, // 14
                null, // 15
                null, // 16
                null // 17
                ,
                null, // 18
                null, // 19
                null, // 20
            };

        public GameObject StasisCannonPrefab { get; private set; } = null;
        public AudioClip Stasis_Grab { get; private set; } = null;
        public AudioClip Stasis_Freeze { get; private set; } = null;
        public AudioClip Stasis_Unfreeze { get; private set; } = null;

        public AudioSource Horror2D { get; private set; } = null;

        public GameObject SCP173Prefab { get; private set; } = null;

        public GameObject MagnetPrefab { get; private set; } = null;

        public GameObject RocketLauncherPrefab { get; private set; } = null;

        public AudioClip[] RocketLauncherSounds { get; private set; } =
            new AudioClip[2]
            {
                null, // 0 - launch sound
                null, // 1 - explode sound
            };

        public GameObject CumLauncherPrefab { get; private set; } = null; // mortar launcher, just renamed it to be funny

        public AudioClip[] CumLauncherSounds { get; private set; } =
            new AudioClip[1]
            {
                null, // 0 - launch sound
            };

        public GameObject RocketProjectilePrefab { get; private set; } = null;

        public GameObject BarnaclePrefab { get; private set; } = null;
        public AudioClip[] BarnacleidleSounds;
        public AudioClip[] BarnaclealertSounds;
        public AudioClip[] BarnaclechewSounds;
        public AudioClip[] BarnacledeathSounds;

        public Texture2D placeHolder;
        public Texture2D Combinelogo;

        public GameObject ErrorPrefab;
        public Material ErrorMaterial;

        public GameObject GunShipPrefab;
        public AudioClip[] GSengineSounds;
        public AudioClip[] GSmachineGunSounds;
        public AudioClip[] GSalertSounds;

        public GameObject StriderPrefab;
        public AudioClip[] StriderwalkSounds;
        public AudioClip[] StrideralertSounds;
        public AudioClip[] StridercannonSounds;
        public AudioClip[] StriderdamageSounds;
        public AudioClip[] StriderdeathSounds;

        public GameObject JalopyPrefab;

        public GameObject GonarchPrefab;
        public AudioClip[] GonarchfootstepSounds;
        public AudioClip[] GonarchsackSounds;
        public AudioClip[] GonarchdeathSounds;
        public AudioClip[] GonarchattackSounds;
        public AudioClip[] GonarchattackHitSounds;
        public AudioClip[] GonarchbirthSounds;
        public AudioClip[] GonarchalertSounds;
        public AudioClip[] GonarchpainSounds;
        public AudioClip[] GonarchLairSounds;
        public GameObject GonarchFootParticlePrefab;

        public GameObject mortarPrefab;
        public GameObject mortarBoomPrefab;

        public GameObject NihilanthPrefab;
        public AudioClip[] NihilanthattackSounds;
        public AudioClip[] NihilanthzapSounds;
        public AudioClip[] NihilanthrechargeSounds;
        public AudioClip[] NihilanthlaughSounds;
        public AudioClip[] NihilanthpainSounds;
        public AudioClip[] NihilanthdeathSounds;
        public AudioClip[] NihilanthballSounds;
        public GameObject energyBallPrefab;

        public GameObject ScientistPrefab;
        public AudioClip[] ScientistidleSounds;
        public AudioClip[] ScientistpainSounds;
        public AudioClip[] ScientistdeathSounds;
        public AudioClip[] ScientisthealSounds;
        public AudioClip[] ScientistpanicSounds;
        public AudioClip[] ScientistfollowSounds;
        public AudioClip[] ScientiststaySounds;

        public GameObject CityScannerPrefab { get; private set; } = null;
        public AudioClip[] CityScanneridleSounds;
        public AudioClip[] CityScanneralertSounds;
        public AudioClip[] CityScannerflashSounds;
        public AudioClip[] CityScannerdeathSounds;

        public GameObject ManHackPrefab { get; private set; } = null;
        public AudioClip[] ManHackidleSounds;
        public AudioClip[] ManHackalertSounds;
        public AudioClip[] ManHackattackSounds;
        public AudioClip[] ManHackdeathSounds;

        public GameObject AntlionPrefab { get; private set; } = null;
        public AudioClip[] AntlionidleSounds;
        public AudioClip[] AntlionattackSounds;
        public AudioClip[] AntlionchargeSounds;
        public AudioClip[] AntlionemergeSounds;
        public AudioClip[] AntlionburrowSounds;
        public AudioClip[] AntliondeathSounds;
        public AudioClip[] AntlionfootstepSounds;

        public GameObject AntlionGuardPrefab { get; private set; } = null;

        public AudioClip[] AntlionGuardidleSounds;
        public AudioClip[] AntlionGuardroarSounds;
        public AudioClip[] AntlionGuardchargeSounds;
        public AudioClip[] AntlionGuardslamSounds;
        public AudioClip[] AntlionGuardfootstepSounds;
        public AudioClip[] AntlionGuarddeathSounds;

        public GameObject BarneyCalhounPrefab;
        public AudioClip[] BC_greetingSounds;
        public AudioClip[] BC_idleTalkSounds;
        public AudioClip[] BC_followSounds;
        public AudioClip[] BC_attackSounds;
        public AudioClip[] BC_painSounds;
        public AudioClip[] BC_deathSounds;
        public AudioClip[] BC_shootSounds;
        public AudioClip[] BC_angrySounds;

        public AudioClip gibSound;
        public GameObject bloodPrefab;

        public GameObject TurretPrefab;
        public AudioClip[] TurretfireSounds;
        public AudioClip[] TurretpingSounds;
        public AudioClip[] TurretactiveSounds;
        public AudioClip[] TurretdeathSounds;
        public AudioClip[] TurretdeploySounds;
        public AudioClip[] TurretspinUpSounds;
        public AudioClip[] TurretspinDownSounds;
        public AudioClip[] TurretsearchSounds;
        public AudioClip[] TurretalertSounds;

        public GameObject TeleporterPrefab;
        public GameObject TPTPrtedPrefab; // TeleporterPrefab but it doesnt constantly animate
        public AudioClip TeleportSound;

        public GameObject MantaPrefab;
        public AudioClip[] MantaIdleSounds;
        public AudioClip[] MantaAttackSounds;
        public AudioClip[] MantaDeathSounds;

        public GameObject BoidPrefab; // boring because it doesnt have sounds yet im too lazy to make them

        public GameObject XenTreePrefab; // Also known as "Hacker Tree", no sounds because they aren't physically able to make sounds

        // i spelt all these wrong, too lazy to change them
        public GameObject GargauntuaPrefab; // big boi, actually can make sounds so let's do it

        public AudioClip[] GargauntuaidleSounds;
        public AudioClip[] GargauntuaalertSounds;
        public AudioClip[] GargauntuaattackSounds;
        public AudioClip[] GargauntuapainSounds;
        public AudioClip[] GargauntuafootstepSounds;
        public AudioClip[] GargauntuaflameSounds;
        public AudioClip[] GargauntuastompSounds;
        public AudioClip[] GargauntuadeathSounds;

        public GameObject CreditScreen;
        public GameObject IntroScreen;

        public GameObject PlanePrefab;

        public GameObject CrowbarPrefab;

        public GameObject RollerMinePrefab;
        public AudioClip[] RollerMineidleSounds;
        public AudioClip[] RollerMinetauntSounds;
        public AudioClip[] RollerMineshockSounds;
        public AudioClip[] RollerMinewarnSounds;
        public AudioClip[] RollerMinehurtSounds;
        public AudioClip[] RollerMineexplosionSounds;
        public AudioClip RollerMinerollSound;
        public AudioClip RollerMinerollWithSpikesSound;
        public AudioClip RollerMinepingSound;
        public AudioClip RollerMineheldSound;

        public GameObject XenPlantLightPrefab;
        public AudioClip[] XenPlantLightambientSounds;
        public AudioClip[] XenPlantLightactivationSounds;

        public AudioClip gonarchIntro;

        public GameObject XenSporePrefab;
        public GameObject XenSporeSmallPrefab;
        public GameObject XenSporeMediumPrefab;
        public AudioClip[] XenSporeambientSounds;
        public AudioClip[] XenSporedamageSounds;
        public AudioClip[] XenSporereleaseSounds;
        public GameObject XenSporeCloudPrefab;

        public GameObject VortigauntPrefab;
        public AudioClip[] VortigauntidleSounds;
        public AudioClip[] VortigauntalertSounds;
        public AudioClip[] VortigauntattackHitSounds;
        public AudioClip[] VortigauntattackMissSounds;
        public AudioClip[] VortigauntpainSounds;
        public AudioClip[] VortigauntdeathSounds;
        public AudioClip[] VortigauntzapSounds;
        public AudioClip vorticahrge;

        public GameObject VortiGauntChargeEffect;
        public GameObject VortiGauntZapEffect;

        public GameObject TauCannonPrefab;
        public AudioClip[] TauCannonchargeSounds;
        public AudioClip[] TauCannonfireSounds;
        public AudioClip[] TauCannonaftershockSounds;
        public AudioClip TauCannonoverchargeSound;
        public AudioClip TauCannonspinUpSound;

        public GameObject HornetPrefab;
        public GameObject AlienGruntPrefab;
        public AudioClip[] AlienGruntidleSounds;
        public AudioClip[] AlienGruntalertSounds;
        public AudioClip[] AlienGruntattackSounds;
        public AudioClip[] AlienGruntpainSounds;
        public AudioClip[] AlienGruntdeathSounds;
        public AudioClip[] AlienGruntattackHitSounds;
        public AudioClip[] AlienGruntattackMissSounds;
        public AudioClip[] AlienGrunthornetFireSounds;
        public AudioClip[] AlienGruntfootstepSounds;

        public GameObject AlienControllerprefab;
        public AudioClip[] AlienControllerattackSounds;
        public AudioClip[] AlienControlleridleSounds;
        public AudioClip[] AlienControlleralertSounds;
        public AudioClip[] AlienControllerpainSounds;
        public AudioClip[] AlienControllerdeathSounds;
        public GameObject ACenergyBallPrefab;
        public GameObject ACheadBallPrefab;

        public GameObject LongJumpModel;
        public GameObject CosmeticLJ;

        public GameObject ZombiePrefab;
        public GameObject ZombieHEVPrefab;
        public AudioClip[] ZombieattackSounds;
        public AudioClip[] ZombieattackHitSounds;
        public AudioClip[] ZombieattackMissSounds;
        public AudioClip[] ZombieidleSounds;
        public AudioClip[] ZombiealertSounds;
        public AudioClip[] ZombiepainSounds;

        public GameObject IchthyosaurPrefab;
        public AudioClip[] IchthyosauridleSounds;
        public AudioClip[] IchthyosauralertSounds;
        public AudioClip[] IchthyosaurattackSounds;
        public AudioClip[] IchthyosaurbiteSounds;
        public AudioClip[] IchthyosaurpainSounds;
        public AudioClip[] IchthyosaurdeathSounds;

        public GameObject LeechPrefab;
        public AudioClip[] LeechattackSounds;
        public AudioClip[] LeechalertSounds;

        public GameObject ProtozoanPrefab;

        public GameObject ChumtoadPrefab;
        public AudioClip[] ChumtoadidleSounds;
        public AudioClip[] ChumtoadalertSounds;
        public AudioClip[] ChumtoaddeathSounds;

        public GameObject TentaclePrefab;
        public AudioClip[] TentaclealertSounds;
        public AudioClip[] TentaclestrikeSounds;
        public AudioClip[] TentacletapSounds;
        public AudioClip[] TentacleroarSounds;
        public AudioClip[] TentaclesearchSounds;
        public AudioClip[] TentaclemoveSounds;
        public AudioClip[] TentacleambientSounds;

        public GameObject SnarkPrefab;
        public AudioClip[] SnarkhuntSounds;
        public AudioClip[] SnarkbounceSounds;
        public AudioClip SnarkdeploySound;
        public AudioClip SnarkdeathSound;
        public AudioClip SnarkexplosionSound;

        public GameObject SnarkNestPrefab;
        public AudioClip[] SNidleSounds;
        public AudioClip[] SNdeathSound;

        public GameObject BugPrefab;
        public GameObject HairPrefab;

        // ive done it, ive added all of the xen creatures from half life 1!
        // im so proud of myself :3

        public GameObject BatteryPrefab;

        public AudioClip achiveGotten;

        public AudioClip[] hevFailureSounds; // zombie HEV sounds

        public GameObject humanGruntPrefab;
        public AudioClip[] humanGruntidleQuestions;
        public AudioClip[] humanGruntidleAnswers;
        public AudioClip[] humanGruntcheckInSounds;
        public AudioClip[] humanGruntclearSounds;
        public AudioClip[] humanGruntplayerSpottedSounds;
        public AudioClip[] humanGruntalienSpottedSounds;
        public AudioClip[] humanGruntchargingSounds;
        public AudioClip[] humanGrunttauntSounds;
        public AudioClip[] humanGruntcoverSounds;
        public AudioClip[] humanGruntgrenadeThrowSounds;
        public AudioClip[] humanGruntgrenadeWarningSounds;
        public AudioClip[] humanGruntshootSounds;
        public AudioClip[] humanGruntreloadSounds;
        public AudioClip[] humanGruntpainSounds;
        public AudioClip[] humanGruntdeathSounds;
        public AudioClip[] humanGruntfootstepSounds;

        public GameObject GrenadePrefab;

        public static GameObject displacerCannonObject;
        public static GameObject displacerCannonProjectilePrefab;
        public static GameObject displacerCannonBoomPrefab;
        public static Dictionary<string, AudioClip> displacerCannonAudioClips = new Dictionary<string, AudioClip>();

        public GameObject PitdronePrefab;
        public AudioClip[] PitdroneidleSounds;
        public AudioClip[] PitdronecombatIdleSounds;
        public AudioClip[] PitdronealertSounds;
        public AudioClip[] PitdronemeleeAttackSounds;
        public AudioClip[] PitdronerangedAttackSounds;
        public AudioClip[] PitdronepainSounds;
        public AudioClip[] PitdronedeathSounds;
        public AudioClip[] PitdronefootstepSounds;
        public AudioClip PitdroneeatSound;

        public GameObject ShockRoachPrefab;
        public AudioClip[] ShockRoachidleSounds;
        public AudioClip[] ShockRoachalertSounds;
        public AudioClip[] ShockRoachjumpSounds;
        public AudioClip[] ShockRoachattackSounds;
        public AudioClip[] ShockRoachpainSounds;
        public AudioClip[] ShockRoachdeathSounds;
        public AudioClip[] ShockRoachfootstepSounds;

        public GameObject VortigorePrefab;
        public AudioClip[] VortigoreidleSounds;
        public AudioClip[] VortigorealertSounds;
        public AudioClip[] VortigorecommunicateSounds;
        public AudioClip[] VortigoremeleeAttackSounds;
        public AudioClip[] VortigorerangedAttackSounds;
        public AudioClip[] VortigorepainSounds;
        public AudioClip[] VortigoredeathSounds;
        public AudioClip[] VortigorefootstepSounds;
        public GameObject BabyVortigorePrefab;

        public GameObject ShockTrooperPrefab;
        public AudioClip[] STpainSounds;
        public AudioClip[] STdeathSounds;
        public AudioClip[] STattackSounds;
        public AudioClip[] STfireSounds;
        // first AI to not use audioclips and rather the new sentence system!! yay :3

        public GameObject SpritePrefab; // no sounds for the sprite, its a silent killer

        public GameObject PitwormPrefab;
        public AudioClip[] PitwormidleSounds;
        public AudioClip[] PitwormalertSounds;
        public AudioClip[] PitwormmeleeAttackSounds;
        public AudioClip[] PitwormrangedAttackSounds;
        public AudioClip[] PitwormpainSounds;
        public AudioClip[] PitwormdeathSounds;

        public GameObject GenewormPrefab;
        public AudioClip[] GenewormidleSounds;
        public AudioClip[] GenewormalertSounds;
        public AudioClip[] GenewormattackSounds;
        public AudioClip[] GenewormpainSounds;
        public AudioClip[] GenewormdeathSounds;
        public AudioClip GenewormentrySound;
        public AudioClip GenewormeyePainSound;
        public AudioClip GenewormfinalPainSound;
        public AudioClip GenewormfinalPainLoopSound;
        public AudioClip GenewormfinalPainDestroySound;
        public Texture2D GenewormbothEyesOpen;
        public Texture2D GenewormleftEyeClosed;
        public Texture2D GenewormrightEyeClosed;
        public Texture2D GenewormbothEyesClosed;

        public GameObject RoachPrefab;
        public AudioClip[] RoachwalkSounds;
        public AudioClip[] RoachdeathSounds;
        public AudioClip[] RoachsmashSounds;

        public Material vortiGauntShockMat;

        public GameObject ControlSpherePrefab;
        public AudioClip[] ControlSphereidleSounds;
        public AudioClip[] ControlSpherealertSounds;
        public AudioClip[] ControlSphereattackSounds;
        public AudioClip[] ControlSpherepainSounds;
        public AudioClip[] ControlSpheredeathSounds;
        public AudioClip ControlSpheremotorSound;

        public GameObject ArcherPrefab;
        public AudioClip[] ArcheridleSounds;
        public AudioClip[] ArcheralertSounds;
        public AudioClip[] ArcherattackSounds;
        public AudioClip[] ArcherbiteSounds;
        public AudioClip[] ArcherpainSounds;
        public AudioClip[] ArcherdeathSounds;
        public AudioClip ArcherspitSound;

        public GameObject ApachePrefab;
        public GameObject ApacheRocketPrefab;
        public AudioClip[] ApacherotorSounds;
        public AudioClip[] ApachechainGunSounds;
        public AudioClip[] ApacherocketSounds;
        public AudioClip[] ApachealertSounds;
        public AudioClip[] ApachedeathSounds;

        public AudioMixer mainMixer;

        #region Ragdoll Counterparts

        public GameObject ScientistCounterpart;
        public GameObject SlowHeadcrabCounterpart;
        public GameObject BarneyCalhounCounterpart;
        public GameObject HeadcrabCounterpart;
        public GameObject PoisonHeadcrabCounterpart;
        public GameObject BabyHeadcrabCounterpart;
        public GameObject BullsquidCounterpart;
        public GameObject HoundeyeCounterpart;
        public GameObject KBHoundeyeCounterpart;
        public GameObject ZombieCounterpart;
        public GameObject HEVZombieCounterpart;
        public GameObject AntlionCounterpart;
        public GameObject VortigauntCounterpart;
        public GameObject HumanGruntCounterpart;
        public GameObject StriderCounterpart;
        public GameObject PitdroneCounterpart;
        public GameObject ShockRoachCounterpart;
        public GameObject VortigoreCounterpart;
        public GameObject BabyVortigoreCounterpart;
        public GameObject ShockTrooperCounterpart;

        #endregion Ragdoll Counterparts

        #endregion Assets & Prefabs

        #region Campaign Assets & Prefabs

        public AssetBundle ScenesBundle { get; private set; } = null;
        public string[] scenePaths;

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
        private static bool playerOnSteam;
        public bool didAcceptTOS = false;

        #endregion Varibles & Enums

        #region Tests

        public bool onGUITest = true;

        #endregion Tests

        #region Networking


        // never gonna use this lmao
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

        public Dictionary<string, Func<Vector3, Quaternion, GameObject>> customSpawnables =
            new Dictionary<string, Func<Vector3, Quaternion, GameObject>>();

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
            AcidSpit = 8,
        }

        private Dictionary<int, GameObject> networkedObjects = new Dictionary<int, GameObject>();
        private int nextNetworkId = 0;

        #endregion Networking

        #endregion Fields
        #region Config Values

        public static ConfigEntry<bool> HavePropKey { get; private set; } // If disabled, it will not have the Photon Custom Prop for GPhys.
        public static ConfigEntry<HealthType> HealthDisplayType { get; private set; } // How the health is displayed on the HUD.

        //public static ConfigEntry<bool> CityScannerTakePhoto { get; private set; } // If enabled, when the city scanner takes a photo, it will actually save it to the player's CityScanner folder in the bepinex folder.
        public static ConfigEntry<string> CityScannerWebhook { get; private set; } // If set, the city scanner will send a webhook to the specified URL when it takes a photo. (discord normally)

        public static ConfigEntry<RocketDirType> RocketLauncherDirType { get; private set; } // If the rocket launcher should follow the rotation of the head or the hand
        public static ConfigEntry<bool> ShouldUseCaptions { get; private set; } // pretty obvious, innit
        public static ConfigEntry<bool> ToolgunVoiceCommands { get; private set; } // if true, you can use voice commands with the toolgun
        public static ConfigEntry<bool> VehicleHeadRotation { get; private set; } // if false, the player will not rotate with vehicles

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

        // this sucks, but I don't care
        public static List<string> SpawnedGNPCs = new List<string>() { };

        public static List<GNPC> SpawnedGNPCs_GNPCType = new List<GNPC>() { };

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

        public static ABUtilsServer_Memory.AssetBundleInfo currentBundleInfo;

        public CFGParser configParser;

        private static extern bool IsGenuineWindows();
        #endregion
        #region Initialization

        public void Start() => GorillaTagger.OnPlayerSpawned(Init); // this is the first method called when the player spawns, idk why gtag made it a method and not an event

        public void Init()
        {
            Debug.Log("GPhys plugin initializing..."); // initializing my ass
            Instance = this;
            _ = Init_Async();
        }

        public async Task Init_Async()
        {
            Debug.Log("Initializing GPhys plugin...");

            try
            {
                HarmonyPatches.ApplyHarmonyPatches();
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to apply Harmony patches: {e.Message}");
            }

            // removes a terrible mod called console
            // basically what it does is give admins the ability to use fun tools on people
            // but now its just full of powertripping losers
            // so yeah, bye bye
            var o = GameObject.Find("goldentrophy_Console");
            if (o)
                Destroy(o);

            {
                try
                {
                    playerCountManager = new PlayerCountManager(
                        "https://quantumleapstudios.org/gphys_serv/playercount.php"
                    );
                    playerCountManager?.Start();
                    Application.quitting += () =>
                    {
                        playerCountManager?.Stop();
                    };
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
                    if (AssetBundle != null)
                    {
                        LoadingScreen.UpdateLoadingText(
                            $"AssetBundle loaded in {result.estimatedSeconds:F2}s."
                        );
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

                //var allAssets = AssetBundle.LoadAllAssets();

                try
                {
                    GNPC.GlobalGorillaTransform = Camera.main.transform; // will replace later, but for right now it should work

                    #region Load Error Prefab And Material (VERY IMPORTANT!!!)

                    ErrorPrefab = AssetBundle.LoadAsset<GameObject>("ERROR_P");
                    ErrorMaterial = AssetBundle.LoadAsset<Material>("Mat_null");

                    #endregion Load Error Prefab And Material (VERY IMPORTANT!!!)

                    Combinelogo = AssetBundle.LoadAsset<Texture2D>("Combine_main_symbol");

                    mainMixer = AssetBundle.LoadAsset<AudioMixer>("MainMixer");

                    // oh dear

                    #region Load Audio

                    HitSFX[0] = AssetBundle.LoadAsset<AudioClip>(
                        "Hollywoodedge,_Bullet_Hits_Glass_Med_FS026201"
                    );
                    HitSFX[1] = AssetBundle.LoadAsset<AudioClip>(
                        "Hollywoodedge,_Bullet_Hits_Glass_Med_FS026202"
                    );
                    HitSFX[2] = AssetBundle.LoadAsset<AudioClip>(
                        "Hollywoodedge,_Bullet_Hits_Glass_Med_FS026203"
                    );
                    HitSFX[3] = AssetBundle.LoadAsset<AudioClip>(
                        "Hollywoodedge,_Bullet_Hits_Glass_Med_FS026204"
                    );
                    TeleportSound = AssetBundle.LoadAsset<AudioClip>("beamstart14");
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
                    gonarchIntro = AssetBundle.LoadAsset<AudioClip>("gon_introduction");
                    HeadcrabidleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("hc_idle1"),
                    AssetBundle.LoadAsset<AudioClip>("hc_idle2"),
                    AssetBundle.LoadAsset<AudioClip>("hc_idle3"),
                    AssetBundle.LoadAsset<AudioClip>("hc_idle4"),
                    AssetBundle.LoadAsset<AudioClip>("hc_idle5"),
                    };
                    HeadcrabattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("hc_headbite"),
                    AssetBundle.LoadAsset<AudioClip>("hc_attack2"),
                    AssetBundle.LoadAsset<AudioClip>("hc_attack3"),
                    };
                    HeadcrabdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("hc_die1"),
                    AssetBundle.LoadAsset<AudioClip>("hc_die2"),
                    };
                    HeadcrabSlowidleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_01"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_02"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_03"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_04"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_05"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_06"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_07"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_08"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_09"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_10"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_11"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_12"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_13"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_14"),
                    AssetBundle.LoadAsset<AudioClip>("idle_chirp_15"),
                    AssetBundle.LoadAsset<AudioClip>("attack_warning_growl_01"),
                    AssetBundle.LoadAsset<AudioClip>("attack_warning_growl_02"),
                    AssetBundle.LoadAsset<AudioClip>("attack_warning_growl_03"),
                    AssetBundle.LoadAsset<AudioClip>("burrow_in_grunt"),
                    };
                    HeadcrabSlowattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("bold_hiss_01"),
                    AssetBundle.LoadAsset<AudioClip>("bold_hiss_02"),
                    AssetBundle.LoadAsset<AudioClip>("alerted_01"),
                    AssetBundle.LoadAsset<AudioClip>("alerted_02"),
                    AssetBundle.LoadAsset<AudioClip>("attack_grunt_01"),
                    };
                    HeadcrabSlowdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("elevator_drown_gargle"),
                    };
                    HeadcrabPoisonidleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("ph_idle1"),
                    AssetBundle.LoadAsset<AudioClip>("ph_idle2"),
                    AssetBundle.LoadAsset<AudioClip>("ph_idle3"),
                    AssetBundle.LoadAsset<AudioClip>("ph_talk1"),
                    AssetBundle.LoadAsset<AudioClip>("ph_talk2"),
                    AssetBundle.LoadAsset<AudioClip>("ph_talk3"),
                    AssetBundle.LoadAsset<AudioClip>("ph_warning1"),
                    AssetBundle.LoadAsset<AudioClip>("ph_warning2"),
                    AssetBundle.LoadAsset<AudioClip>("ph_warning3"),
                    };
                    HeadcrabPoisonattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("ph_scream1"),
                    AssetBundle.LoadAsset<AudioClip>("ph_scream2"),
                    AssetBundle.LoadAsset<AudioClip>("ph_scream3"),
                    };
                    HeadcrabPoisondeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("ph_pain1"),
                    AssetBundle.LoadAsset<AudioClip>("ph_pain2"),
                    AssetBundle.LoadAsset<AudioClip>("ph_pain3"),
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

                    HoundeyeAltidleSounds = new AudioClip[]
                    {
                        // 10 idles
                    AssetBundle.LoadAsset<AudioClip>("heyealt_he_idle1"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_he_idle2"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_he_idle3"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_he_idle4"),

                    AssetBundle.LoadAsset<AudioClip>("heyealt_he_idle5"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_he_idle6"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_he_idle7"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_he_idle8"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_he_idle9"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_he_idle10"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_he_alert1"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_he_alert2"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_he_alert3"),

                    };
                    HoundeyeAltattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("heyealt_charge1"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_charge2"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_charge3"),
                    };
                    HoundeyeAltdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("heyealt_die1"),
                    };
                    HoundeyeAltchargeSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("heyealt_charge1"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_charge2"),
                    AssetBundle.LoadAsset<AudioClip>("heyealt_charge3"),
                    };
                    HoundeyeAltboomSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("heyealt_blast1"),
                    };
                    ArcheridleSounds = new AudioClip[]
{
    AssetBundle.LoadAsset<AudioClip>("arch_idle1"),
    AssetBundle.LoadAsset<AudioClip>("arch_idle2"),
    AssetBundle.LoadAsset<AudioClip>("arch_idle3"),
};

                    ArcheralertSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("arch_alert1"),
    AssetBundle.LoadAsset<AudioClip>("arch_alert2"),
                    };

                    ArcherattackSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("arch_attack1"),
    AssetBundle.LoadAsset<AudioClip>("arch_attack2"),
                    };

                    ArcherbiteSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("arch_bite1"),
    AssetBundle.LoadAsset<AudioClip>("arch_bite2"),
                    };

                    ArcherpainSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("arch_pain1"),
    AssetBundle.LoadAsset<AudioClip>("arch_pain2"),
    AssetBundle.LoadAsset<AudioClip>("arch_pain3"),
    AssetBundle.LoadAsset<AudioClip>("arch_pain4"),
                    };

                    ArcherdeathSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("arch_die1"),
    AssetBundle.LoadAsset<AudioClip>("arch_die2"),
    AssetBundle.LoadAsset<AudioClip>("arch_die3"),
                    };

                    ArcherspitSound = AssetBundle.LoadAsset<AudioClip>("arch_attack2");

                    ApacherotorSounds = new AudioClip[]
{
    AssetBundle.LoadAsset<AudioClip>("apache_hover"),
};

                    ApachechainGunSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("apache_single1"),
    AssetBundle.LoadAsset<AudioClip>("apache_single1_looped"),
                    };

                    ApacherocketSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("apatche_firerockets"),
                    };

                    ApachealertSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("apache_warn"),
    AssetBundle.LoadAsset<AudioClip>("apache_damage_alarm"),
                    };

                    ApachedeathSounds = ApachealertSounds.Clone() as AudioClip[];

                    // Melee attack sounds
                    STattackSounds = new AudioClip[] {
    AssetBundle.LoadAsset<AudioClip>("shock_trooper_attack")
    // add more melee clips if available
};

                    // Ranged attack sounds
                    STfireSounds = new AudioClip[] {
    AssetBundle.LoadAsset<AudioClip>("shock_trooper_attack"),
    AssetBundle.LoadAsset<AudioClip>("shock_fire")
};

                    // Grenade throw sounds
                    STfireSounds = new AudioClip[] {
    AssetBundle.LoadAsset<AudioClip>("shock_fire")
};


                    // Pain sounds
                    STpainSounds = new AudioClip[] {
    AssetBundle.LoadAsset<AudioClip>("shock_trooper_pain1"),
    AssetBundle.LoadAsset<AudioClip>("shock_trooper_pain2"),
    AssetBundle.LoadAsset<AudioClip>("shock_trooper_pain3"),
    AssetBundle.LoadAsset<AudioClip>("shock_trooper_pain4"),
    AssetBundle.LoadAsset<AudioClip>("shock_trooper_pain5")
};

                    // Death sounds
                    STdeathSounds = new AudioClip[] {
    AssetBundle.LoadAsset<AudioClip>("shock_trooper_die1"),
    AssetBundle.LoadAsset<AudioClip>("shock_trooper_die2"),
    AssetBundle.LoadAsset<AudioClip>("shock_trooper_die3"),
    AssetBundle.LoadAsset<AudioClip>("shock_trooper_die4")
};



                    // IDLE
                    ShockRoachidleSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("shock_idle1"),
    AssetBundle.LoadAsset<AudioClip>("shock_idle2"),
    AssetBundle.LoadAsset<AudioClip>("shock_idle3"),
                    };

                    // ALERT / ANGRY
                    ShockRoachalertSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("shock_angry"),
                    };

                    // JUMP
                    ShockRoachjumpSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("shock_jump1"),
    AssetBundle.LoadAsset<AudioClip>("shock_jump2"),
                    };

                    // ATTACK / BITE
                    ShockRoachattackSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("shock_bite"),
                    };

                    // PAIN / FLINCH
                    ShockRoachpainSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("shock_flinch"),
                    };

                    // DEATH
                    ShockRoachdeathSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("shock_die"),
                    };

                    // FOOTSTEP / WALK
                    ShockRoachfootstepSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("shock_walk"),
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

                    BullSquidDeathsounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("bc_die1"),
                    AssetBundle.LoadAsset<AudioClip>("bc_die2"),
                    };

                    BullSquidPainSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("bc_pain1"),
                    AssetBundle.LoadAsset<AudioClip>("bc_pain2"),
                    AssetBundle.LoadAsset<AudioClip>("bc_pain3"),
                    };

                    BullSquidspitSound = AssetBundle.LoadAsset<AudioClip>("bc_attack3");
                    BullSquidbiteSound = AssetBundle.LoadAsset<AudioClip>("bc_attackgrowl3");

                    MusicClips = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("hl1_song11"), // plays when getting the toolgun from the pipe
                    AssetBundle.LoadAsset<AudioClip>("CP Violation"), // plays when fighting the gunship
                    AssetBundle.LoadAsset<AudioClip>("Jungle Drums"), // plays when fighting the gonarch
                    AssetBundle.LoadAsset<AudioClip>("Vortal Combat"), // plays when there are more than 30 antlions alive
                    AssetBundle.LoadAsset<AudioClip>("Internal Conflict"), // not sure what to do with this one, but im thinking about when I add xen in the future this can play there
                    AssetBundle.LoadAsset<AudioClip>("Blast Pit 3"), // plays when fighting that big tentacle boss in blast pit or after killing the gonarch and dealing with all the aliens
                    AssetBundle.LoadAsset<AudioClip>("Transcendent"), // ok this plays when entering xen, mb
                    AssetBundle.LoadAsset<AudioClip>("Credits Closing Theme"), // plays during the credits / end of campaign
                    AssetBundle.LoadAsset<AudioClip>("Cauterizer"), // plays when fighting the strider
                    AssetBundle.LoadAsset<AudioClip>("Alien"), // plays at the final phase of the gonarch fight
                    AssetBundle.LoadAsset<AudioClip>("Resonance"), // plays when inside of the xen mines
                    AssetBundle.LoadAsset<AudioClip>("Forget About Freeman"), // name doesnt match what its used for, and tbh I dont even know where this plays
                    AssetBundle.LoadAsset<AudioClip>("Ascension"), // plays somewhere in xen
                    AssetBundle.LoadAsset<AudioClip>("We've Got Hostiles"), // plays during the 2nd fight with a shit ton of aliens
                    AssetBundle.LoadAsset<AudioClip>("Anomalous Materials"), // plays when getting the hev suit
                    AssetBundle.LoadAsset<AudioClip>("ShorterValve"),
                        AssetBundle.LoadAsset<AudioClip>("Black Mesa Inbound"),
    AssetBundle.LoadAsset<AudioClip>("Diabolical Adrenaline Guitar"),
    AssetBundle.LoadAsset<AudioClip>("Entangled"),
    AssetBundle.LoadAsset<AudioClip>("fear_song"),
    AssetBundle.LoadAsset<AudioClip>("FM1 - Track 12"),
    AssetBundle.LoadAsset<AudioClip>("Mandeville - Kevin Macleod"),
    AssetBundle.LoadAsset<AudioClip>("Metal Conflict"),
    AssetBundle.LoadAsset<AudioClip>("Military Precision"),
    AssetBundle.LoadAsset<AudioClip>("Nuclear Mission Jam"),
    AssetBundle.LoadAsset<AudioClip>("Office Complex"),
    AssetBundle.LoadAsset<AudioClip>("Power Up"),
    AssetBundle.LoadAsset<AudioClip>("Questionable Ethics"),
    AssetBundle.LoadAsset<AudioClip>("radio_channel13"),
    AssetBundle.LoadAsset<AudioClip>("ThePenisEek"),
    AssetBundle.LoadAsset<AudioClip>("Triage At Dawn"),
                    };

                    SuspenceClips = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("Suspense01"),
                    AssetBundle.LoadAsset<AudioClip>("Suspense02"),
                    AssetBundle.LoadAsset<AudioClip>("Suspense03"),
                    AssetBundle.LoadAsset<AudioClip>("Suspense05"),
                    AssetBundle.LoadAsset<AudioClip>("Suspense07"),
                    };

                    XenPlantLightactivationSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("xpl_activation1"),
                    AssetBundle.LoadAsset<AudioClip>("xpl_activation2"),
                    AssetBundle.LoadAsset<AudioClip>("xpl_activation3"),
                    };
                    XenPlantLightambientSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("xpl_ambient1"),
                    AssetBundle.LoadAsset<AudioClip>("xpl_ambient2"),
                    AssetBundle.LoadAsset<AudioClip>("xpl_ambient3"),
                    };

                    AlienControlleralertSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("controller_con_alert1"),
                    AssetBundle.LoadAsset<AudioClip>("controller_con_alert2"),
                    AssetBundle.LoadAsset<AudioClip>("controller_con_alert3"),
                    };

                    AlienControllerdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("controller_con_die1"),
                    };

                    AlienControlleridleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("controller_con_idle1"),
                    AssetBundle.LoadAsset<AudioClip>("controller_con_idle2"),
                    };

                    AlienControllerattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("controller_con_lift1"),
                    AssetBundle.LoadAsset<AudioClip>("controller_con_lift2"),
                    AssetBundle.LoadAsset<AudioClip>("controller_con_throw1"),
                    AssetBundle.LoadAsset<AudioClip>("controller_energyorb_exp"),
                    AssetBundle.LoadAsset<AudioClip>("controller_energyorb_exp2"),
                    AssetBundle.LoadAsset<AudioClip>("controller_energyorb_exp3"),
                    AssetBundle.LoadAsset<AudioClip>("controller_energyorb_loop"),
                    };

                    AlienControllerpainSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("controller_con_pain1"),
                    AssetBundle.LoadAsset<AudioClip>("controller_con_pain2"),
                    AssetBundle.LoadAsset<AudioClip>("controller_con_pain3"),
                    };

                    // HUNT SOUNDS
                    SnarkhuntSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("snark_hunt1"),
                    AssetBundle.LoadAsset<AudioClip>("snark_hunt2"),
                    AssetBundle.LoadAsset<AudioClip>("snark_hunt3"),
                    AssetBundle.LoadAsset<AudioClip>("snark_hunt4"),
                    };

                    // BOUNCE / BITE SOUNDS
                    SnarkbounceSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("snark_bite01"),
                    AssetBundle.LoadAsset<AudioClip>("snark_bite02"),
                    AssetBundle.LoadAsset<AudioClip>("snark_bite03"),
                    AssetBundle.LoadAsset<AudioClip>("snark_bite04"),
                    AssetBundle.LoadAsset<AudioClip>("snark_bite05"),
                    };

                    // DEPLOY SOUND
                    SnarkdeploySound = AssetBundle.LoadAsset<AudioClip>("snark_deploy1");

                    // DEATH SOUND
                    SnarkdeathSound = AssetBundle.LoadAsset<AudioClip>("snark_die1");

                    // EXPLOSION SOUND
                    SnarkexplosionSound = AssetBundle.LoadAsset<AudioClip>("snark_blast1");

                    // IDLE / BREAK SOUNDS
                    SNidleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("sn_hunt1"),
                    AssetBundle.LoadAsset<AudioClip>("sn_hunt2"),
                    AssetBundle.LoadAsset<AudioClip>("sn_hunt3"),
                    AssetBundle.LoadAsset<AudioClip>("sn_hunt4"),
                    };

                    // DEATH / HUNT SOUNDS
                    SNdeathSound = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("sn_break01"),
                    AssetBundle.LoadAsset<AudioClip>("sn_break02"),
                    };

                    ControlSphereidleSounds = new AudioClip[]
{
    AssetBundle.LoadAsset<AudioClip>("sph_idle1"),
    AssetBundle.LoadAsset<AudioClip>("sph_idle2"),
};

                    ControlSpherealertSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("sph_alert1"),
                    };

                    ControlSphereattackSounds = new AudioClip[]
                    {
                        // none listed — leave empty unless you add attack clips
                    };

                    ControlSpherepainSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("sph_pain1"),
                    };

                    ControlSpheredeathSounds = new AudioClip[]
                    {
                        // none listed — leave empty unless you add death clips
                    };

                    ControlSpheremotorSound = AssetBundle.LoadAsset<AudioClip>("sph_motor1");

                    // IDLE
                    PitdroneidleSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("pit_drone_idle1"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_idle2"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_idle3"),
                    };

                    // COMBAT IDLE (COMMUNICATION)
                    PitdronecombatIdleSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("pit_drone_communicate1"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_communicate2"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_communicate3"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_communicate4"),
                    };

                    // ALERT
                    PitdronealertSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("pit_drone_alert1"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_alert2"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_alert3"),
                    };

                    // MELEE ATTACK
                    PitdronemeleeAttackSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("pit_drone_melee_attack1"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_melee_attack2"),
                    };

                    // RANGED ATTACK (SPIKE)
                    PitdronerangedAttackSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("pit_drone_attack_spike1"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_attack_spike2"),
                    };

                    // PAIN
                    PitdronepainSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("pit_drone_pain1"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_pain2"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_pain3"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_pain4"),
                    };

                    // DEATH
                    PitdronedeathSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("pit_drone_die1"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_die2"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_die3"),
                    };

                    // HUNT / TRACKING
                    PitdronefootstepSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("pit_drone_hunt1"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_hunt2"),
    AssetBundle.LoadAsset<AudioClip>("pit_drone_hunt3"),
                    };

                    // EAT
                    PitdroneeatSound = AssetBundle.LoadAsset<AudioClip>("pit_drone_eat");

                    TentaclealertSounds = new AudioClip[]
                    {
                    // there are 10 of these
                    AssetBundle.LoadAsset<AudioClip>("tent_sing_close1"),
                    AssetBundle.LoadAsset<AudioClip>("tent_sing_close2"),
                    AssetBundle.LoadAsset<AudioClip>("tent_sing_close3"),
                    AssetBundle.LoadAsset<AudioClip>("tent_sing_close4"),
                    AssetBundle.LoadAsset<AudioClip>("tent_sing_close5"),
                    AssetBundle.LoadAsset<AudioClip>("tent_sing_close6"),
                    AssetBundle.LoadAsset<AudioClip>("tent_sing_close7"),
                    AssetBundle.LoadAsset<AudioClip>("tent_sing_close8"),
                    AssetBundle.LoadAsset<AudioClip>("tent_sing_close9"),
                    AssetBundle.LoadAsset<AudioClip>("tent_sing_close10"),
                    };

                    TentaclestrikeSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("tent_strike1e"),
                    AssetBundle.LoadAsset<AudioClip>("tent_strike1g"),
                    AssetBundle.LoadAsset<AudioClip>("tent_strike2"),
                    AssetBundle.LoadAsset<AudioClip>("tent_strike3"),
                    AssetBundle.LoadAsset<AudioClip>("tent_strike4"),
                    AssetBundle.LoadAsset<AudioClip>("tent_strike5"),
                    };

                    TentacletapSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("tent_strike_far1"),
                    AssetBundle.LoadAsset<AudioClip>("tent_strike_far2"),
                    AssetBundle.LoadAsset<AudioClip>("tent_strike_far3"),
                    };
                    TentacleroarSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("tent_sing3"),
                    AssetBundle.LoadAsset<AudioClip>("tent_sing2"),
                    };

                    TentaclesearchSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("tent_search4"),
                    AssetBundle.LoadAsset<AudioClip>("tent_search5"),
                    };

                    TentaclemoveSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("tent_move1"),
                    AssetBundle.LoadAsset<AudioClip>("tent_move2"),
                    AssetBundle.LoadAsset<AudioClip>("tent_move3"),
                    };

                    TentacleambientSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("tent_swoosh1"),
                    AssetBundle.LoadAsset<AudioClip>("tent_swoosh2"),
                    AssetBundle.LoadAsset<AudioClip>("tent_swoosh3"),
                    AssetBundle.LoadAsset<AudioClip>("tent_sing1"),
                    AssetBundle.LoadAsset<AudioClip>("tent_moveloop1"),
                    AssetBundle.LoadAsset<AudioClip>("tent_move4"),
                    };

                    ChumtoadidleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("toad_deploy1"),
                    AssetBundle.LoadAsset<AudioClip>("toad_hunt1"),
                    AssetBundle.LoadAsset<AudioClip>("toad_hunt2wav"),
                    };

                    ChumtoadalertSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("toad_idle1"),
                    };

                    ChumtoaddeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("toad_die1"),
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

                    humanGruntidleQuestions = new AudioClip[]
        {
            AssetBundle.LoadAsset<AudioClip>("hg_question01"),
            AssetBundle.LoadAsset<AudioClip>("hg_question02"),
            AssetBundle.LoadAsset<AudioClip>("hg_question03"),
            AssetBundle.LoadAsset<AudioClip>("hg_question04"),
            AssetBundle.LoadAsset<AudioClip>("hg_question05")
        };

                    humanGruntidleAnswers = new AudioClip[]
                    {
            AssetBundle.LoadAsset<AudioClip>("hg_answer01"),
            AssetBundle.LoadAsset<AudioClip>("hg_answer02"),
            AssetBundle.LoadAsset<AudioClip>("hg_answer03"),
            AssetBundle.LoadAsset<AudioClip>("hg_answer04"),
            AssetBundle.LoadAsset<AudioClip>("hg_answer05_var01")
                    };

                    humanGruntcheckInSounds = new AudioClip[]
                    {
            AssetBundle.LoadAsset<AudioClip>("hg_check01"),
            AssetBundle.LoadAsset<AudioClip>("hg_check02"),
            AssetBundle.LoadAsset<AudioClip>("hg_check03"),
            AssetBundle.LoadAsset<AudioClip>("hg_check04")
                    };

                    humanGruntclearSounds = new AudioClip[]
                    {
            AssetBundle.LoadAsset<AudioClip>("hg_clear01"),
            AssetBundle.LoadAsset<AudioClip>("hg_clear02"),
            AssetBundle.LoadAsset<AudioClip>("hg_clear07"),
            AssetBundle.LoadAsset<AudioClip>("hg_clear08")
                    };

                    humanGruntplayerSpottedSounds = new AudioClip[]
                    {
            AssetBundle.LoadAsset<AudioClip>("hg_alert01"),
            AssetBundle.LoadAsset<AudioClip>("hg_alert02"),
            AssetBundle.LoadAsset<AudioClip>("hg_alert03"),
            AssetBundle.LoadAsset<AudioClip>("hg_alert04")
                    };

                    humanGruntalienSpottedSounds = new AudioClip[]
                    {
            AssetBundle.LoadAsset<AudioClip>("hg_monst01"),
            AssetBundle.LoadAsset<AudioClip>("hg_monst02"),
            AssetBundle.LoadAsset<AudioClip>("hg_monst03"),
            AssetBundle.LoadAsset<AudioClip>("hg_monst04")
                    };

                    humanGruntchargingSounds = new AudioClip[]
                    {
            AssetBundle.LoadAsset<AudioClip>("hg_charge01"),
            AssetBundle.LoadAsset<AudioClip>("hg_charge02"),
            AssetBundle.LoadAsset<AudioClip>("hg_charge03"),
            AssetBundle.LoadAsset<AudioClip>("hg_charge04"),
            AssetBundle.LoadAsset<AudioClip>("hg_charge05")
                    };

                    humanGrunttauntSounds = new AudioClip[]
                    {
            AssetBundle.LoadAsset<AudioClip>("hg_taunt01"),
            AssetBundle.LoadAsset<AudioClip>("hg_taunt03"),
            AssetBundle.LoadAsset<AudioClip>("hg_taunt04"),
            AssetBundle.LoadAsset<AudioClip>("hg_taunt05"),
            AssetBundle.LoadAsset<AudioClip>("hg_taunt06"),
            AssetBundle.LoadAsset<AudioClip>("hg_taunt07")
                    };

                    humanGruntcoverSounds = new AudioClip[]
                    {
            AssetBundle.LoadAsset<AudioClip>("hg_cover01"),
            AssetBundle.LoadAsset<AudioClip>("hg_cover02"),
            AssetBundle.LoadAsset<AudioClip>("hg_cover03"),
            AssetBundle.LoadAsset<AudioClip>("hg_cover04"),
            AssetBundle.LoadAsset<AudioClip>("hg_cover05")
                    };

                    humanGruntgrenadeThrowSounds = new AudioClip[]
                    {
            AssetBundle.LoadAsset<AudioClip>("hg_throw01"),
            AssetBundle.LoadAsset<AudioClip>("hg_throw02"),
            AssetBundle.LoadAsset<AudioClip>("hg_throw03"),
            AssetBundle.LoadAsset<AudioClip>("hg_throw04"),
            AssetBundle.LoadAsset<AudioClip>("hg_throw05"),
            AssetBundle.LoadAsset<AudioClip>("hg_throw06")
                    };

                    humanGruntgrenadeWarningSounds = new AudioClip[]
                    {
            AssetBundle.LoadAsset<AudioClip>("hg_gren01"),
            AssetBundle.LoadAsset<AudioClip>("hg_gren02"),
            AssetBundle.LoadAsset<AudioClip>("hg_gren03"),
            AssetBundle.LoadAsset<AudioClip>("hg_gren04"),
            AssetBundle.LoadAsset<AudioClip>("hg_gren05")
                    };

                    humanGruntshootSounds = new AudioClip[]
                    {
                        // TODO: no hg_shoot## clips exist
                    };

                    humanGruntreloadSounds = new AudioClip[]
                    {
                        // TODO: no hg_reload## clips exist
                    };

                    humanGruntpainSounds = new AudioClip[]
                    {
            AssetBundle.LoadAsset<AudioClip>("hg_pain01"),
            AssetBundle.LoadAsset<AudioClip>("hg_pain02"),
            AssetBundle.LoadAsset<AudioClip>("hg_pain03"),
            AssetBundle.LoadAsset<AudioClip>("hg_pain04"),
            AssetBundle.LoadAsset<AudioClip>("hg_pain05"),
            AssetBundle.LoadAsset<AudioClip>("hg_pain06"),
            AssetBundle.LoadAsset<AudioClip>("hg_pain07")
                    };

                    humanGruntdeathSounds = new AudioClip[]
                    {
            AssetBundle.LoadAsset<AudioClip>("hg_gibdeath01"),
            AssetBundle.LoadAsset<AudioClip>("hg_gibdeath02"),
            AssetBundle.LoadAsset<AudioClip>("hg_gibdeath03"),
            AssetBundle.LoadAsset<AudioClip>("hg_gibdeath04"),
            AssetBundle.LoadAsset<AudioClip>("hg_gibdeath05"),
            AssetBundle.LoadAsset<AudioClip>("hg_gibdeath06"),
            AssetBundle.LoadAsset<AudioClip>("hg_gibdeath07"),
            AssetBundle.LoadAsset<AudioClip>("hg_gibdeath08")
                    };

                    humanGruntfootstepSounds = new AudioClip[]
                    {
                        // TODO: no hg_footstep## clips exist
                    };

                    GSalertSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("see_enemy"),
                    AssetBundle.LoadAsset<AudioClip>("gunship_pain"),
                    AssetBundle.LoadAsset<AudioClip>("ping_patrol"),
                    };

                    GSengineSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("dropship_dropping_pod_loop1"),
                    AssetBundle.LoadAsset<AudioClip>("dropship_engine_distant_loop1"),
                    AssetBundle.LoadAsset<AudioClip>("dropship_onground_loop1"),
                    };

                    GSmachineGunSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("attack_start2"),
                    AssetBundle.LoadAsset<AudioClip>("attack_stop2"),
                    };

                    GenewormidleSounds = new AudioClip[]
{
    AssetBundle.LoadAsset<AudioClip>("geneworm_idle1"),
    AssetBundle.LoadAsset<AudioClip>("geneworm_idle2"),
    AssetBundle.LoadAsset<AudioClip>("geneworm_idle3"),
    AssetBundle.LoadAsset<AudioClip>("geneworm_idle4"),
};

                    GenewormalertSounds = new AudioClip[]
                    {
                        // No separate alert files listed, could reuse idle or leave empty
                    };

                    GenewormattackSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("geneworm_attack_mounted_gun"),
    AssetBundle.LoadAsset<AudioClip>("geneworm_attack_mounted_rocket"),
    AssetBundle.LoadAsset<AudioClip>("geneworm_beam_attack"),
    AssetBundle.LoadAsset<AudioClip>("geneworm_big_attack_forward"),
                    };

                    GenewormpainSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("geneworm_shot_in_eye"),
                    };

                    GenewormdeathSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("geneworm_death"),
                    };

                    GenewormentrySound = AssetBundle.LoadAsset<AudioClip>("geneworm_entry");

                    GenewormeyePainSound = AssetBundle.LoadAsset<AudioClip>("geneworm_shot_in_eye");

                    GenewormfinalPainSound = AssetBundle.LoadAsset<AudioClip>("geneworm_final_pain1");

                    GenewormfinalPainLoopSound = AssetBundle.LoadAsset<AudioClip>("geneworm_final_pain2");

                    GenewormfinalPainDestroySound = AssetBundle.LoadAsset<AudioClip>("geneworm_final_pain3");


                    GargauntuaidleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("garg_idle1"),
                    AssetBundle.LoadAsset<AudioClip>("garg_idle2"),
                    AssetBundle.LoadAsset<AudioClip>("garg_breathe"),
                    };
                    GargauntuaalertSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("garg_roar1"),
                    AssetBundle.LoadAsset<AudioClip>("garg_roar1_short"),
                    AssetBundle.LoadAsset<AudioClip>("garg_roar2"),
                    AssetBundle.LoadAsset<AudioClip>("garg_roar2_short"),
                    AssetBundle.LoadAsset<AudioClip>("garg_roar3"),
                    AssetBundle.LoadAsset<AudioClip>("garg_roar3_short"),
                    };
                    GargauntuaattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("garg_attack1"),
                    };
                    GargauntuapainSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("garg_pain1"),
                    AssetBundle.LoadAsset<AudioClip>("garg_pain2"),
                    AssetBundle.LoadAsset<AudioClip>("garg_pain3"),
                    };
                    GargauntuaflameSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("garg_beam_start"),
                    };
                    GargauntuafootstepSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("garg_closestep1"),
                    AssetBundle.LoadAsset<AudioClip>("garg_closestep2"),
                    AssetBundle.LoadAsset<AudioClip>("garg_closestep3"),
                    };
                    GargauntuastompSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("garg_hit1"),
                    AssetBundle.LoadAsset<AudioClip>("garg_hit2"),
                    };
                    GargauntuadeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("garg_growl2"),
                    };

                    XenSporeambientSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("xenspore_ambient1"),
                    AssetBundle.LoadAsset<AudioClip>("xenspore_ambient2"),
                    };
                    XenSporedamageSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("xenspore_damaged"),
                    };
                    XenSporereleaseSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("xenspore_release"),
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

                    RollerMineidleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("rm_rmine_seek_loop2"),
                    AssetBundle.LoadAsset<AudioClip>("rm_rmine_blip1"),
                    AssetBundle.LoadAsset<AudioClip>("rm_rmine_blip3"),
                    };
                    RollerMinetauntSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("rm_rmine_taunt1"),
                    AssetBundle.LoadAsset<AudioClip>("rm_rmine_taunt2"),
                    };
                    RollerMineshockSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("rm_rmine_explode_shock1"),
                    };
                    RollerMinewarnSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("rm_rmine_predetonate"),
                    };
                    RollerMinehurtSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("rm_rmine_tossed1"),
                    };
                    RollerMineexplosionSounds = new AudioClip[] { RollerMineshockSounds[0] };
                    RollerMinerollSound = AssetBundle.LoadAsset<AudioClip>("rm_rmine_moveslow_loop1");
                    RollerMinerollWithSpikesSound = AssetBundle.LoadAsset<AudioClip>(
                        "rm_rmine_movefast_loop1"
                    );
                    RollerMinepingSound = AssetBundle.LoadAsset<AudioClip>("rm_rmine_chirp_quest1");
                    RollerMineheldSound = RollerMinehurtSounds[0];

                    CityScanneralertSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("scanner_siren1"),
                    AssetBundle.LoadAsset<AudioClip>("scanner_siren2"),
                    AssetBundle.LoadAsset<AudioClip>("scanner_alert1"),
                    AssetBundle.LoadAsset<AudioClip>("cbot_servoscared"),
                    };
                    CityScannerflashSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("scanner_photo1"),
                    };
                    CityScanneridleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("scanner_blip1"),
                    AssetBundle.LoadAsset<AudioClip>("combat_scan1"),
                    AssetBundle.LoadAsset<AudioClip>("combat_scan2"),
                    AssetBundle.LoadAsset<AudioClip>("combat_scan3"),
                    AssetBundle.LoadAsset<AudioClip>("combat_scan4"),
                    AssetBundle.LoadAsset<AudioClip>("scanner_talk1"),
                    AssetBundle.LoadAsset<AudioClip>("scanner_talk2"),
                    };
                    CityScannerdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("cbot_discharge1"),
                    AssetBundle.LoadAsset<AudioClip>("cbot_energyexplosion1"),
                    };

                    // you know whats next, im adding the city scanner so i gotta add the manhack too
                    // gotta fucking love the manhack

                    ManHackalertSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("mh_blade_snick1"),
                    };

                    ManHackattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("grind_flesh1"),
                    AssetBundle.LoadAsset<AudioClip>("grind_flesh2"),
                    AssetBundle.LoadAsset<AudioClip>("grind_flesh3"),
                    };

                    ManHackdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("bat_away"),
                    AssetBundle.LoadAsset<AudioClip>("gib"),
                    };

                    ManHackidleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("mh_engine_loop2"),
                    };

                    LeechalertSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("leech_alert"),
                    };
                    LeechattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("leech_bite1"),
                    AssetBundle.LoadAsset<AudioClip>("leech_bite2"),
                    };

                    // alien grunt
                    // Idle Sounds
                    AlienGruntidleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("agrunt_idle_1"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_idle_2"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_idle_3"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_idle_4"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_idle_5"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_idle_6"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_idle_7"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_idle_8"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_idle_9"),
                    };

                    // Alert / Angry Idle Sounds
                    AlienGruntalertSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("agrunt_idle_angry_1"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_idle_angry_2"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_idle_angry_3"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_idle_angry_4"),
                    };

                    // Melee Attack Sounds
                    AlienGruntattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("agrunt_melee_attack_high_1"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_melee_attack_high_2"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_melee_attack_high_3"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_melee_attack_low_1"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_melee_attack_low_2"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_melee_attack_low_3"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_melee_attack_low_4"),
                    };

                    // Pain Sounds
                    AlienGruntpainSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("agrunt_pain_1"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_pain_2"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_pain_3"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_pain_4"),
                    };

                    // Death Sounds
                    AlienGruntdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("agrunt_die_1"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_die_2"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_die_3"),
                    };

                    // Hornet Fire / Projectile Attack Sounds
                    AlienGrunthornetFireSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("hh_single"),
                    };

                    // Footstep Sounds
                    AlienGruntfootstepSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("agrunt_step_1"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_step_2"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_step_3"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_step_4"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_step_5"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_step_6_new"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_step_7_new"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_step_8_new"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_step_9_new"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_step_10_new"),
                    };

                    // Charge Sounds
                    AlienGruntattackHitSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("agrunt_charge_smack_1"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_charge_smack_2"),
                    AssetBundle.LoadAsset<AudioClip>("agrunt_charge_smack_3"),
                    };

                    AlienGruntattackMissSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("agrunt_charge_crash_1"),
                    };

                    // ALERT SOUNDS
                    ZombiealertSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("zombie_alert1"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_alert2"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_alert05"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_alert06"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_alert07"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_alert08"),
                    };

                    // ATTACK SOUNDS
                    ZombieattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("zombie_attack1"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_attack02"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_attack03"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_attack04"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_attack05"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_attack06"),
                    };

                    // ATTACK HIT SOUNDS
                    ZombieattackHitSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("zombie_claw_strike1"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_claw_strike2"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_claw_strike3"),
                    };

                    // ATTACK MISS SOUNDS
                    ZombieattackMissSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("zombie_claw_miss1"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_claw_miss2"),
                    };

                    // IDLE SOUNDS
                    ZombieidleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("zombie_idle1"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_idle2"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_idle3"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_idle4"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_idle5"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_idle6"),
                    };

                    // PAIN SOUNDS
                    ZombiepainSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("zombie_pain1"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_pain2"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_pain3"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_pain4"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_pain5"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_pain6"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_pain07"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_pain08"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_pain09"),
                    AssetBundle.LoadAsset<AudioClip>("zombie_pain10"),
                    };
                    // ALERT SOUNDS
                    IchthyosauralertSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("ichy_alert1"),
                    AssetBundle.LoadAsset<AudioClip>("ichy_alert2"),
                    AssetBundle.LoadAsset<AudioClip>("ichy_alert3"),
                    };

                    // ATTACK SOUNDS
                    IchthyosaurattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("ichy_attack1"),
                    AssetBundle.LoadAsset<AudioClip>("ichy_attack2"),
                    };

                    // BITE SOUNDS
                    IchthyosaurbiteSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("ichy_bite1"),
                    AssetBundle.LoadAsset<AudioClip>("ichy_bite2"),
                    };

                    // IDLE SOUNDS
                    IchthyosauridleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("ichy_idle1"),
                    AssetBundle.LoadAsset<AudioClip>("ichy_idle2"),
                    AssetBundle.LoadAsset<AudioClip>("ichy_idle3"),
                    AssetBundle.LoadAsset<AudioClip>("ichy_idle4"),
                    };

                    // PAIN SOUNDS
                    IchthyosaurpainSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("ichy_pain1"),
                    AssetBundle.LoadAsset<AudioClip>("ichy_pain2"),
                    AssetBundle.LoadAsset<AudioClip>("ichy_pain3"),
                    AssetBundle.LoadAsset<AudioClip>("ichy_pain5"),
                    };

                    // DEATH SOUNDS
                    IchthyosaurdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("ichy_die1"),
                    AssetBundle.LoadAsset<AudioClip>("ichy_die2"),
                    AssetBundle.LoadAsset<AudioClip>("ichy_die3"),
                    AssetBundle.LoadAsset<AudioClip>("ichy_die4"),
                    };

                    StrideralertSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("striderx_alert2"),
                    AssetBundle.LoadAsset<AudioClip>("striderx_alert4"),
                    AssetBundle.LoadAsset<AudioClip>("dry_01"),
                    AssetBundle.LoadAsset<AudioClip>("dry_02"),
                    AssetBundle.LoadAsset<AudioClip>("dry_03"),
                    };

                    StriderwalkSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("combat_step_01"),
                    AssetBundle.LoadAsset<AudioClip>("combat_step_02"),
                    AssetBundle.LoadAsset<AudioClip>("combat_step_03"),
                    AssetBundle.LoadAsset<AudioClip>("combat_step_04"),
                    AssetBundle.LoadAsset<AudioClip>("combat_step_05"),
                    };

                    StridercannonSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("strider_minigun"),
                    AssetBundle.LoadAsset<AudioClip>("strider_minigun2"),
                    };

                    StriderdamageSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("striderx_pain2"),
                    AssetBundle.LoadAsset<AudioClip>("striderx_pain5"),
                    AssetBundle.LoadAsset<AudioClip>("striderx_pain7"),
                    AssetBundle.LoadAsset<AudioClip>("striderx_pain8"),
                    };

                    StriderdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("striderx_die1"),
                    };

                    RocketLauncherSounds[0] = AssetBundle.LoadAsset<AudioClip>("rocketfire1");
                    CumLauncherSounds[0] = AssetBundle.LoadAsset<AudioClip>("cumlaunch");

                    Stasis_Freeze = AssetBundle.LoadAsset<AudioClip>("statiscan_freeze");
                    Stasis_Unfreeze = AssetBundle.LoadAsset<AudioClip>("statiscan_unfreeze");
                    Stasis_Grab = AssetBundle.LoadAsset<AudioClip>("statiscan_grab");

                    AntlionidleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("antlion_idle1"),
                    AssetBundle.LoadAsset<AudioClip>("antlion_idle2"),
                    AssetBundle.LoadAsset<AudioClip>("antlion_idle3"),
                    AssetBundle.LoadAsset<AudioClip>("antlion_idle4"),
                    AssetBundle.LoadAsset<AudioClip>("antlion_idle5"),
                    };
                    AntlionattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("antlion_attack_double1"),
                    AssetBundle.LoadAsset<AudioClip>("antlion_attack_double2"),
                    AssetBundle.LoadAsset<AudioClip>("antlion_attack_double3"),
                    AssetBundle.LoadAsset<AudioClip>("antlion_attack_single1"),
                    AssetBundle.LoadAsset<AudioClip>("antlion_attack_single2"),
                    AssetBundle.LoadAsset<AudioClip>("antlion_attack_single3"),
                    };
                    AntlionburrowSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("antlion_digdown1"),
                    };
                    AntlionemergeSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("antlion_digup1"),
                    };
                    AntlionchargeSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("antlion_distract1"),
                    };
                    AntliondeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("antlion_pain1"),
                    AssetBundle.LoadAsset<AudioClip>("antlion_pain2"),
                    };
                    AntlionfootstepSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("antlion_foot1"),
                    AssetBundle.LoadAsset<AudioClip>("antlion_foot2"),
                    AssetBundle.LoadAsset<AudioClip>("antlion_foot3"),
                    AssetBundle.LoadAsset<AudioClip>("antlion_foot4"),
                    };

                    AntlionGuardchargeSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("alg_shove1"),
                    };
                    AntlionGuarddeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("alg_antlion_guard_die1"),
                    AssetBundle.LoadAsset<AudioClip>("alg_antlion_guard_die2"),
                    };
                    AntlionGuardfootstepSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("alg_foot_heavy1"),
                    AssetBundle.LoadAsset<AudioClip>("alg_foot_heavy2"),
                    AssetBundle.LoadAsset<AudioClip>("alg_foot_light1"),
                    AssetBundle.LoadAsset<AudioClip>("alg_foot_light2"),
                    };

                    AntlionGuardidleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("alg_growl_idle"),
                    };

                    AntlionGuardroarSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("alg_angry1"),
                    AssetBundle.LoadAsset<AudioClip>("alg_angry2"),
                    AssetBundle.LoadAsset<AudioClip>("alg_angry3"),
                    };

                    AntlionGuardslamSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("alg_shove1"),
                    };

                    MantaIdleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("mantis_fly"),
                    };
                    MantaAttackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("mantis_shoot"),
                    };
                    MantaDeathSounds = new AudioClip[] { MantaAttackSounds[0] };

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

                    GonarchalertSounds = new AudioClip[] // new sounds, actually sounds like a crazy mother now
                    {
                    AssetBundle.LoadAsset<AudioClip>("gon_alert1"),
                    AssetBundle.LoadAsset<AudioClip>("gon_alert2"),
                    AssetBundle.LoadAsset<AudioClip>("gon_alert3"),
                    };

                    GonarchfootstepSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("gon_step1"),
                    AssetBundle.LoadAsset<AudioClip>("gon_step2"),
                    AssetBundle.LoadAsset<AudioClip>("gon_step3"),
                    AssetBundle.LoadAsset<AudioClip>("gon_step4"),
                    AssetBundle.LoadAsset<AudioClip>("gon_step5"),
                    AssetBundle.LoadAsset<AudioClip>("gon_step6"),
                    };

                    GonarchsackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("gon_impact1"),
                    };

                    GonarchdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("gon_death"),
                    AssetBundle.LoadAsset<AudioClip>("gon_die1"),
                    AssetBundle.LoadAsset<AudioClip>("gon_die2"),
                    };

                    GonarchattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("gon_attack1"),
                    AssetBundle.LoadAsset<AudioClip>("gon_attack2"),
                    AssetBundle.LoadAsset<AudioClip>("gon_attack3"),
                    AssetBundle.LoadAsset<AudioClip>("gon_attack4"),
                    AssetBundle.LoadAsset<AudioClip>("gon_attack5"),
                    };

                    GonarchattackHitSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("gon_swish1"),
                    AssetBundle.LoadAsset<AudioClip>("gon_thump1"),
                    };

                    GonarchbirthSounds = new AudioClip[] // so sexy :drooling_face: (I have a pregnancy fetish)
                    {
                    AssetBundle.LoadAsset<AudioClip>("gon_birth1"),
                    AssetBundle.LoadAsset<AudioClip>("gon_birth2"),
                    AssetBundle.LoadAsset<AudioClip>("gon_birth3"),
                    };

                    GonarchpainSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("gon_pain1"),
                    AssetBundle.LoadAsset<AudioClip>("gon_pain2"),
                    AssetBundle.LoadAsset<AudioClip>("gon_pain3"),
                    AssetBundle.LoadAsset<AudioClip>("gon_pain4"),
                    AssetBundle.LoadAsset<AudioClip>("gon_pain5"),
                    AssetBundle.LoadAsset<AudioClip>("gon_pain6"),
                    AssetBundle.LoadAsset<AudioClip>("gon_pain7"),
                    AssetBundle.LoadAsset<AudioClip>("gon_pain8"),
                    };

                    GonarchLairSounds = new AudioClip[]
                    {
                        AssetBundle.LoadAsset<AudioClip>("gon_shield1"),
                        AssetBundle.LoadAsset<AudioClip>("homing_beacon_h01"),
                        AssetBundle.LoadAsset<AudioClip>("hub_energyburst02"),
                        AssetBundle.LoadAsset<AudioClip>("tc_12_portalsuck"),
                        AssetBundle.LoadAsset<AudioClip>("tc_14_beamhit"),
                        AssetBundle.LoadAsset<AudioClip>("gon_breath3"),
                        AssetBundle.LoadAsset<AudioClip>("gon_breath4"),
                        AssetBundle.LoadAsset<AudioClip>("gon_roar1"),
                    };

                    PitwormidleSounds = new AudioClip[]
{
    AssetBundle.LoadAsset<AudioClip>("pit_worm_idle1"),
    AssetBundle.LoadAsset<AudioClip>("pit_worm_idle2"),
    AssetBundle.LoadAsset<AudioClip>("pit_worm_idle3"),
};

                    PitwormalertSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("pit_worm_alert"),
    AssetBundle.LoadAsset<AudioClip>("pit_worm_alert(scream)"),
    AssetBundle.LoadAsset<AudioClip>("pit_worm_angry1"),
    AssetBundle.LoadAsset<AudioClip>("pit_worm_angry2"),
    AssetBundle.LoadAsset<AudioClip>("pit_worm_angry3"),
                    };

                    PitwormmeleeAttackSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("pit_worm_attack_swipe1"),
    AssetBundle.LoadAsset<AudioClip>("pit_worm_attack_swipe2"),
    AssetBundle.LoadAsset<AudioClip>("pit_worm_attack_swipe3"),
                    };

                    PitwormrangedAttackSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("pit_worm_attack_eyeblast"),
    AssetBundle.LoadAsset<AudioClip>("pit_worm_attack_eyeblast_impact"),
                    };

                    PitwormpainSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("pit_worm_flinch1"),
    AssetBundle.LoadAsset<AudioClip>("pit_worm_flinch2"),
                    };

                    PitwormdeathSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("pit_worm_death"),
                    };


                    // IDLE
                    VortigoreidleSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("voltigore_idle1"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_idle2"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_idle3"),
                    };

                    // ALERT
                    VortigorealertSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("voltigore_alert1"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_alert2"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_alert3"),
                    };

                    // COMMUNICATION
                    VortigorecommunicateSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("voltigore_communicate1"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_communicate2"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_communicate3"),
                    };

                    // MELEE ATTACK
                    VortigoremeleeAttackSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("voltigore_attack_melee1"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_attack_melee2"),
                    };

                    // RANGED ATTACK (SHOCK)
                    VortigorerangedAttackSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("voltigore_attack_shock"),
                    };

                    // PAIN
                    VortigorepainSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("voltigore_pain1"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_pain2"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_pain3"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_pain4"),
                    };

                    // DEATH
                    VortigoredeathSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("voltigore_die1"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_die2"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_die3"),
                    };

                    // FOOTSTEPS + RUN GRUNTS
                    VortigorefootstepSounds = new AudioClip[]
                    {
    AssetBundle.LoadAsset<AudioClip>("voltigore_footstep1"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_footstep2"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_footstep3"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_run_grunt1"),
    AssetBundle.LoadAsset<AudioClip>("voltigore_run_grunt2"),
                    };


                    // there are 9 idle sounds, the first one being vort_bm_idle01
                    // automatically add them to VortigauntidleSounds array
                    VortigauntidleSounds = new AudioClip[8];

                    for (int i = 0; i < VortigauntidleSounds.Length; i++)
                    {
                        string clipName = $"vort_bm_idle{(i + 1).ToString("D2")}";
                        VortigauntidleSounds[i] = AssetBundle.LoadAsset<AudioClip>(clipName);
                    }

                    // same here, but with 5 + an extra one that has an 8 for some reason
                    // first clip name is vort_bm_alert01
                    VortigauntalertSounds = new AudioClip[6];

                    for (int i = 0; i < VortigauntalertSounds.Length; i++)
                    {
                        string clipName =
                            i == 5 ? "vort_bm_alert08" : $"vort_bm_alert{(i + 1).ToString("D2")}";
                        VortigauntalertSounds[i] = AssetBundle.LoadAsset<AudioClip>(clipName);
                    }

                    VortigauntattackHitSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("vort_attack_shoot3"),
                    AssetBundle.LoadAsset<AudioClip>("vort_attack_shoot4"),
                    };
                    VortigauntattackMissSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("vort_attack_shoot"),
                    AssetBundle.LoadAsset<AudioClip>("vort_attack_shoot1"),
                    AssetBundle.LoadAsset<AudioClip>("vort_attack_shoot2"),
                    };
                    VortigauntpainSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("vort_bm_pain01"),
                    AssetBundle.LoadAsset<AudioClip>("vort_bm_pain02"),
                    AssetBundle.LoadAsset<AudioClip>("vort_bm_pain03"),
                    AssetBundle.LoadAsset<AudioClip>("vort_bm_pain04"),
                    };
                    VortigauntdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("vort_bm_death01"),
                    AssetBundle.LoadAsset<AudioClip>("vort_bm_death02"),
                    AssetBundle.LoadAsset<AudioClip>("vort_bm_death03"),
                    AssetBundle.LoadAsset<AudioClip>("vort_bm_death04"),
                    AssetBundle.LoadAsset<AudioClip>("vort_bm_death05"),
                    };
                    VortigauntzapSounds = VortigauntattackHitSounds;
                    vorticahrge = AssetBundle.LoadAsset<AudioClip>("warning_short_dry");

                    RoachwalkSounds = new AudioClip[]
                    {
                        AssetBundle.LoadAsset<AudioClip>("rch_walk"),
                    };
                    RoachsmashSounds = new AudioClip[]
                    {
                        AssetBundle.LoadAsset<AudioClip>("rch_smash"),
                    };
                    RoachdeathSounds = new AudioClip[]
                    {
                        AssetBundle.LoadAsset<AudioClip>("rch_die"),
                    };

                    TauCannonchargeSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("tau_gauss_spinup"),
                    };
                    TauCannonfireSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("tau_single"),
                    AssetBundle.LoadAsset<AudioClip>("tau_single01"),
                    AssetBundle.LoadAsset<AudioClip>("tau_single02"),
                    AssetBundle.LoadAsset<AudioClip>("tau_single2"),
                    AssetBundle.LoadAsset<AudioClip>("tau_single03"),
                    };

                    TauCannonaftershockSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("tau_gauss_undercharge"),
                    };
                    TauCannonoverchargeSound = AssetBundle.LoadAsset<AudioClip>(
                        "tau_gauss_overcharged"
                    );
                    TauCannonspinUpSound = TauCannonchargeSounds[0];

                    NihilanthattackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("nihilanth_attack01"),
                    AssetBundle.LoadAsset<AudioClip>("nihilanth_attack02"),
                    AssetBundle.LoadAsset<AudioClip>("nihilanth_attack03"),
                    };
                    NihilanthballSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("pportal_throw_attack01"),
                    };
                    NihilanthdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("nihilanth_death01"),
                    };
                    NihilanthlaughSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("nihilanth_chuckle01"),
                    AssetBundle.LoadAsset<AudioClip>("nihilanth_chuckle02"),
                    AssetBundle.LoadAsset<AudioClip>("nihilanth_chuckle03"),
                    AssetBundle.LoadAsset<AudioClip>("nihilanth_chuckle04"),
                    };
                    NihilanthpainSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("nihilanth_pain01"),
                    };
                    NihilanthrechargeSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("breath1"),
                    };
                    NihilanthzapSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("pportal_hangloop"),
                    };

                    #region Scientist Sounds

                    // lowk dr kleiner is hot asf
                    ScientistidleSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("donuteater"), // Do you know who ate all the donuts?
                    AssetBundle.LoadAsset<AudioClip>("weartie"), // Why do we all have to wear these ridiculous ties?
                    AssetBundle.LoadAsset<AudioClip>("purereadings"), // Wouldn't it be fantastic if we could get pure readings?
                    AssetBundle.LoadAsset<AudioClip>("noidea"), // You have no idea what is going on, do you?
                    AssetBundle.LoadAsset<AudioClip>("nogrant"), // Well, there goes our grant money.
                    AssetBundle.LoadAsset<AudioClip>("newsample"), // Any idea what this new sample is?
                    AssetBundle.LoadAsset<AudioClip>("neverseen"), // Facinating. I've never seen anything like it.
                    AssetBundle.LoadAsset<AudioClip>("hungryyet"), // Is anyone else getting hungry?
                    AssetBundle.LoadAsset<AudioClip>("howinteresting"), // How interesting, just look at that!
                    AssetBundle.LoadAsset<AudioClip>("fascinating"), // Don't you find this fascinating?
                    };
                    ScientistpanicSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("scream01"),
                    AssetBundle.LoadAsset<AudioClip>("scream02"),
                    AssetBundle.LoadAsset<AudioClip>("scream03"),
                    AssetBundle.LoadAsset<AudioClip>("scream04"),
                    AssetBundle.LoadAsset<AudioClip>("scream05"),
                    AssetBundle.LoadAsset<AudioClip>("scream06"),
                    AssetBundle.LoadAsset<AudioClip>("scream07"),
                    AssetBundle.LoadAsset<AudioClip>("scream08"),
                    AssetBundle.LoadAsset<AudioClip>("scream09"),
                    AssetBundle.LoadAsset<AudioClip>("scream10"),
                    AssetBundle.LoadAsset<AudioClip>("scream11"),
                    AssetBundle.LoadAsset<AudioClip>("scream12"),
                    AssetBundle.LoadAsset<AudioClip>("scream13"),
                    AssetBundle.LoadAsset<AudioClip>("scream14"),
                    AssetBundle.LoadAsset<AudioClip>("scream15"),
                    AssetBundle.LoadAsset<AudioClip>("scream16"),
                    AssetBundle.LoadAsset<AudioClip>("scream17"),
                    AssetBundle.LoadAsset<AudioClip>("scream18"),
                    AssetBundle.LoadAsset<AudioClip>("scream19"),
                    AssetBundle.LoadAsset<AudioClip>("scream20"),
                    AssetBundle.LoadAsset<AudioClip>("scream21"),
                    AssetBundle.LoadAsset<AudioClip>("scream22"),
                    AssetBundle.LoadAsset<AudioClip>("scream23"),
                    AssetBundle.LoadAsset<AudioClip>("scream24"),
                    AssetBundle.LoadAsset<AudioClip>("scream25"),
                    };
                    ScientistpainSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("pain1s"),
                    AssetBundle.LoadAsset<AudioClip>("pain2s"),
                    AssetBundle.LoadAsset<AudioClip>("pain3s"),
                    AssetBundle.LoadAsset<AudioClip>("pain4s"),
                    AssetBundle.LoadAsset<AudioClip>("pain5s"),
                    AssetBundle.LoadAsset<AudioClip>("pain6s"),
                    AssetBundle.LoadAsset<AudioClip>("pain7s"),
                    AssetBundle.LoadAsset<AudioClip>("pain8s"),
                    AssetBundle.LoadAsset<AudioClip>("pain9s"),
                    AssetBundle.LoadAsset<AudioClip>("pain10s"),
                    };
                    ScientisthealSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("heal1"),
                    AssetBundle.LoadAsset<AudioClip>("heal2"),
                    AssetBundle.LoadAsset<AudioClip>("heal3"),
                    AssetBundle.LoadAsset<AudioClip>("heal4"),
                    AssetBundle.LoadAsset<AudioClip>("heal5"),
                    };
                    ScientistdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("die1"),
                    AssetBundle.LoadAsset<AudioClip>("die2"),
                    AssetBundle.LoadAsset<AudioClip>("die3"),
                    AssetBundle.LoadAsset<AudioClip>("die4"),
                    };
                    ScientistfollowSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("yesletsgo"), // "Yes, let's go!" shut the fuck up.
                    };
                    ScientiststaySounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("stop1"),
                    AssetBundle.LoadAsset<AudioClip>("stop2"),
                    AssetBundle.LoadAsset<AudioClip>("stop3"),
                    AssetBundle.LoadAsset<AudioClip>("stop4"),
                    AssetBundle.LoadAsset<AudioClip>("stop5"),
                    };

                    #endregion Scientist Sounds

                    #region Barney Sounds

                    BC_greetingSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("btfagget_hellonicesuit"),
                    AssetBundle.LoadAsset<AudioClip>("btfagget_mrfreeman"),
                    AssetBundle.LoadAsset<AudioClip>("btfagget_howdy"),
                    AssetBundle.LoadAsset<AudioClip>("btfagget_howyoudoing"),
                    AssetBundle.LoadAsset<AudioClip>("btfagget_heyfella"),
                    AssetBundle.LoadAsset<AudioClip>("btfagget_heybuddy"),
                    };
                    string[] clipNames =
                    {
                    "btfagget_workingonstuff",
                    "btfagget_whatsgoingon",
                    "btfagget_youeverseen",
                    "btfagget_thinking",
                    "btfagget_targetpractice",
                    "btfagget_survive",
                    "btfagget_getanyworse",
                };

                    BC_idleTalkSounds = clipNames
                        .Select(name => AssetBundle.LoadAsset<AudioClip>(name))
                        .ToArray();
                    BC_followSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("btfagget_teamup1"),
                    AssetBundle.LoadAsset<AudioClip>("btfagget_teamup2"),
                    };
                    BC_attackSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("btfagget_ba_attack1"),
                    };
                    BC_painSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("btfagget_ba_pain1"),
                    AssetBundle.LoadAsset<AudioClip>("btfagget_ba_pain2"),
                    AssetBundle.LoadAsset<AudioClip>("btfagget_ba_pain3"),
                    };
                    BC_deathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("btfagget_ba_die1"),
                    AssetBundle.LoadAsset<AudioClip>("btfagget_ba_die2"),
                    AssetBundle.LoadAsset<AudioClip>("btfagget_ba_die3"),
                    };
                    BC_shootSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("btfagget_ba_attack2"), // who the FUCK named barney bt fagget im coming for you
                    };
                    BC_angrySounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("btfagget_ba_pissme"),
                    };

                    #endregion Barney Sounds

                    #region Turret Stuff

                    TurretfireSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("turr_tu_fire1"),
                    };
                    TurretpingSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("turr_tu_ping"),
                    };
                    TurretactiveSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("turr_tu_active"),
                    AssetBundle.LoadAsset<AudioClip>("turr_tu_active2"),
                    };
                    TurretdeathSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("turr_tu_die"),
                    AssetBundle.LoadAsset<AudioClip>("turr_tu_die2"),
                    AssetBundle.LoadAsset<AudioClip>("turr_tu_die3"),
                    };
                    TurretdeploySounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("turr_tu_deploy"),
                    };
                    TurretspinUpSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("turr_tu_spinup"),
                    };
                    TurretspinDownSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("turr_tu_spindown"),
                    };
                    TurretsearchSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("turr_tu_search"),
                    };
                    TurretalertSounds = new AudioClip[]
                    {
                    AssetBundle.LoadAsset<AudioClip>("turr_tu_alert"),
                    };

                    #endregion Turret Stuff

                    var hevSuit = new GameObject("H.E.V MARK 4").AddComponent<HEVSuit>();

                    hevSuit.soundPlayer = hevSuit.gameObject.AddComponent<AudioSource>();
                    hevSuit.soundPlayer.outputAudioMixerGroup = mainMixer.FindMatchingGroups("HEV")[0];

                    string[] allHEVAssetNames = AssetBundle.GetAllAssetNames();
                    int assetHEVCount = allHEVAssetNames.Length;

                    for (int i = 0; i < assetHEVCount; i++)
                    {
                        string assetPath = allHEVAssetNames[i];

                        int startIndex = assetPath.LastIndexOf('/') + 1;
                        int extIndex = assetPath.LastIndexOf('.');
                        if (extIndex <= startIndex)
                            continue;

                        string fileName = assetPath.Substring(startIndex, extIndex - startIndex);

                        if (
                            fileName.Length > 4
                            && fileName[0] == 'h'
                            && fileName[1] == 'e'
                            && fileName[2] == 'v'
                            && fileName[3] == '_'
                        )
                        {
                            AudioClip clip = AssetBundle.LoadAsset<AudioClip>(assetPath);
                            string key = fileName.Substring(4);
                            hevSuit.soundEffects[key] = clip;
                            hevSuit.captionTokens[clip] = key;
                        }
                    }
                    displacerCannonObject = AssetBundle.LoadAsset<GameObject>("Displacer_P");
                    displacerCannonProjectilePrefab = AssetBundle.LoadAsset<GameObject>("DisplacerShot_P");
                    displacerCannonBoomPrefab = AssetBundle.LoadAsset<GameObject>("DisplacerCumshot_P");
                    displacerCannonAudioClips.Add("displacer_self", AssetBundle.LoadAsset<AudioClip>("displacer_self"));
                    displacerCannonAudioClips.Add("displacer_spin", AssetBundle.LoadAsset<AudioClip>("displacer_spin"));

                    List<AudioClip> tempHEV = new List<AudioClip>();
                    for (int i = 0; i < assetHEVCount; i++)
                    {
                        string assetPath = allHEVAssetNames[i];

                        int startIndex = assetPath.LastIndexOf('/') + 1;
                        int extIndex = assetPath.LastIndexOf('.');
                        if (extIndex <= startIndex)
                            continue;

                        string fileName = assetPath.Substring(startIndex, extIndex - startIndex);

                        if (
                            fileName.Length > 3
                            && fileName[0] == 'h'
                            && fileName[1] == 'z'
                            && fileName[2] == 'v'
                        )
                        {
                            tempHEV.Add(AssetBundle.LoadAsset<AudioClip>(assetPath));
                        }
                    }

                    achiveGotten = AssetBundle.LoadAsset<AudioClip>("achievement");

                    hevFailureSounds = tempHEV.ToArray();

                    for (int i = 0; i < assetHEVCount; i++)
                    {
                        string assetPath = allHEVAssetNames[i];

                        int startIndex = assetPath.LastIndexOf('/') + 1;
                        int extIndex = assetPath.LastIndexOf('.');
                        if (extIndex <= startIndex)
                            continue;

                        string fileName = assetPath.Substring(startIndex, extIndex - startIndex);

                        if (
                            fileName.Length > 7
                            && fileName[0] == 'j'
                            && fileName[1] == 'u'
                            && fileName[2] == 'm'
                            && fileName[3] == 'p'
                            && fileName[4] == 'm'
                            && fileName[5] == 'o'
                            && fileName[6] == 'd'
                            && fileName[7] == '_'
                        )
                        {
                            AudioClip clip = AssetBundle.LoadAsset<AudioClip>(assetPath);
                            string key = fileName.Substring(8);
                            HEVLongJumpModule.jumpSounds.Add(
                                new HEVLongJumpModule.JumpModSound(clip, key)
                            );
                        }
                    }

                    for (int i = 0; i < assetHEVCount; i++)
                    {
                        string assetPath = allHEVAssetNames[i];

                        int startIndex = assetPath.LastIndexOf('/') + 1;
                        int extIndex = assetPath.LastIndexOf('.');
                        if (extIndex <= startIndex)
                            continue;

                        string fileName = assetPath.Substring(startIndex, extIndex - startIndex);

                        if (
                            fileName.Length > 6
                            && fileName[0] == 'b'
                            && fileName[1] == 'o'
                            && fileName[2] == 'o'
                            && fileName[3] == 't'
                            && fileName[4] == 'u'
                            && fileName[5] == 'p'
                            && fileName[6] == '_'
                        )
                        {
                            AudioClip clip = AssetBundle.LoadAsset<AudioClip>(assetPath);
                            string key = fileName.Substring(7);
                            HEVLongJumpModule.jumpSounds.Add(
                                new HEVLongJumpModule.JumpModSound(clip, key)
                            );
                        }
                    }

                    var bmas = new GameObject(
                        "Black Mesa Announcement System (BMAS)"
                    ).AddComponent<BMAS>();

                    bmas.soundPlayer = bmas.gameObject.AddComponent<AudioSource>();

                    string[] allBMASAssetNames = AssetBundle.GetAllAssetNames();
                    int assetBMASCount = allBMASAssetNames.Length;

                    for (int i = 0; i < assetBMASCount; i++)
                    {
                        string assetPath = allBMASAssetNames[i];

                        int startIndex = assetPath.LastIndexOf('/') + 1;
                        int extIndex = assetPath.LastIndexOf('.');
                        if (extIndex <= startIndex)
                            continue;

                        string fileName = assetPath.Substring(startIndex, extIndex - startIndex);

                        if (
                            fileName.Length > 4
                            && fileName[0] == 'b'
                            && fileName[1] == 'm'
                            && fileName[2] == 'a'
                            && fileName[3] == 's'
                            && fileName[4] == '_'
                        )
                        {
                            AudioClip clip = AssetBundle.LoadAsset<AudioClip>(assetPath);
                            string key = fileName.Substring(5);
                            bmas.soundEffects[key] = clip;
                        }
                    }

                    gibSound = AssetBundle.LoadAsset<AudioClip>("nppl_gib");

                    Music2D = new GameObject("GPhys Music Player").AddComponent<AudioSource>();
                    Music2D.outputAudioMixerGroup = mainMixer.FindMatchingGroups("Music")[0];
                    Suspence2D = new GameObject("GPhys Suspence Player").AddComponent<AudioSource>();
                    Horror2D = new GameObject("GPhys Horror Player").AddComponent<AudioSource>();

                    SpawnSFX = AssetBundle.LoadAsset<AudioClip>("airboat_gun_lastshot2");
                    boomSFX = AssetBundle.LoadAsset<AudioClip>("explode00");
                    RocketLauncherSounds[1] = boomSFX; // ???? why???
                                                       // why not :3
                    Debug.Log("Loaded audio clips successfully.");

                    #endregion Load Audio

                    #region Load Prefabs

                    PhysicPrefabs.Add(AssetBundle.LoadAsset<GameObject>("Template"));
                    PhysicPrefabs.Add(AssetBundle.LoadAsset<GameObject>("Barrel_P"));
                    PhysicPrefabs.Add(AssetBundle.LoadAsset<GameObject>("TungstenCube"));
                    PhysGunPrefab = AssetBundle.LoadAsset<GameObject>("PhysGun_P");
                    BombPrefab = AssetBundle.LoadAsset<GameObject>("Bomb_P");
                    ToolGunPrefab = AssetBundle.LoadAsset<GameObject>("ToolGun_P");
                    HeadcrabPrefab = AssetBundle.LoadAsset<GameObject>("Headcrab_P");
                    HeadcrabSlowPrefab = AssetBundle.LoadAsset<GameObject>("SlowHeadcrab_P");
                    HeadcrabPoisionPrefab = AssetBundle.LoadAsset<GameObject>("PoisonHeadcrab_P");
                    HeadcrabBabyPrefab = AssetBundle.LoadAsset<GameObject>("BabyHeadcrab_P"); // used by gonarch but is spawnable by toolgun
                    HoundeyePrefab = AssetBundle.LoadAsset<GameObject>("Houndeye_P");
                    HotDogHoundeyePrefab = AssetBundle.LoadAsset<GameObject>("Hoteye_P"); // houndeye with a hotdog costume, adorable (or a suicidal houndeye)
                    KnockbackHoundeyePrefab = AssetBundle.LoadAsset<GameObject>("KnockbackHoundeye_P"); // idk
                    StarvedHoundeyePrefab = AssetBundle.LoadAsset<GameObject>("StarvedHoundeye_P"); // skinny houndeye, someone should've fed him, he looks like he needs food badly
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
                    CumLauncherPrefab = AssetBundle.LoadAsset<GameObject>("CumLauncher_P");
                    RocketProjectilePrefab = AssetBundle.LoadAsset<GameObject>("RocketProjectile_P");
                    BarnaclePrefab = AssetBundle.LoadAsset<GameObject>("Barnacle_P");
                    GunShipPrefab = AssetBundle.LoadAsset<GameObject>("Gunship_P");
                    StriderPrefab = AssetBundle.LoadAsset<GameObject>("Strider_P");
                    JalopyPrefab = AssetBundle.LoadAsset<GameObject>("Jalopy_P");
                    GonarchPrefab = AssetBundle.LoadAsset<GameObject>("Gonarch_P");
                    GonarchFootParticlePrefab = AssetBundle.LoadAsset<GameObject>("GonarchStep_P");
                    mortarPrefab = AssetBundle.LoadAsset<GameObject>("Mortar_P"); // looks ass tbh
                    mortarBoomPrefab = AssetBundle.LoadAsset<GameObject>("MortarBoom_P");
                    NihilanthPrefab = AssetBundle.LoadAsset<GameObject>("Nihilanth_P");
                    energyBallPrefab = AssetBundle.LoadAsset<GameObject>("EnergyBall_P");
                    ScientistPrefab = AssetBundle.LoadAsset<GameObject>("Scientist_P");
                    CityScannerPrefab = AssetBundle.LoadAsset<GameObject>("CityScanner_P");
                    ManHackPrefab = AssetBundle.LoadAsset<GameObject>("ManHack_P");
                    AntlionPrefab = AssetBundle.LoadAsset<GameObject>("Antlion_P");
                    AntlionGuardPrefab = AssetBundle.LoadAsset<GameObject>("AntlionGuard_P");
                    BarneyCalhounPrefab = AssetBundle.LoadAsset<GameObject>("BarneyCalhoun_P");
                    bloodPrefab = AssetBundle.LoadAsset<GameObject>("BloodShot_P");
                    BulletHoleBloodPrefab = bloodPrefab;
                    TurretPrefab = AssetBundle.LoadAsset<GameObject>("Turret_P");
                    MantaPrefab = AssetBundle.LoadAsset<GameObject>("Manta_P");
                    BoidPrefab = AssetBundle.LoadAsset<GameObject>("Boid_P");
                    XenTreePrefab = AssetBundle.LoadAsset<GameObject>("XenTree_P");
                    GargauntuaPrefab = AssetBundle.LoadAsset<GameObject>("Gargantua_P");
                    CrowbarPrefab = AssetBundle.LoadAsset<GameObject>("Crowbar_P");
                    RollerMinePrefab = AssetBundle.LoadAsset<GameObject>("RollerMine_P");
                    XenPlantLightPrefab = AssetBundle.LoadAsset<GameObject>("XenPlantLight_P");
                    XenSporePrefab = AssetBundle.LoadAsset<GameObject>("XenSpore_P");
                    XenSporeSmallPrefab = AssetBundle.LoadAsset<GameObject>("XenSporeSmall_P");
                    XenSporeMediumPrefab = AssetBundle.LoadAsset<GameObject>("XenSporeMedium_P");
                    XenSporeCloudPrefab = AssetBundle.LoadAsset<GameObject>("XenSporeCloud_P");
                    PlanePrefab = AssetBundle.LoadAsset<GameObject>("Plane_P");
                    VortigauntPrefab = AssetBundle.LoadAsset<GameObject>("Vortigaunt_P");
                    VortiGauntChargeEffect = AssetBundle.LoadAsset<GameObject>("ChargeEffectVorti_P");
                    VortiGauntZapEffect = AssetBundle.LoadAsset<GameObject>("ZapEffectVorti_P");
                    TauCannonPrefab = AssetBundle.LoadAsset<GameObject>("TauCannon_P");
                    AlienGruntPrefab = AssetBundle.LoadAsset<GameObject>("AlienGrunt_P");
                    HornetPrefab = AssetBundle.LoadAsset<GameObject>("Hornet_P");
                    AlienControllerprefab = AssetBundle.LoadAsset<GameObject>("AlienController_P");
                    ACenergyBallPrefab = AssetBundle.LoadAsset<GameObject>("EnergyOrb_P");
                    ACheadBallPrefab = AssetBundle.LoadAsset<GameObject>("EnergyHeadOrb_P");
                    LongJumpModel = AssetBundle.LoadAsset<GameObject>("HEVLongJump_P");
                    ZombiePrefab = AssetBundle.LoadAsset<GameObject>("Zombie_P");
                    ZombieHEVPrefab = AssetBundle.LoadAsset<GameObject>("HEVZombie_P");
                    IchthyosaurPrefab = AssetBundle.LoadAsset<GameObject>("Ichthyosaur_P");
                    LeechPrefab = AssetBundle.LoadAsset<GameObject>("Leech_P");
                    ProtozoanPrefab = AssetBundle.LoadAsset<GameObject>("Protozoan_P");
                    ChumtoadPrefab = AssetBundle.LoadAsset<GameObject>("Chumtoad_P");
                    TentaclePrefab = AssetBundle.LoadAsset<GameObject>("Tentacle_P");
                    SnarkPrefab = AssetBundle.LoadAsset<GameObject>("Snark_P");
                    SnarkNestPrefab = AssetBundle.LoadAsset<GameObject>("SnarkNest_P");
                    BugPrefab = AssetBundle.LoadAsset<GameObject>("Bug_P");
                    HairPrefab = AssetBundle.LoadAsset<GameObject>("Hair_P");
                    BatteryPrefab = AssetBundle.LoadAsset<GameObject>("Battery_P");
                    humanGruntPrefab = AssetBundle.LoadAsset<GameObject>("HumanGrunt_P");
                    GrenadePrefab = AssetBundle.LoadAsset<GameObject>("Grenade_P");
                    PitdronePrefab = AssetBundle.LoadAsset<GameObject>("PitDrone_P");
                    Pitdrone.spikeProjectilePrefab = AssetBundle.LoadAsset<GameObject>("PitdroneHorn_P");
                    ShockRoachPrefab = AssetBundle.LoadAsset<GameObject>("ShockRoach_P");
                    VortigorePrefab = AssetBundle.LoadAsset<GameObject>("Vortigore_P");
                    BabyVortigorePrefab = AssetBundle.LoadAsset<GameObject>("VortigoreBaby_P");
                    Vortigore.electricBallPrefab = AssetBundle.LoadAsset<GameObject>("VortigoreProjectile_P");
                    Vortigore.electricBallExplosionPrefab = AssetBundle.LoadAsset<GameObject>("VortigoreProjectileBoom_P");
                    ShockTrooperPrefab = AssetBundle.LoadAsset<GameObject>("ShockTrooper_P");
                    ShockTrooper.sporeGrenadePrefab = AssetBundle.LoadAsset<GameObject>("SporeGrenade_P");
                    ShockTrooper.sporeGrenadePrefabBoom = AssetBundle.LoadAsset<GameObject>("SporeGrenadeBoom_P");
                    ShockTrooper.shockBeamPrefab = AssetBundle.LoadAsset<GameObject>("ShockProjectile_P");
                    ShockTrooper.shockBeamPrefabBoom = AssetBundle.LoadAsset<GameObject>("ShockProjectileBoom_P");
                    SpritePrefab = AssetBundle.LoadAsset<GameObject>("Sprite_P");
                    PitwormPrefab = AssetBundle.LoadAsset<GameObject>("Pitworm_P"); // finally! an npc that DOESNT need a ragdoll counterpart! or any static props for that matter!
                    GenewormPrefab = AssetBundle.LoadAsset<GameObject>("Geneworm_P");
                    GenewormbothEyesOpen = AssetBundle.LoadAsset<Texture2D>("geneworm_eye1");
                    GenewormbothEyesClosed = AssetBundle.LoadAsset<Texture2D>("geneworm_eye4");
                    GenewormleftEyeClosed = AssetBundle.LoadAsset<Texture2D>("geneworm_lefteyeclosed");
                    GenewormrightEyeClosed = AssetBundle.LoadAsset<Texture2D>("geneworm_righteyeclosed");
                    Geneworm.biotoxinProjectilePrefab = AssetBundle.LoadAsset<GameObject>("BiotoxinProjectile_P");
                    RoachPrefab = AssetBundle.LoadAsset<GameObject>("Roach_P");
                    ControlSpherePrefab = AssetBundle.LoadAsset<GameObject>("ControlSphere_P");
                    ArcherPrefab = AssetBundle.LoadAsset<GameObject>("Archer_P");
                    ApachePrefab = AssetBundle.LoadAsset<GameObject>("Apache_P");
                    ApacheRocketPrefab = AssetBundle.LoadAsset<GameObject>("ApacheMissile_P");
                    Apache.RocketPrefab = ApacheRocketPrefab;

                    #region Ragdoll Counterparts (not spawnable)

                    ScientistCounterpart = AssetBundle.LoadAsset<GameObject>("ScientistRagdoll_P");
                    SlowHeadcrabCounterpart = AssetBundle.LoadAsset<GameObject>("SlowHeadcrabRagdoll_P");
                    BarneyCalhounCounterpart = AssetBundle.LoadAsset<GameObject>("BarneyCalhounRagdoll_P");
                    HeadcrabCounterpart = AssetBundle.LoadAsset<GameObject>("HeadcrabRagdoll_P");
                    PoisonHeadcrabCounterpart = AssetBundle.LoadAsset<GameObject>("PoisonHeadcrabRagdoll_P");
                    BabyHeadcrabCounterpart = AssetBundle.LoadAsset<GameObject>("BabyHeadcrabRagdoll_P");
                    HoundeyeCounterpart = AssetBundle.LoadAsset<GameObject>("HoundeyeRagdoll_P");
                    KBHoundeyeCounterpart = AssetBundle.LoadAsset<GameObject>("KnockbackHoundeyeRagdoll_P");
                    BullsquidCounterpart = AssetBundle.LoadAsset<GameObject>("BullsquidRagdoll_P");
                    AntlionCounterpart = AssetBundle.LoadAsset<GameObject>("AntlionRagdoll_P");
                    ZombieCounterpart = AssetBundle.LoadAsset<GameObject>("ZombieRagdoll_P");
                    HEVZombieCounterpart = AssetBundle.LoadAsset<GameObject>("HEVZombieRagdoll_P");
                    VortigauntCounterpart = AssetBundle.LoadAsset<GameObject>("VortigauntRagdoll_P");
                    HumanGruntCounterpart = AssetBundle.LoadAsset<GameObject>("HumanGruntRagdoll_P");
                    StriderCounterpart = AssetBundle.LoadAsset<GameObject>("StriderRagdoll_P");
                    PitdroneCounterpart = AssetBundle.LoadAsset<GameObject>("PitdroneRagdoll_P");
                    ShockRoachCounterpart = AssetBundle.LoadAsset<GameObject>("ShockRoachRagdoll_P");
                    VortigoreCounterpart = AssetBundle.LoadAsset<GameObject>("VortigoreRagdoll_P");
                    BabyVortigoreCounterpart = AssetBundle.LoadAsset<GameObject>("VortigoreBabyRagdoll_P");
                    ShockTrooperCounterpart = AssetBundle.LoadAsset<GameObject>("ShockTrooperRagdoll_P");

                    #endregion Ragdoll Counterparts (not spawnable)

                    BloodSystem.BloodPrefab = bloodPrefab;
                    DecalSystem.bulletHolePrefab = BulletHolePrefab;
                    DecalSystem.bulletHoleBloodPrefab = BulletHoleBloodPrefab;

                    // porting over to GPhysObject so its cleaner
                    GPhysObject CreateGPhysObject(GameObject prefab, Action<Vector3, Quaternion> onSpawn, GPhysObject.Data data, Func<Vector3, Quaternion, GameObject> spawnFunc, Action<Vector3> raycastedSpawn = null)
                    {
                        var gphysObj = new GPhysObject();
                        gphysObj.Prefab = prefab;
                        gphysObj.SpawnAction = onSpawn;
                        gphysObj.RaycastedSpawnAction = raycastedSpawn;
                        gphysObj.Info = data;
                        gphysObj.SpawnFunc = spawnFunc;
                        return gphysObj;
                    }

                    // all actions are something like Spawn* (* is the name of the thing)
                    allPrefabs.AddRange(
                        PhysicPrefabs.Select(p =>
                            CreateGPhysObject(
                                p,
                                (pos, rot) => SpawnPhysicObject(p, pos, rot),
                                new GPhysObject.Data
                                {
                                    NickName = spawnableNames.TryGetValue(p.name, out var n) ? n : p.name,
                                    ObjectType = "Phys Objects"
                                },
                                (pos, rot) => SpawnPhysicObject(p, pos, rot)
                            )
                        )
                    );

                    allPrefabs.Add(CreateGPhysObject(
                        BatteryPrefab,
                        (pos, rot) => SpawnBattery(pos + new Vector3(0, 2, 2), rot),
                        new GPhysObject.Data { NickName = "Battery", ObjectType = "Phys Objects" },
                        (pos, rot) => SpawnBattery(pos + new Vector3(0, 2, 2), rot)
                    ));

                    // Weapons
                    allPrefabs.Add(CreateGPhysObject(PhysGunPrefab, (pos, rot) => SpawnPhysGun(pos, rot), new GPhysObject.Data { NickName = "PhysGun", ObjectType = "Weapons" }, (pos, rot) => SpawnPhysGun(pos, rot)));
                    allPrefabs.Add(CreateGPhysObject(ToolGunPrefab, (pos, rot) => SpawnToolGun(pos, rot), new GPhysObject.Data { NickName = "ToolGun", ObjectType = "Weapons" }, (pos, rot) => SpawnToolGun(pos, rot)));
                    allPrefabs.Add(CreateGPhysObject(BombPrefab, (pos, rot) => SpawnBomb(pos, rot), new GPhysObject.Data { NickName = "Bomb", ObjectType = "Weapons" }, (pos, rot) => SpawnBomb(pos, rot)));
                    allPrefabs.Add(CreateGPhysObject(PistolPrefab, (pos, rot) => SpawnPistol(pos, rot), new GPhysObject.Data { NickName = "Pistol", ObjectType = "Weapons" }, (pos, rot) => SpawnPistol(pos, rot)));
                    allPrefabs.Add(CreateGPhysObject(RocketLauncherPrefab, (pos, rot) => SpawnRocketLauncher(pos, rot), new GPhysObject.Data { NickName = "RocketLauncher", ObjectType = "Weapons" }, (pos, rot) => SpawnRocketLauncher(pos, rot)));
                    allPrefabs.Add(CreateGPhysObject(CumLauncherPrefab, (pos, rot) => SpawnRocketLauncher(pos, rot, RocketType.Mortar), new GPhysObject.Data { NickName = "CumLauncher", ObjectType = "Weapons" }, (pos, rot) => SpawnRocketLauncher(pos, rot, RocketType.Mortar)));
                    allPrefabs.Add(CreateGPhysObject(StasisCannonPrefab, (pos, rot) => SpawnStasisCannon(pos, rot), new GPhysObject.Data { NickName = "StasisCannon", ObjectType = "Weapons" }, (pos, rot) => SpawnStasisCannon(pos, rot)));
                    allPrefabs.Add(CreateGPhysObject(MagnetPrefab, (pos, rot) => SpawnMagnet(pos + new Vector3(0, 8.6f, 0), rot), new GPhysObject.Data { NickName = "Magnet", ObjectType = "Weapons" }, (pos, rot) => SpawnMagnet(pos + new Vector3(0, 8.6f, 0), rot)));
                    allPrefabs.Add(CreateGPhysObject(CrowbarPrefab, (pos, rot) => SpawnCrowbar(pos, rot), new GPhysObject.Data { NickName = "Crowbar", ObjectType = "Weapons" }, (pos, rot) => SpawnCrowbar(pos, rot)));
                    allPrefabs.Add(CreateGPhysObject(TauCannonPrefab, (pos, rot) => SpawnTauCannon(pos, rot), new GPhysObject.Data { NickName = "Tau Cannon", ObjectType = "Weapons" }, (pos, rot) => SpawnTauCannon(pos, rot)));
                    allPrefabs.Add(CreateGPhysObject(LongJumpModel, (pos, rot) => SpawnHEVLongJumpModule(pos + new Vector3(0, 3, 5), rot), new GPhysObject.Data { NickName = "HEV Long Jump Module", ObjectType = "Weapons" }, (pos, rot) => SpawnHEVLongJumpModule(pos + new Vector3(0, 3, 5), rot)));
                    allPrefabs.Add(CreateGPhysObject(displacerCannonObject, (pos, rot) => SpawnDisplacerCannon(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Displacer Cannon", ObjectType = "Weapons" }, (pos, rot) => SpawnDisplacerCannon(pos + new Vector3(0, 2, 0), rot)));

                    // Entities
                    allPrefabs.Add(CreateGPhysObject(HeadcrabPrefab, (pos, rot) => SpawnHeadcrab(pos, rot), new GPhysObject.Data { NickName = "Fast Headcrab", ObjectType = "Entities" }, (pos, rot) => SpawnHeadcrab(pos, rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(HeadcrabSlowPrefab, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Normal), new GPhysObject.Data { NickName = "Headcrab", ObjectType = "Entities" }, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Normal).gameObject));
                    allPrefabs.Add(CreateGPhysObject(HeadcrabPoisionPrefab, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Poison), new GPhysObject.Data { NickName = "Poison Headcrab", ObjectType = "Entities" }, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Poison).gameObject));
                    allPrefabs.Add(CreateGPhysObject(HeadcrabBabyPrefab, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Baby), new GPhysObject.Data { NickName = "Baby Headcrab", ObjectType = "Entities" }, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Baby).gameObject));
                    allPrefabs.Add(CreateGPhysObject(HoundeyePrefab, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Normal), new GPhysObject.Data { NickName = "Houndeye", ObjectType = "Entities" }, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Normal).gameObject));
                    allPrefabs.Add(CreateGPhysObject(HotDogHoundeyePrefab, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Suicidal), new GPhysObject.Data { NickName = "Hoteye", ObjectType = "Entities" }, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Suicidal).gameObject));
                    allPrefabs.Add(CreateGPhysObject(KnockbackHoundeyePrefab, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Knockback), new GPhysObject.Data { NickName = "Knockback Houndeye", ObjectType = "Entities" }, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Knockback).gameObject));
                    allPrefabs.Add(CreateGPhysObject(StarvedHoundeyePrefab, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Starved), new GPhysObject.Data { NickName = "Starved Houndeye", ObjectType = "Entities" }, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Starved).gameObject));
                    allPrefabs.Add(CreateGPhysObject(BullsquidPrefab, (pos, rot) => SpawnBullSquid(pos, rot), new GPhysObject.Data { NickName = "BullSquid", ObjectType = "Entities" }, (pos, rot) => SpawnBullSquid(pos, rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(petRockPrefab, (pos, rot) => SpawnPetRock(pos, rot), new GPhysObject.Data { NickName = "PetRock", ObjectType = "Entities" }, (pos, rot) => SpawnPetRock(pos, rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(BarnaclePrefab, (pos, rot) => SpawnBarnacle(pos, rot, BarnacleType.Default), new GPhysObject.Data { NickName = "Barnacle", ObjectType = "Entities" }, (pos, rot) => SpawnBarnacle(pos, rot, BarnacleType.Default).gameObject, (pos) => TrySpawnBarnacle(pos)));
                    allPrefabs.Add(CreateGPhysObject(SCP173Prefab, (pos, rot) => SpawnSCP173(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "SCP173", ObjectType = "Entities" }, (pos, rot) => SpawnSCP173(pos + new Vector3(0, 0, 3), rot)));
                    allPrefabs.Add(CreateGPhysObject(SCP096Prefab, (pos, rot) => SpawnSCP096(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "SCP096", ObjectType = "Entities" }, (pos, rot) => SpawnSCP096(pos + new Vector3(0, 0, 3), rot)));
                    allPrefabs.Add(CreateGPhysObject(GunShipPrefab, (pos, rot) => SpawnGunship(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "GunShip", ObjectType = "Entities" }, (pos, rot) => SpawnGunship(pos + new Vector3(0, 12, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(StriderPrefab, (pos, rot) => SpawnStrider(pos + new Vector3(0, 64, 0), rot), new GPhysObject.Data { NickName = "Strider", ObjectType = "Entities" }, (pos, rot) => SpawnStrider(pos + new Vector3(0, 64, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(GonarchPrefab, (pos, rot) => SpawnGonarch(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "Gonarch", ObjectType = "Entities" }, (pos, rot) => SpawnGonarch(pos + new Vector3(0, 0, 3), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(NihilanthPrefab, (pos, rot) => SpawnNihilanth(pos + new Vector3(0, 34, 0), rot), new GPhysObject.Data { NickName = "Nihilanth", ObjectType = "Entities" }, (pos, rot) => SpawnNihilanth(pos + new Vector3(0, 34, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(CityScannerPrefab, (pos, rot) => SpawnCityScanner(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "City Scanner", ObjectType = "Entities" }, (pos, rot) => SpawnCityScanner(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(ManHackPrefab, (pos, rot) => SpawnManHack(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "ManHack", ObjectType = "Entities" }, (pos, rot) => SpawnManHack(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(AntlionPrefab, (pos, rot) => SpawnAntlion(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Antlion", ObjectType = "Entities" }, (pos, rot) => SpawnAntlion(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(AntlionGuardPrefab, (pos, rot) => SpawnAntlionGuard(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Antlion Guard", ObjectType = "Entities" }, (pos, rot) => SpawnAntlionGuard(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(TurretPrefab, (pos, rot) => SpawnTurret(pos, rot), new GPhysObject.Data { NickName = "Turret", ObjectType = "Entities" }, (pos, rot) => SpawnTurret(pos, rot).gameObject, (pos) => TrySpawnTurret(pos)));
                    allPrefabs.Add(CreateGPhysObject(MantaPrefab, (pos, rot) => SpawnManta(pos + new Vector3(0, 10, 0), rot), new GPhysObject.Data { NickName = "Manta", ObjectType = "Entities" }, (pos, rot) => SpawnManta(pos + new Vector3(0, 10, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(XenTreePrefab, (pos, rot) => SpawnXenTree(pos, rot), new GPhysObject.Data { NickName = "Xen Tree", ObjectType = "Entities" }, (pos, rot) => SpawnXenTree(pos, rot).gameObject, (pos) => TrySpawnXenTree(pos)));
                    allPrefabs.Add(CreateGPhysObject(GargauntuaPrefab, (pos, rot) => SpawnGargauntua(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "Gargantua", ObjectType = "Entities" }, (pos, rot) => SpawnGargauntua(pos + new Vector3(0, 0, 3), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(RollerMinePrefab, (pos, rot) => SpawnRollerMine(pos, rot), new GPhysObject.Data { NickName = "RollerMine", ObjectType = "Entities" }, (pos, rot) => SpawnRollerMine(pos, rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(XenSporePrefab, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Large), new GPhysObject.Data { NickName = "Xen Spore (Large)", ObjectType = "Entities" }, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Large).gameObject, (pos) => TrySpawnXenSpore(pos, XenSpore.SporeSize.Large)));
                    allPrefabs.Add(CreateGPhysObject(XenSporeMediumPrefab, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Medium), new GPhysObject.Data { NickName = "Xen Spore (Medium)", ObjectType = "Entities" }, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Medium).gameObject, (pos) => TrySpawnXenSpore(pos, XenSpore.SporeSize.Medium)));
                    allPrefabs.Add(CreateGPhysObject(XenSporeSmallPrefab, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Small), new GPhysObject.Data { NickName = "Xen Spore (Small)", ObjectType = "Entities" }, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Small).gameObject, (pos) => TrySpawnXenSpore(pos, XenSpore.SporeSize.Small)));
                    allPrefabs.Add(CreateGPhysObject(VortigauntPrefab, (pos, rot) => SpawnVortigaunt(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Vortigaunt", ObjectType = "Entities" }, (pos, rot) => SpawnVortigaunt(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(AlienGruntPrefab, (pos, rot) => SpawnAlienGrunt(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Alien Grunt", ObjectType = "Entities" }, (pos, rot) => SpawnAlienGrunt(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(HornetPrefab, (pos, rot) => SpawnHornet(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Hornet", ObjectType = "Entities" }, (pos, rot) => SpawnHornet(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(AlienControllerprefab, (pos, rot) => SpawnAlienController(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Alien Controller", ObjectType = "Entities" }, (pos, rot) => SpawnAlienController(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(ZombiePrefab, (pos, rot) => SpawnZombie(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Zombie", ObjectType = "Entities" }, (pos, rot) => SpawnZombie(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(ZombieHEVPrefab, (pos, rot) => SpawnZombie(pos + new Vector3(0, 2, 0), rot, ZombieType.HEV), new GPhysObject.Data { NickName = "HEV Zombie", ObjectType = "Entities" }, (pos, rot) => SpawnZombie(pos + new Vector3(0, 2, 0), rot, ZombieType.HEV).gameObject));
                    allPrefabs.Add(CreateGPhysObject(IchthyosaurPrefab, (pos, rot) => SpawnIchthyosaur(pos + new Vector3(0, 5, 0), rot), new GPhysObject.Data { NickName = "Ichthyosaur", ObjectType = "Entities" }, (pos, rot) => SpawnIchthyosaur(pos + new Vector3(0, 5, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(LeechPrefab, (pos, rot) => SpawnLeech(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Leech", ObjectType = "Entities" }, (pos, rot) => SpawnLeech(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(TentaclePrefab, (pos, rot) => SpawnTentacle(pos + new Vector3(0, 0, 6), rot), new GPhysObject.Data { NickName = "Tentacle", ObjectType = "Entities" }, (pos, rot) => SpawnTentacle(pos + new Vector3(0, 0, 6), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(SnarkPrefab, (pos, rot) => SpawnSnark(pos + new Vector3(0, 2, 0), rot, null), new GPhysObject.Data { NickName = "Snark", ObjectType = "Entities" }, (pos, rot) => SpawnSnark(pos + new Vector3(0, 2, 0), rot, null).gameObject));
                    allPrefabs.Add(CreateGPhysObject(SnarkNestPrefab, (pos, rot) => SpawnSnarkNest(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "Snark Nest", ObjectType = "Entities" }, (pos, rot) => SpawnSnarkNest(pos + new Vector3(0, 0, 3), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(humanGruntPrefab, (pos, rot) => SpawnHumanGrunt(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Human Grunt", ObjectType = "Entities" }, (pos, rot) => SpawnHumanGrunt(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(PitdronePrefab, (pos, rot) => SpawnPitdrone(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Pitdrone", ObjectType = "Entities" }, (pos, rot) => SpawnPitdrone(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(ShockRoachPrefab, (pos, rot) => SpawnShockRoach(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Shock Roach", ObjectType = "Entities" }, (pos, rot) => SpawnShockRoach(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(VortigorePrefab, (pos, rot) => SpawnVortigore(pos + new Vector3(0, 2, 0), rot, Vortigore.VortigoreType.Adult), new GPhysObject.Data { NickName = "Vortigore", ObjectType = "Entities" }, (pos, rot) => SpawnVortigore(pos + new Vector3(0, 2, 0), rot, Vortigore.VortigoreType.Adult).gameObject));
                    allPrefabs.Add(CreateGPhysObject(BabyVortigorePrefab, (pos, rot) => SpawnVortigore(pos + new Vector3(0, 2, 0), rot, Vortigore.VortigoreType.Baby), new GPhysObject.Data { NickName = "Vortigore (Baby)", ObjectType = "Entities" }, (pos, rot) => SpawnVortigore(pos + new Vector3(0, 2, 0), rot, Vortigore.VortigoreType.Baby).gameObject));
                    allPrefabs.Add(CreateGPhysObject(ShockTrooperPrefab, (pos, rot) => SpawnShockTrooper(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Shock Trooper", ObjectType = "Entities" }, (pos, rot) => SpawnShockTrooper(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(SpritePrefab, (pos, rot) => SpawnSprite(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Sprite", ObjectType = "Entities" }, (pos, rot) => SpawnSprite(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(PitwormPrefab, (pos, rot) => SpawnPitworm(pos + new Vector3(0, -2, 5), rot), new GPhysObject.Data { NickName = "Pitworm", ObjectType = "Entities" }, (pos, rot) => SpawnPitworm(pos + new Vector3(0, -2, 5), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(GenewormPrefab, (pos, rot) => SpawnGeneworm(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Geneworm", ObjectType = "Entities" }, (pos, rot) => SpawnGeneworm(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(ControlSpherePrefab, (pos, rot) => SpawnControlSphere(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Control Sphere", ObjectType = "Entities" }, (pos, rot) => SpawnControlSphere(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(ArcherPrefab, (pos, rot) => SpawnArcher(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Archer", ObjectType = "Entities" }, (pos, rot) => SpawnArcher(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(ApachePrefab, (pos, rot) => SpawnApache(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Apache", ObjectType = "Entities" }, (pos, rot) => SpawnApache(pos + new Vector3(0, 12, 0), rot).gameObject));

                    // Vehicles
                    allPrefabs.Add(CreateGPhysObject(AirboatPrefab, (pos, rot) => SpawnAirboat(pos, rot), new GPhysObject.Data { NickName = "Airboat", ObjectType = "Vehicles" }, (pos, rot) => SpawnAirboat(pos, rot)));
                    allPrefabs.Add(CreateGPhysObject(ScoutCarPrefab, (pos, rot) => SpawnScoutCar(pos, rot), new GPhysObject.Data { NickName = "ScoutCar", ObjectType = "Vehicles" }, (pos, rot) => SpawnScoutCar(pos, rot)));
                    allPrefabs.Add(CreateGPhysObject(JalopyPrefab, (pos, rot) => SpawnJalopy(pos, rot), new GPhysObject.Data { NickName = "Jalopy", ObjectType = "Vehicles" }, (pos, rot) => SpawnJalopy(pos, rot)));
                    allPrefabs.Add(CreateGPhysObject(PlanePrefab, (pos, rot) => SpawnPlane(pos + new Vector3(0, 10, 0), rot), new GPhysObject.Data { NickName = "Plane", ObjectType = "Vehicles" }, (pos, rot) => SpawnPlane(pos + new Vector3(0, 10, 0), rot)));

                    // Allies
                    allPrefabs.Add(CreateGPhysObject(ScientistPrefab, (pos, rot) => SpawnScientist(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Scientist", ObjectType = "Allies" }, (pos, rot) => SpawnScientist(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(BarneyCalhounPrefab, (pos, rot) => SpawnBarneyCalhoun(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Barney Calhoun", ObjectType = "Allies" }, (pos, rot) => SpawnBarneyCalhoun(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(MantaPrefab, (pos, rot) => SpawnManta(pos + new Vector3(0, 10, 0), rot, true), new GPhysObject.Data { NickName = "Manta (Passive)", ObjectType = "Allies" }, (pos, rot) => SpawnManta(pos + new Vector3(0, 10, 0), rot, true).gameObject));
                    allPrefabs.Add(CreateGPhysObject(BoidPrefab, (pos, rot) => SpawnBoid(pos + new Vector3(0, 4, 0), rot), new GPhysObject.Data { NickName = "Boid", ObjectType = "Allies" }, (pos, rot) => SpawnBoid(pos + new Vector3(0, 4, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(XenPlantLightPrefab, (pos, rot) => SpawnXenPlantLight(pos, rot), new GPhysObject.Data { NickName = "Xen Plant Light", ObjectType = "Allies" }, (pos, rot) => SpawnXenPlantLight(pos, rot).gameObject, (pos) => TrySpawnXenPlantLight(pos)));
                    allPrefabs.Add(CreateGPhysObject(ProtozoanPrefab, (pos, rot) => SpawnProtozoan(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Protozoan", ObjectType = "Allies" }, (pos, rot) => SpawnProtozoan(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(ChumtoadPrefab, (pos, rot) => SpawnChumtoad(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Chumtoad", ObjectType = "Allies" }, (pos, rot) => SpawnChumtoad(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(HairPrefab, (pos, rot) => SpawnHair(pos, rot), new GPhysObject.Data { NickName = "Hair", ObjectType = "Allies" }, (pos, rot) => SpawnHair(pos, rot).gameObject, (pos) => TrySpawnHair(pos)));
                    allPrefabs.Add(CreateGPhysObject(BugPrefab, (pos, rot) => SpawnBug(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Bug", ObjectType = "Allies" }, (pos, rot) => SpawnBug(pos + new Vector3(0, 2, 0), rot).gameObject));
                    allPrefabs.Add(CreateGPhysObject(RoachPrefab, (pos, rot) => SpawnRoach(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Roach", ObjectType = "Allies" }, (pos, rot) => SpawnRoach(pos + new Vector3(0, 2, 0), rot).gameObject));

                    TeleporterPrefab = AssetBundle.LoadAsset<GameObject>("Teleporter_P");
                    TPTPrtedPrefab = AssetBundle.LoadAsset<GameObject>("TeleporterTeleported_P");

                    SnarkNest.explosionEffect = AssetBundle.LoadAsset<ParticleSystem>(
                        "Snark GutSplash"
                    );

                    Debug.Log(
                        $"Loaded {PhysicPrefabs.Count} physic prefabs and Phys Gun prefab successfully."
                    ); // this is a lie

                    #region Setup Gibs

                    GibSystem.Init();
                    GibSystem.RegisterGibTypes(
                        "GorillaGib",
                        new List<GameObject>(4)
                        { // im gibbing it!!!! ohhhgh godd!!! i'm gibbing itt!!!!
                        AssetBundle.LoadAsset<GameObject>("Gib1_P"),
                        AssetBundle.LoadAsset<GameObject>("Gib2_P"),
                        AssetBundle.LoadAsset<GameObject>("Gib3_P"),
                        AssetBundle.LoadAsset<GameObject>("Gib4_P"),
                        }
                    );

                    FlameManager.Init();
                    FlameManager.RegisterFlameType("Default", AssetBundle.LoadAsset<GameObject>("FirePrefab_P"));
                    FlameManager.RegisterNPCFirePrefab(
                        AssetBundle.LoadAsset<GameObject>("NPCFireEntity_P")
                    );
                    FlameManager.RegisterPlayerFirePrefab(
                        AssetBundle.LoadAsset<GameObject>("NPCFireEntity_P")
                    );

                    #endregion Setup Gibs

                    #endregion Load Prefabs

                    #region Setup Pipe

                    PipeToolGun = Instantiate(
                        AssetBundle.LoadAsset<GameObject>("HEVSuitStationary_P"),
                        new Vector3(-63.1053f, 12.912f, -83.4507f),
                        Quaternion.Euler(0f, 90f, 0f)
                    );
                    /* ToolGunPipe pipe = PipeToolGun.AddComponent<ToolGunPipe>();
                     pipe.LeverTransform = PipeToolGun.transform.GetChild(1);
                     pipe.LeverAnimator = PipeToolGun.transform.GetChild(1).GetComponent<Animator>();
                     pipe.ToolGunSpawn = PipeToolGun.transform.GetChild(2);
                     PipeToolGun.transform.localScale = new Vector3(0.3f, 0.3f, 0.3f);*/
                    PipeToolGun.transform.GetChild(0).GetChild(1).gameObject.AddComponent<GiveHEVer>();

                    #endregion Setup Pipe

                    LoadingScreen.UpdateLoadingText("Setting up other systems, please wait...");

                    // i fucking hate you i fucking hate you i fucking hate you
                    GorillaTagger.Instance.AddComponent<GTHealth>();
                    GTHealth.Instance.soundPlayer = GorillaTagger.Instance.AddComponent<AudioSource>();

                    GPhysGorTag.GameObject = GorillaTagger.Instance.gameObject;
                    GPhysGorTag.Transform = GorillaTagger.Instance.transform;

                    try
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

                    #endregion Setup GUI

                    #region Setup Blood

                    // ohhh~ right there~!
                    GPBDecal.BloodMaterial = AssetBundle.LoadAsset<Material>("BloodMat");

                    #endregion Setup Blood

                    #region Setup Damage Sounds

                    GTHealth.Instance.deathSound = AssetBundle.LoadAsset<AudioClip>("plyrdeath1"); // this is loud as FUCKKKK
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

                    #endregion Setup Damage Sounds

                    #region VR GUI Setup

                    new GameObject("GPhys VR GUI").AddComponent<VRGUI>();
                    VRGUI.Instance.vrGuiObject = Instantiate(
                        AssetBundle.LoadAsset<GameObject>("VRGUI_P")
                    );
                    VRGUI.Instance.healthMeter = VRGUI
                        .Instance.findBone("HealthAmount")
                        .GetComponent<TextMeshProUGUI>();
                    VRGUI.Instance.shieldMeter = VRGUI
                        .Instance.findBone("ShieldAmount")
                        .GetComponent<TextMeshProUGUI>();
                    VRGUI.Instance.vrGuiCanvas = VRGUI
                        .Instance.vrGuiObject.transform.GetChild(0)
                        .GetComponent<Canvas>();

                    VRGUI.Instance.chapterText = VRGUI
                        .Instance.findBone("CurrentChapter")
                        .GetComponent<TextMeshProUGUI>();

                    VRGUI.Instance.chapterTextCanvas = VRGUI
                        .Instance.vrGuiObject.transform.GetChild(1)
                        .GetComponent<Canvas>();

                    VRGUI.Instance.captionsCanvas = VRGUI
                        .Instance.vrGuiObject.transform.GetChild(2)
                        .GetComponent<Canvas>();
                    VRGUI.Instance.captionsText = VRGUI
                        .Instance.findBone("CaptionsText")
                        .GetComponent<TextMeshProUGUI>();

                    VRGUI.Instance.achievementsCanvas = VRGUI
                        .Instance.vrGuiObject.transform.GetChild(4)
                        .GetComponent<Canvas>();

                    CreditScreen = AssetBundle.LoadAsset<GameObject>("creditScreen");
                    IntroScreen = AssetBundle.LoadAsset<GameObject>("introScreen");

                    // todo: something with HealthType idk
                    // setup HealthType with bepinex config (HealthDisplayType)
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
                    RocketLauncherDirType = Config.Bind(
                        "Misc",
                        "RocketLauncherDirType",
                        RocketDirType.Head,
                        "What direction should the rocket follow?"
                    );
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
                    if (ToolgunVoiceCommands.Value) { }

                    vortiGauntShockMat = AssetBundle.LoadAsset<Material>("Chrome_1.bmp 1");

                    #endregion VR GUI Setup

                    #region Init AudioEffects

                    AudioEffects effects = new GameObject(
                        "GPhys Audio Effects"
                    ).AddComponent<AudioEffects>();
                    effects.Init();

                    #endregion Init AudioEffects

                    CosmeticLJ = Instantiate(LongJumpModel);
                    CosmeticLJ.name = "HEV Long Jump Module (Cosmetic)";
                    // remove rigidbody and collider (like god intended)
                    Destroy(CosmeticLJ.GetComponent<Rigidbody>());
                    Destroy(CosmeticLJ.GetComponent<Collider>());
                    CosmeticLJ.transform.SetParent(
                        GorillaTagger.Instance.offlineVRRig.bodyRenderer.transform,
                        true
                    );
                    CosmeticLJ.transform.localPosition = new Vector3(0, -0.2659f, -0.1716f);
                    CosmeticLJ.transform.localRotation = Quaternion.Euler(270f, 0f, 0f);
                    CosmeticLJ.SetActive(false);

                    #region Captions Setup
                    new GameObject(
                        "GPhys Captions Manager"
                    ).AddComponent<CaptionsManager>();
                    CaptionsManager.Instance.backgroundImage = VRGUI
                        .Instance.findBone("BGImage")
                        .GetComponent<Image>();
                    CaptionsManager.Instance.captionText = VRGUI.Instance.captionsText;

                    #endregion Captions Setup

                    playerOnSteam =
                        Traverse
                            .Create(PlayFabAuthenticator.instance)
                            .Field("platform")
                            .GetValue()
                            .ToString()
                            .ToLower() == "steam";

                    #region Campaign Teleport

                    GameObject tper = Instantiate(TeleporterPrefab);

                    // Add and configure teleporter
                    Teleporter teleporter = tper.AddComponent<Teleporter>();
                    teleporter.teleporterType = Teleporter.TeleporterType.Campaign;

                    // Set position
                    tper.transform.position = new Vector3(-45.25f, 7.84f, -21.92f);

                    // Add audio source
                    AudioSource audioSource = tper.AddComponent<AudioSource>();
                    audioSource.clip = TeleportSound;

                    // Add collider
                    BoxCollider collider = tper.AddComponent<BoxCollider>();
                    collider.isTrigger = true;
                    collider.size = new Vector3(2f, 2f, 2f);

                    #endregion Campaign Teleport

                    #region Setup HPI

                    // Implement Later, later as in never!! hehehe >:3

                    /*HandPhysicsInteractor.Instance = GorillaTagger.Instance.gameObject.AddComponent<HandPhysicsInteractor>();
                    HandPhysicsInteractor.Instance.LeftHandCollider = GorillaTagger.Instance.offlineVRRig.leftHandTransform.AddComponent<SphereCollider>();
                    HandPhysicsInteractor.Instance.RightHandCollider = GorillaTagger.Instance.offlineVRRig.rightHandTransform.AddComponent<SphereCollider>();
                    HandPhysicsInteractor.Instance.LeftHandCollider.radius = 0.1f;
                    HandPhysicsInteractor.Instance.RightHandCollider.radius = 0.1f;

                    HandPhysicsInteractor.Instance.LeftFingerColliders = new CapsuleCollider[3];
                    HandPhysicsInteractor.Instance.RightFingerColliders = new CapsuleCollider[3];

                    HandPhysicsInteractor.Instance.LeftFingerColliders[0] = GorillaTagger.Instance.offlineVRRig.leftIndex.fingerBone1.gameObject.AddComponent<CapsuleCollider>();
                    HandPhysicsInteractor.Instance.LeftFingerColliders[1] = GorillaTagger.Instance.offlineVRRig.leftMiddle.fingerBone1.gameObject.AddComponent<CapsuleCollider>();
                    HandPhysicsInteractor.Instance.LeftFingerColliders[2] = GorillaTagger.Instance.offlineVRRig.leftThumb.fingerBone1.gameObject.AddComponent<CapsuleCollider>();

                    // adjust left finger colliders
                    HandPhysicsInteractor.Instance.LeftFingerColliders[0].radius = 0.05f;
                    HandPhysicsInteractor.Instance.LeftFingerColliders[0].height = 0.1f;
                    HandPhysicsInteractor.Instance.LeftFingerColliders[1].radius = 0.05f;
                    HandPhysicsInteractor.Instance.LeftFingerColliders[1].height = 0.1f;
                    HandPhysicsInteractor.Instance.LeftFingerColliders[2].radius = 0.05f;
                    HandPhysicsInteractor.Instance.LeftFingerColliders[2].height = 0.1f;

                    HandPhysicsInteractor.Instance.RightFingerColliders[0] = GorillaTagger.Instance.offlineVRRig.rightIndex.fingerBone1.gameObject.AddComponent<CapsuleCollider>();
                    HandPhysicsInteractor.Instance.RightFingerColliders[1] = GorillaTagger.Instance.offlineVRRig.rightMiddle.fingerBone1.gameObject.AddComponent<CapsuleCollider>();
                    HandPhysicsInteractor.Instance.RightFingerColliders[2] = GorillaTagger.Instance.offlineVRRig.rightThumb.fingerBone1.gameObject.AddComponent<CapsuleCollider>();

                    HandPhysicsInteractor.IgnoreColliders(new Collider[] { HandPhysicsInteractor.Instance.LeftHandCollider, HandPhysicsInteractor.Instance.RightHandCollider });
                    HandPhysicsInteractor.IgnoreColliders(HandPhysicsInteractor.Instance.LeftFingerColliders);
                    HandPhysicsInteractor.IgnoreColliders(HandPhysicsInteractor.Instance.RightFingerColliders);

                    IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, HandPhysicsInteractor.Instance.LeftHandCollider);
                    IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, HandPhysicsInteractor.Instance.RightHandCollider);
                    IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, HandPhysicsInteractor.Instance.LeftFingerColliders);
                    IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, HandPhysicsInteractor.Instance.RightFingerColliders);*/

                    #endregion Setup HPI

                    UpdateWaterVols(); // yummy water :water_wave:
                    SceneManager.sceneLoaded += OnSceneLoaded;

                    Debug.Log("GPhys plugin initialized successfully.");

                    Console.Title = $"GPhys - {PluginInfo.Version}";

                    #region Setup Campaign Managers

                    CampaignManager managerCamp = new GameObject(
                        "CampaignManager"
                    ).AddComponent<CampaignManager>();
                    managerCamp.Init();

                    #region Load Test Room

                    var result2 = await ABUtilsServer_Memory.LoadAssetBundleFromServerAsync(
                        buildType.bundleURL + "camp_scenes",
                        (progress, estimatedSeconds) =>
                        {
                            LoadingScreen.UpdateLoadingProgress(progress, estimatedSeconds);
                        }
                    );
                    ScenesBundle = result2.bundle;
                    if (AssetBundle != null)
                    {
                        LoadingScreen.UpdateLoadingText(
                            $"TestRoom1Bundle loaded in {result2.estimatedSeconds:F2}s."
                        );
                    }
                    else
                    {
                        LoadingScreen.UpdateLoadingText("Failed to load TestRoom1Bundle.");
                    }
                    scenePaths = ScenesBundle.GetAllScenePaths();

                    #endregion Load Test Room

                    #endregion Setup Campaign Managers

                    //LoadingScreen.UpdateLoadingText("Loading custom plugins...");

                    LoadingScreen.UpdateLoadingText("initializing, this may take a second...");

                    // holy shit I gotta piss so badly

                    LoadingScreen.StopLoadingScreen();

                    string filePath = Path.Combine(Application.streamingAssetsPath, "Achievements.ach");
                    string url = "https://quantumleapstudios.org/gt_bundles/Achievements.ach";

                    // Delete if it already exists
                    if (File.Exists(filePath))
                    {
                        File.Delete(filePath);
                    }

                    // Download the file
                    HttpClient client = new HttpClient();
                    byte[] data = await client.GetByteArrayAsync(url);
                    await File.WriteAllBytesAsync(filePath, data);

                    // Load achievements
                    AchievementsManager.Instance.LoadAchievementsFromFile(filePath);
                    if (File.Exists(Application.persistentDataPath + "/player.acha"))
                    {
                        AchievementsManager.Instance.LoadAchievementsFromSaveFile(Application.persistentDataPath + "/player.acha");
                    }

                    // sentences system
                    HttpClient httpClient = new HttpClient();
                    // https://quantumleapstudios.org/gt_bundles/sentences.txt
                    string sentencesData = await httpClient.GetStringAsync("https://quantumleapstudios.org/gt_bundles/sentences.txt");
                    string pathSentences = Path.Combine(Application.persistentDataPath, "sentences.txt");
                    await File.WriteAllTextAsync(pathSentences, sentencesData);
                    SentencesSystem.CreateInstance();
                    SentencesSystem.Instance.LoadSentences(pathSentences);

                    GProfiler.Instance.Init();

                    LoadSampleAddons();
                    await GPhysNetworkWS.Instance.Connect();
                    RegisterCustomPlugin(new PhysNetwork.AddonMain());

                    /*HavePropKey = Config.Bind(
                        "GPhys",
                        "HavePropKey",
                        true,
                        "If true, GPhys will use the Photon Custom Prop for GPhys. If false, it will not use it."
                    );*/

                    GPCallbacks.Instance.AddCallback(
                        CallBackType.OnJoinedRoom,
                        () => {
                            OnNetworkEventHappened(); 
                            if(!ModdingLockedMeasures.isInModdedLobby)
                            {
                                VRGUI.Instance.ShowCaptionsText($"WARNING: You are NOT in a modded lobby!\nFeatures will be limited!", Color.red, 7f, false);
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

                    isDeveloper = await GPhys_Server.IsDeveloperAsync(
                        NetworkSystem.Instance.LocalPlayer.UserId
                    );
                    Debug.Log(NetworkSystem.Instance.LocalPlayer.UserId);
                    Debug.Log($"Is developer: {isDeveloper}");
                    Debug.Log($"Is player on Steam: {playerOnSteam}");

                    // wait 2 sec
                    await Task.Delay(2000);

                    string configPath = Path.Combine(Paths.ConfigPath, "Steve.GPhys.cfg");
                    configParser = new CFGParser(configPath);

                    if (File.Exists("config.bin"))
                    {
                        Config cfg = EmbeddableCF.Load();
                        SetMasterVolume(cfg.MasterVolume);
                        SetVolume("SoundVolume", cfg.SoundVolume);
                        SetVolume("MusicVolume", cfg.MusicVolume);
                        SetVolume("HEVVolume", cfg.HEVVolume);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"Failed to load prefabs: {e.Message}");
                }

                var obj1 = GameObject.Find("Miscellaneous Scripts/PrivateUIRoom_HandRays/");
                if (obj1 != null) obj1.SetActive(false);

                var obj2 = GameObject.Find("Miscellaneous Scripts/K-ID-Screens/");
                if (obj2 != null) obj2.SetActive(false);

                currentWindow = Process.GetCurrentProcess().MainWindowHandle;

                OnWindowMoved();
                try
                {
                    IntPtr hwnd = currentWindow;
                    if (hwnd == IntPtr.Zero)
                    {
                        Debug.LogError("Failed to get window handle.");
                        return;
                    }

                    _newWndProc = CustomWndProc;
                    _originalWndProc = SetWindowLongPtr(hwnd, GWL_WNDPROC, _newWndProc);
                }
                catch (Exception e)
                {
                    Debug.LogError($"Failed to set up window procedure hook: {e.Message}");
                }
                finishLoad = true;
            }
        }
        private DiscordRpcClient discordClient;
        private DateTime? sTime;
        private float uTime;

        // I ran out of time so I had to shove this all in here instead of organizing it better sorry :(

        private float _updateCooldown = 0.1f; // 100ms cooldown between updates
        private float _lastUpdateTime = 0f;

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern bool SetWindowText(IntPtr hWnd, string lpString);

        [DllImport("user32.dll")] private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, WndProc newProc);

        [DllImport("user32.dll")] private static extern IntPtr CallWindowProc(IntPtr lpPrevWndFunc, IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        private const int GWL_WNDPROC = -4;
        private const uint WM_MOVE = 0x0003;

        private delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        private static IntPtr _originalWndProc = IntPtr.Zero;
        private static WndProc _newWndProc;

        private IntPtr CustomWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            if (msg == WM_MOVE) { OnWindowMoved(); }
            return CallWindowProc(_originalWndProc, hWnd, msg, wParam, lParam);
        }

        private IntPtr currentWindow;
        private bool _isUpdating = false;

        private void OnWindowMoved()
        {
            try
            {
                string url = "https://raw.githubusercontent.com/Gorilla-Physics/GPhys-Promotional/refs/heads/main/icons/GPhys%20-%2032x32.ico";
                string smallerUrl = "https://raw.githubusercontent.com/Gorilla-Physics/GPhys-Promotional/refs/heads/main/icons/GPhys%20-%2016x16.ico";
                string path = Path.Combine(Paths.BepInExRootPath, "GPhysIcon.ico");
                string smallPath = Path.Combine(Paths.BepInExRootPath, "GPhysIcon16.ico");

                // Only download if files don't exist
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
                Debug.LogError($"Failed to change window icon: {e.Message}");
            }

            try
            {
                ChangeWindowTitle("GPhys - The experience Gorilla Tag was meant to be");
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to change window title: {e.Message}");
            }

            _isUpdating = false; // allow future updates
        }

        private void ChangeWindowIcon(string iconPath, string icoPath2)
        {
            IntPtr smallIconHandle = LoadImage(IntPtr.Zero, icoPath2, 1, 16, 16, 0x00008010);
            IntPtr bigIconHandle = LoadImage(IntPtr.Zero, iconPath, 1, 32, 32, 0x00008010);
            IntPtr handle = currentWindow;

            if (smallIconHandle != IntPtr.Zero) SendMessage(handle, WM_SETICON, ICON_SMALL, smallIconHandle);
            if (bigIconHandle != IntPtr.Zero) SendMessage(handle, WM_SETICON, ICON_BIG, bigIconHandle);

            Debug.Log("Icon changed successfully.");
        }
        public bool finishLoad = false;

        private void ChangeWindowTitle(string newTitle)
        {
            IntPtr hwnd = currentWindow;
            if (hwnd == IntPtr.Zero)
            {
                Debug.LogError("Window handle not found.");
                return;
            }

            if (!SetWindowText(hwnd, newTitle))
            {
                Debug.LogError("Failed to set window title.");
            }
            else
            {
                Debug.Log("Window title changed to: " + newTitle);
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

        public void Update()
        {
            // what are we doing? why are we doing this?

            if (UnityInput.Current.GetKey(menuKey))
            {
                menuEnabled = true;
            }
            else
            {
                menuEnabled = false;
            }

            if (
                UnityInput.Current.GetKeyDown(KeyCode.BackQuote)
                || UnityInput.Current.GetKeyDown(KeyCode.Tilde)
            )
            {
                commandLineOpen = !commandLineOpen;
                if (commandLineOpen)
                    GUI.FocusControl("CommandInputField");
            }


            if (Keyboard.current.slashKey.isPressed)
            {
                Debug.Log(GorillaTagger.Instance.bodyCollider.transform.position);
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
            PluginLoader.UpdateScriptedPlugins();

            if (finishLoad)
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
                        Debug.Log($"Connected to discord with user {discordClient.CurrentUser.Username}");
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
                        Details = "The experience Gorilla Tag was meant to be",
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
            }
        }

        public string GetStatus()
        {
            if (CampaignManager.Instance != null && CampaignManager.Instance.isInCampaignMode)
            {
                return $"In Campaign: {CampaignManager.Instance.CurrentRoom.Title}";
            }

            return $"GPhys v{PluginInfo.Version} - {createdObjects.Count} spawned objects.";
        }

        public GameObject SpawnPhysicObject(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null)
            {
                Debug.LogError("Prefab is null. Cannot spawn physic object.");
                return null;
            }
            GameObject physicObject = Instantiate(prefab, position, rotation);
            if (physicObject == null)
            {
                Debug.LogError("Failed to instantiate physic object.");
                return null;
            }

            physicObject.AddComponent<PhysicObject>();
            physicObject.GetComponent<PhysicObject>().source =
                physicObject.GetComponent<AudioSource>();
            physicObject.GetComponent<PhysicObject>().rb = physicObject.GetComponent<Rigidbody>();

            if (prefab == PhysicPrefabs[1])
            {
                ExplosiveObject obj = physicObject.AddComponent<ExplosiveObject>();
                obj.manualDetonation = true;
                obj.source = physicObject
                    .transform.GetChild(0)
                    .gameObject.GetComponent<AudioSource>();
                obj.effect = physicObject
                    .transform.GetChild(0)
                    .gameObject.GetComponent<ParticleSystem>();
            }

            Collider col = physicObject.GetComponent<Collider>();
            Debug.Log($"Spawned physic object: {physicObject.name} at {position}");

            createdObjects.Add(physicObject);
            return physicObject;
        }

        public GameObject SpawnDisplacerCannon(Vector3 position, Quaternion rotation)
        {
            GameObject obj = GameObject.Instantiate(displacerCannonObject);

            obj.transform.position = position;
            obj.transform.rotation = rotation;
            DisplacerCannon cann = obj.AddComponent<DisplacerCannon>();
            cann.holdable = obj.AddComponent<GPhysHoldable>();
            cann.shootSound = displacerCannonAudioClips["displacer_self"];
            cann.chargeSound = displacerCannonAudioClips["displacer_spin"];
            cann.audioSource = obj.AddComponent<AudioSource>();
            cann.animator = obj.GetComponentInChildren<Animator>();
            cann.shoot = DisplacerCannon.FindBone("Launch", obj.transform).GetComponent<ParticleSystem>();
            cann.charge = DisplacerCannon.FindBone("Charge", obj.transform).GetComponent<ParticleSystem>();
            cann.displacerCannonProjectilePrefab = displacerCannonProjectilePrefab;
            cann.gameObject.layer = 18;
            DisplacerCannon.displacerCannonBoomPrefab = displacerCannonBoomPrefab;

            IgnoreObject(obj.GetComponents<Collider>()[0]);
            IgnoreObject(obj.GetComponents<Collider>()[1]);
            cann.Init();
            createdObjects.Add(obj);
            return obj;
        }

        public GameObject SpawnPhysGun(Vector3 position, Quaternion rotation)
        {
            GameObject physGun = Instantiate(PhysGunPrefab, position, rotation);
            if (physGun == null)
            {
                Debug.LogError("Failed to instantiate Phys Gun.");
                return null;
            }
            physGun.AddComponent<PhysGun>();
            physGun.GetComponent<PhysGun>().gunPoint = physGun.transform.GetChild(1);
            physGun.GetComponent<PhysGun>().lineRenderer =
                physGun.GetComponentInChildren<LineRenderer>();
            physGun.AddComponent<GPhysHoldable>();
            physGun.GetComponent<PhysGun>().sfxSource = physGun.GetComponent<AudioSource>();
            AudioSource source = physGun.GetComponent<PhysGun>().loopsfxSource =
                physGun.AddComponent<AudioSource>();
            source.clip = PhysGunSFX[8];
            source.loop = true;
            physGun.GetComponent<PhysGun>().launchParticles = physGun
                .transform.GetChild(1)
                .GetChild(0)
                .GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();
            physGun.layer = 18;
            IgnoreObject(physGun.GetComponents<Collider>()[0]);
            IgnoreObject(physGun.GetComponents<Collider>()[1]);
            Debug.Log("Spawned Phys Gun");

            createdObjects.Add(physGun);
            return physGun;
        }

        public GameObject SpawnStasisCannon(Vector3 position, Quaternion rotation)
        {
            GameObject stasisCann = Instantiate(StasisCannonPrefab, position, rotation);
            if (stasisCann == null)
            {
                Debug.LogError("Failed to instantiate Stasis Cannon Gun Thingy.");
                return null;
            }
            stasisCann.AddComponent<StasisCannon>();
            stasisCann.GetComponent<StasisCannon>().gunPoint = stasisCann.transform.GetChild(1);
            stasisCann.GetComponent<StasisCannon>().lineRenderer =
                stasisCann.GetComponentInChildren<LineRenderer>();
            stasisCann.AddComponent<GPhysHoldable>();
            stasisCann.GetComponent<StasisCannon>().sfxSource =
                stasisCann.GetComponent<AudioSource>();
            stasisCann.GetComponent<StasisCannon>().freezeParticles = stasisCann
                .transform.GetChild(1)
                .GetChild(0)
                .GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();
            stasisCann.GetComponent<StasisCannon>().unfreezeParticles = stasisCann
                .transform.GetChild(1)
                .GetChild(0)
                .GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();

            stasisCann.GetComponent<StasisCannon>().freeze = Stasis_Freeze;
            stasisCann.GetComponent<StasisCannon>().unfreeze = Stasis_Unfreeze;
            stasisCann.GetComponent<StasisCannon>().grab = Stasis_Grab;

            stasisCann.layer = 18;
            IgnoreObject(stasisCann.GetComponents<Collider>()[0]);
            IgnoreObject(stasisCann.GetComponents<Collider>()[1]);
            Debug.Log("Spawned Stasis Cannon");

            createdObjects.Add(stasisCann);
            return stasisCann;
        }

        public GameObject getRocketLauncherPrefab(RocketType type)
        {
            switch (type)
            {
                case RocketType.Normal:
                    return RocketLauncherPrefab;

                case RocketType.Mortar:
                    return CumLauncherPrefab;
            }
            return RocketLauncherPrefab;
        }

        public GameObject SpawnRocketLauncher(
            Vector3 position,
            Quaternion rotation,
            RocketType rocketType = RocketType.Normal
        )
        {
            GameObject RocketLauncherPrefab = getRocketLauncherPrefab(rocketType);
            if (RocketLauncherPrefab == null)
            {
                Debug.LogError("Rocket Launcher prefab is null. Cannot spawn Rocket Launcher.");
                return null;
            }
            GameObject rocketLauncher = Instantiate(RocketLauncherPrefab, position, rotation);
            if (rocketLauncher == null)
            {
                Debug.LogError("Failed to instantiate Rocket Launcher.");
                return null;
            }
            rocketLauncher.AddComponent<RocketLauncher>();
            rocketLauncher.GetComponent<RocketLauncher>().launchPoint =
                rocketLauncher.transform.GetChild(1);
            rocketLauncher.GetComponent<RocketLauncher>().rocketType = rocketType;
            rocketLauncher.GetComponent<RocketLauncher>().rocketPrefab = RocketProjectilePrefab;
            rocketLauncher.AddComponent<GPhysHoldable>();
            rocketLauncher.GetComponent<RocketLauncher>().sfxSource =
                rocketLauncher.GetComponent<AudioSource>();
            rocketLauncher.GetComponent<RocketLauncher>().launchParticles = rocketLauncher
                .transform.GetChild(1)
                .GetChild(0)
                .GetComponent<ParticleSystem>();
            switch (rocketType)
            {
                case RocketType.Normal:
                    rocketLauncher.GetComponent<RocketLauncher>().launchFireClip =
                        RocketLauncherSounds[0];
                    break;

                case RocketType.Mortar:
                    rocketLauncher.GetComponent<RocketLauncher>().launchFireClip =
                        CumLauncherSounds[0];
                    break;
            }
            rocketLauncher.GetComponent<RocketLauncher>().rocketExplode = RocketLauncherSounds[1];

            rocketLauncher.layer = 18;
            IgnoreObject(rocketLauncher.GetComponents<Collider>()[0]);
            IgnoreObject(rocketLauncher.GetComponents<Collider>()[1]);
            Debug.Log("Spawned Rocket Launcher");

            createdObjects.Add(rocketLauncher);
            return rocketLauncher;
        }

        public GameObject SpawnMagnet(Vector3 position, Quaternion rotation)
        {
            GameObject magnet = Instantiate(MagnetPrefab, position, rotation);
            if (magnet == null)
            {
                Debug.LogError("Failed to instantiate Magnet.");
                return null;
            }
            magnet.AddComponent<Magnet>();
            magnet.AddComponent<GPhysHoldable>();
            magnet.GetComponent<Magnet>().magnetPoint = magnet.transform;
            magnet.layer = 18;
            IgnoreObject(magnet.GetComponents<Collider>()[0]);
            IgnoreObject(magnet.GetComponents<Collider>()[1]);
            Debug.Log("Spawned Magnet");
            createdObjects.Add(magnet);
            return magnet;
        }

        public GameObject SpawnToolGun(Vector3 position, Quaternion rotation, bool forceInHand = false, bool leftHand = false)
        {
            GameObject toolGun = Instantiate(ToolGunPrefab, position, rotation);
            if (toolGun == null)
            {
                Debug.LogError("Failed to instantiate Tool Gun.");
                return null;
            }
            toolGun.AddComponent<ToolGun>();
            toolGun.GetComponent<ToolGun>().gunPoint = toolGun.transform.GetChild(1);
            toolGun.GetComponent<ToolGun>().lineRenderer =
                toolGun.GetComponentInChildren<LineRenderer>();
            toolGun.AddComponent<GPhysHoldable>();
            toolGun.GetComponent<ToolGun>().sfxSource = toolGun.GetComponent<AudioSource>();
            toolGun.GetComponent<ToolGun>().spawnParticle = toolGun
                .transform.GetChild(1)
                .GetChild(0)
                .GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();
            toolGun.GetComponent<ToolGun>().objectTypeText =
                toolGun.GetComponentInChildren<TextMeshProUGUI>();
            toolGun.layer = 18;
            IgnoreObject(toolGun.GetComponents<Collider>()[0]);
            IgnoreObject(toolGun.GetComponents<Collider>()[1]);
            IgnoreObject(
                toolGun.GetComponents<Collider>()[0],
                PipeToolGun.transform.GetChild(0).GetComponent<MeshCollider>()
            );
            IgnoreObject(
                toolGun.GetComponents<Collider>()[1],
                PipeToolGun.transform.GetChild(0).GetComponent<MeshCollider>()
            );
            Debug.Log("Spawned Tool Gun");

            if (forceInHand)
            {
                GPhysHoldable holdable = toolGun.GetComponent<GPhysHoldable>();
                holdable.ForceHold(leftHand ? VRRig.LocalRig.leftHandTransform : VRRig.LocalRig.rightHandTransform);
            }

            createdObjects.Add(toolGun);
            return toolGun;
        }

        public GameObject SpawnPistol(Vector3 position, Quaternion rotation)
        {
            GameObject pistol = Instantiate(PistolPrefab, position, rotation);
            if (pistol == null)
            {
                Debug.LogError("Failed to instantiate Tool Gun.");
                return null;
            }
            pistol.AddComponent<Pistol>();
            pistol.GetComponent<Pistol>().shootPoint = pistol.transform.GetChild(0);
            pistol.AddComponent<GPhysHoldable>();
            pistol.GetComponent<Pistol>().audioSource = pistol.GetComponent<AudioSource>();
            pistol.GetComponent<Pistol>().shootEffect = pistol
                .transform.GetChild(0)
                .GetChild(0)
                .GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();
            pistol.GetComponent<Pistol>().shootSounds = (AudioClip[])PistolshootSounds.Clone();
            pistol.GetComponent<Pistol>().reloadSounds = (AudioClip[])PistolreloadSounds.Clone();
            pistol.GetComponent<Pistol>().emptyClickSounds = (AudioClip[])
                PistolemptyClickSounds.Clone();
            pistol.GetComponent<Pistol>().bulletHolePrefab = BulletHolePrefab;
            pistol.GetComponent<Pistol>().bulletHoleBloodPrefab = BulletHoleBloodPrefab;
            pistol.layer = 18;
            IgnoreObject(pistol.GetComponents<Collider>()[0]);
            IgnoreObject(pistol.GetComponents<Collider>()[1]);
            IgnoreObject(
                pistol.GetComponents<Collider>()[0],
                PipeToolGun.transform.GetChild(0).GetComponent<MeshCollider>()
            );
            IgnoreObject(
                pistol.GetComponents<Collider>()[1],
                PipeToolGun.transform.GetChild(0).GetComponent<MeshCollider>()
            );
            Debug.Log("Spawned Pistol");

            createdObjects.Add(pistol);
            return pistol;
        }

        public GameObject SpawnBattery(Vector3 positon, Quaternion rotation)
        {
            if (BatteryPrefab == null)
            {
                Debug.LogError("Battery prefab is null. Cannot spawn Battery.");
                return null;
            }
            GameObject battery = Instantiate(BatteryPrefab, positon, rotation);
            battery.AddComponent<Battery>();
            battery.AddComponent<Rigidbody>();
            createdObjects.Add(battery);
            return battery;
        }

        public GameObject SpawnTauCannon(Vector3 positon, Quaternion rotation)
        {
            if (TauCannonPrefab == null)
            {
                Debug.LogError("tau cannon is null 3:");
            }
            GameObject tauCann = Instantiate(TauCannonPrefab, positon, rotation);
            TauCannon cannon = tauCann.AddComponent<TauCannon>();
            cannon.chargeSounds = (AudioClip[])TauCannonchargeSounds.Clone();
            cannon.fireSounds = (AudioClip[])TauCannonfireSounds.Clone();
            cannon.aftershockSounds = (AudioClip[])TauCannonaftershockSounds.Clone();
            cannon.overchargeSound = TauCannonoverchargeSound;
            cannon.spinUpSound = TauCannonspinUpSound;

            cannon.gameObject.layer = 18;

            tauCann.AddComponent<GPhysHoldable>();

            IgnoreObject(tauCann.GetComponents<Collider>()[0]);
            IgnoreObject(tauCann.GetComponents<Collider>()[1]);

            createdObjects.Add(tauCann);
            return tauCann;
        }

        public GNPC SpawnHair(Vector3 position, Quaternion rotation)
        {
            if (HairPrefab == null)
            {
                Debug.LogError("Hair prefab is null. Cannot spawn Hair.");
                return null;
            }
            GameObject hairObj = Instantiate(HairPrefab, position, rotation);
            if (hairObj == null)
            {
                Debug.LogError("Failed to instantiate Hair.");
                return null;
            }
            var hair = hairObj.AddComponent<XenHair>();
            Debug.Log($"Spawned Hair at {position}");
            createdObjects.Add(hairObj);
            return hair;
        }

        public GNPC SpawnBug(Vector3 position, Quaternion rotation)
        {
            if (BugPrefab == null)
            {
                Debug.LogError("Bug prefab is null. Cannot spawn Bug.");
                return null;
            }
            GameObject bugObj = Instantiate(BugPrefab, position, rotation);
            if (bugObj == null)
            {
                Debug.LogError("Failed to instantiate Bug.");
                return null;
            }
            var bug = bugObj.AddComponent<Bug>();
            Debug.Log($"Spawned Bug at {position}");
            createdObjects.Add(bugObj);
            return bug;
        }

        public GameObject SpawnAirboat(Vector3 position, Quaternion rotation)
        {
            if (AirboatPrefab == null)
            {
                Debug.LogError("Airboat prefab is null. Cannot spawn Airboat.");
                return null;
            }

            GameObject airboat = Instantiate(AirboatPrefab, position, rotation);
            if (airboat == null)
            {
                Debug.LogError("Failed to instantiate Airboat.");
                return null;
            }

            var airboatController = airboat.AddComponent<AirboatController>();
            airboatController.rb = airboat.GetComponent<Rigidbody>();
            airboatController.audioSource = airboat.GetComponent<AudioSource>();
            if (airboatController.audioSource == null)
                airboatController.audioSource = airboat.AddComponent<AudioSource>();

            airboat.layer = 18;

            airboat.GetComponent<Collider>().includeLayers = LayerMask.GetMask(
                "Gorilla Object",
                "Default",
                "NoMirror"
            );
            airboat.GetComponent<Collider>().excludeLayers = LayerMask.GetMask(
                "Gorilla Head",
                "GorillaEquipmentContainer"
            );

            airboatController.seat = airboat.transform.GetChild(1);

            try
            {
                IgnoreObject(airboat.GetComponent<Collider>());
                IgnoreObject(
                    VRRig.LocalRig.gameObject.GetComponent<Collider>(),
                    airboat.GetComponent<Collider>()
                );
                IgnoreObject(
                    airboat.gameObject.GetComponent<Collider>(),
                    airboat.GetComponent<Collider>()
                );
                try
                {
                    IgnoreObject(
                        GameObject.Find("Local Gorilla Player").gameObject.GetComponent<Collider>(),
                        airboat.GetComponent<Collider>()
                    );
                }
                catch (Exception ex)
                {
                    Debug.LogWarning(
                        $"Failed to ignore Local Gorilla Player collider: {ex.Message}"
                    );
                }

                Collider airboatCol = airboat.GetComponent<Collider>();
                if (airboatCol != null)
                    IgnoreObject(airboatCol, airboat.GetComponent<Collider>());

                if (VRRig.LocalRig != null)
                {
                    Collider rigCol = VRRig.LocalRig.gameObject.GetComponent<Collider>();
                    if (rigCol != null)
                        IgnoreObject(rigCol);

                    Transform vrRigTransform = VRRig.LocalRig.transform;
                    int childCount = vrRigTransform.childCount;
                    for (int i = 0; i < childCount; i++)
                    {
                        Transform child = vrRigTransform.GetChild(i);
                        Collider childCol = child.GetComponent<Collider>();
                        if (childCol != null)
                            IgnoreObject(childCol, airboat.GetComponent<Collider>());
                    }
                }

                if (GTPlayer.Instance != null)
                {
                    Transform gtPlayerTransform = GTPlayer.Instance.transform;
                    int childCount = gtPlayerTransform.childCount;
                    for (int i = 0; i < childCount; i++)
                    {
                        Transform child = gtPlayerTransform.GetChild(i);
                        Collider childCol = child.GetComponent<Collider>();
                        if (childCol != null)
                            IgnoreObject(childCol, airboat.GetComponent<Collider>());
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                Debug.LogWarning($"Failed to ignore Local Gorilla Player collider: {e.Message}");
            }

            IgnoreAllPlayerColliders(
                GameObject.Find("Local Gorilla Player"),
                airboat.GetComponent<Collider>()
            );
            IgnoreAllPlayerColliders(
                GTPlayer.Instance.gameObject,
                airboat.GetComponent<Collider>()
            );

            Debug.Log($"Spawned Airboat at {position}");
            createdObjects.Add(airboat);
            return airboat;
        }

        public GameObject SpawnScoutCar(Vector3 position, Quaternion rotation)
        {
            if (ScoutCarPrefab == null)
            {
                Debug.LogError("scoutcar prefab is null. Cannot spawn scoutcar.");
                return null;
            }

            GameObject scoutcar = Instantiate(ScoutCarPrefab, position, rotation);
            if (scoutcar == null)
            {
                Debug.LogError("Failed to instantiate scoutcar.");
                return null;
            }

            var scoutcarController = scoutcar.AddComponent<ScoutCar>();

            scoutcar.layer = 18;

            scoutcar.GetComponent<Collider>().includeLayers = LayerMask.GetMask(
                "Gorilla Object",
                "Default",
                "NoMirror"
            );
            scoutcar.GetComponent<Collider>().excludeLayers = LayerMask.GetMask(
                "Gorilla Head",
                "GorillaEquipmentContainer"
            );

            scoutcarController.frontLeftWheel = scoutcar
                .transform.GetChild(0)
                .GetChild(0)
                .GetChild(0)
                .GetChild(0)
                .GetChild(0)
                .GetComponent<WheelCollider>();
            scoutcarController.frontRightWheel = scoutcar
                .transform.GetChild(0)
                .GetChild(0)
                .GetChild(1)
                .GetChild(0)
                .GetChild(0)
                .GetComponent<WheelCollider>();
            scoutcarController.rearLeftWheel = scoutcar
                .transform.GetChild(0)
                .GetChild(0)
                .GetChild(2)
                .GetChild(1)
                .GetComponent<WheelCollider>();
            scoutcarController.rearRightWheel = scoutcar
                .transform.GetChild(0)
                .GetChild(0)
                .GetChild(3)
                .GetChild(1)
                .GetComponent<WheelCollider>();

            scoutcarController.frontLeftWheel.includeLayers = LayerMask.GetMask(
                "Gorilla Object",
                "Default",
                "NoMirror"
            );
            scoutcarController.frontRightWheel.includeLayers = LayerMask.GetMask(
                "Gorilla Object",
                "Default",
                "NoMirror"
            );
            scoutcarController.rearLeftWheel.includeLayers = LayerMask.GetMask(
                "Gorilla Object",
                "Default",
                "NoMirror"
            );
            scoutcarController.rearRightWheel.includeLayers = LayerMask.GetMask(
                "Gorilla Object",
                "Default",
                "NoMirror"
            );
            scoutcarController.frontLeftWheel.excludeLayers = LayerMask.GetMask(
                "Gorilla Head",
                "GorillaEquipmentContainer"
            );
            scoutcarController.frontRightWheel.excludeLayers = LayerMask.GetMask(
                "Gorilla Head",
                "GorillaEquipmentContainer"
            );
            scoutcarController.rearLeftWheel.excludeLayers = LayerMask.GetMask(
                "Gorilla Head",
                "GorillaEquipmentContainer"
            );
            scoutcarController.rearRightWheel.excludeLayers = LayerMask.GetMask(
                "Gorilla Head",
                "GorillaEquipmentContainer"
            );

            var boostEffects = new List<ParticleSystem>();
            void FindBoostEffects(Transform parent, HashSet<Transform> foundParents)
            {
                for (int i = 0, childCount = parent.childCount; i < childCount; i++)
                {
                    Transform child = parent.GetChild(i);
                    if (child.name == "BoostEffect_P" && !foundParents.Contains(child.parent))
                    {
                        var ps = child.GetComponentInChildren<ParticleSystem>();
                        if (ps != null)
                        {
                            boostEffects.Add(ps);
                            foundParents.Add(child.parent);
                            if (boostEffects.Count == 2)
                                return;
                        }
                    }
                    if (boostEffects.Count < 2)
                        FindBoostEffects(child, foundParents);
                    if (boostEffects.Count == 2)
                        return;
                }
            }
            boostEffects.Clear();
            FindBoostEffects(scoutcar.transform, new HashSet<Transform>());
            scoutcarController.boostParticles = boostEffects.ToArray();

            scoutcarController.frontLeftWheelTransform = scoutcarController
                .frontLeftWheel
                .transform;
            scoutcarController.frontRightWheelTransform = scoutcarController
                .frontRightWheel
                .transform;
            scoutcarController.rearLeftWheelTransform = scoutcarController.rearLeftWheel.transform;
            scoutcarController.rearRightWheelTransform = scoutcarController
                .rearRightWheel
                .transform;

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
                IgnoreObject(
                    VRRig.LocalRig.gameObject.GetComponent<Collider>(),
                    scoutcar.GetComponent<Collider>(),
                    scoutcar.transform
                );
                IgnoreObject(
                    scoutcar.gameObject.GetComponent<Collider>(),
                    scoutcar.GetComponent<Collider>(),
                    scoutcar.transform
                );
                try
                {
                    IgnoreObject(
                        GameObject.Find("Local Gorilla Player").gameObject.GetComponent<Collider>(),
                        scoutcar.GetComponent<Collider>(),
                        scoutcar.transform
                    );
                }
                catch (Exception ex)
                {
                    Debug.LogWarning(
                        $"Failed to ignore Local Gorilla Player collider: {ex.Message}"
                    );
                }

                Collider scoutcarCol = scoutcar.GetComponent<Collider>();
                if (scoutcarCol != null)
                    IgnoreObject(
                        scoutcarCol,
                        scoutcar.GetComponent<Collider>(),
                        scoutcar.transform
                    );

                if (VRRig.LocalRig != null)
                {
                    Collider rigCol = VRRig.LocalRig.gameObject.GetComponent<Collider>();
                    if (rigCol != null)
                        IgnoreObject(rigCol, null, scoutcar.transform);

                    foreach (Transform child in VRRig.LocalRig.transform)
                    {
                        Collider childCol = child.GetComponent<Collider>();
                        if (childCol != null)
                            IgnoreObject(
                                childCol,
                                scoutcar.GetComponent<Collider>(),
                                scoutcar.transform
                            );
                    }
                }

                if (GTPlayer.Instance != null)
                {
                    foreach (Transform child in GTPlayer.Instance.transform)
                    {
                        Collider childCol = child.GetComponent<Collider>();
                        if (childCol != null)
                            IgnoreObject(
                                childCol,
                                scoutcar.GetComponent<Collider>(),
                                scoutcar.transform
                            );
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                Debug.LogWarning($"Failed to ignore Local Gorilla Player collider: {e.Message}");
            }

            IgnoreAllPlayerColliders(
                GameObject.Find("Local Gorilla Player"),
                scoutcar.GetComponent<Collider>(),
                scoutcar.transform
            );
            IgnoreAllPlayerColliders(
                GTPlayer.Instance.gameObject,
                scoutcar.GetComponent<Collider>(),
                scoutcar.transform
            );

            Debug.Log($"Spawned scoutcar at {position}");
            createdObjects.Add(scoutcar);
            return scoutcar;
        }

        public GameObject SpawnPlane(Vector3 position, Quaternion rotation)
        {
            if (PlanePrefab == null)
            {
                Debug.LogError("Plane prefab is null. Cannot spawn plane.");
                return null;
            }
            GameObject plane = Instantiate(PlanePrefab, position, rotation);
            if (plane == null)
            {
                Debug.LogError("Failed to instantiate Plane.");
                return null;
            }
            var planeController = plane.AddComponent<Plane>();
            planeController.rb = plane.GetComponent<Rigidbody>();
            planeController.planeCollider = plane.GetComponent<Collider>();
            planeController.engineAudio = plane.GetComponent<AudioSource>();
            planeController.rb.mass = 1;
            // Try to find centerOfLift, seatTransform, leavePoint if present
            Transform centerOfLift = plane.transform.Find("centre");
            if (centerOfLift != null)
                planeController.centerOfLift = centerOfLift;
            Transform seatTransform = plane.transform.Find("seat");
            if (seatTransform != null)
                planeController.seatTransform = seatTransform;
            Transform leavePoint = plane.transform.Find("exet");
            if (leavePoint != null)
                planeController.leavePoint = leavePoint;
            // Try to find oneHitSFX AudioSource if present
            plane.layer = 18;
            IgnoreObject(planeController.planeCollider);
            IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, planeController.planeCollider);
            IgnoreAllPlayerColliders(
                GameObject.Find("Local Gorilla Player"),
                planeController.planeCollider
            );
            Debug.Log("Spawned Plane at " + position);

            // temp fix, set all collider and rigidbody include layers to everything instead of me having to set it in the editor
            planeController.rb.includeLayers = -1;
            planeController.planeCollider.includeLayers = -1;

            createdObjects.Add(plane);
            return plane;
        }

        public GameObject SpawnJalopy(Vector3 position, Quaternion rotation)
        {
            if (JalopyPrefab == null)
            {
                Debug.LogError("JalopyPrefab prefab is null. Cannot spawn jalopy.");
                return null;
            }

            GameObject jalopy = Instantiate(JalopyPrefab, position, rotation);
            if (jalopy == null)
            {
                Debug.LogError("Failed to instantiate JalopyPrefab.");
                return null;
            }

            var jalopyController = jalopy.AddComponent<Jalopy>();

            jalopy.layer = 18;

            jalopy.GetComponent<Collider>().includeLayers = LayerMask.GetMask(
                "Gorilla Object",
                "Default",
                "NoMirror"
            );
            jalopy.GetComponent<Collider>().excludeLayers = LayerMask.GetMask(
                "Gorilla Head",
                "GorillaEquipmentContainer"
            );

            jalopyController.frontLeftWheel = jalopyController
                .findBone("LColF")
                .GetComponent<WheelCollider>();
            jalopyController.frontRightWheel = jalopyController
                .findBone("RColF")
                .GetComponent<WheelCollider>();
            jalopyController.rearLeftWheel = jalopyController
                .findBone("LCol")
                .GetComponent<WheelCollider>();
            jalopyController.rearRightWheel = jalopyController
                .findBone("RCol")
                .GetComponent<WheelCollider>();

            jalopyController.frontLeftWheel.includeLayers = LayerMask.GetMask(
                "Gorilla Object",
                "Default",
                "NoMirror"
            );
            jalopyController.frontRightWheel.includeLayers = LayerMask.GetMask(
                "Gorilla Object",
                "Default",
                "NoMirror"
            );
            jalopyController.rearLeftWheel.includeLayers = LayerMask.GetMask(
                "Gorilla Object",
                "Default",
                "NoMirror"
            );
            jalopyController.rearRightWheel.includeLayers = LayerMask.GetMask(
                "Gorilla Object",
                "Default",
                "NoMirror"
            );
            jalopyController.frontLeftWheel.excludeLayers = LayerMask.GetMask(
                "Gorilla Head",
                "GorillaEquipmentContainer"
            );
            jalopyController.frontRightWheel.excludeLayers = LayerMask.GetMask(
                "Gorilla Head",
                "GorillaEquipmentContainer"
            );
            jalopyController.rearLeftWheel.excludeLayers = LayerMask.GetMask(
                "Gorilla Head",
                "GorillaEquipmentContainer"
            );
            jalopyController.rearRightWheel.excludeLayers = LayerMask.GetMask(
                "Gorilla Head",
                "GorillaEquipmentContainer"
            );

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
                            if (boostEffects.Count == 2)
                                return;
                        }
                    }
                    if (boostEffects.Count < 2)
                        FindBoostEffects(child, foundParents);
                    if (boostEffects.Count == 2)
                        return;
                }
            }
            boostEffects.Clear();
            FindBoostEffects(jalopy.transform, new HashSet<Transform>());
            jalopyController.boostParticles = boostEffects.ToArray();

            jalopyController.frontLeftWheelTransform =
                jalopyController.frontLeftWheel.transform.GetChild(0);
            jalopyController.frontRightWheelTransform =
                jalopyController.frontRightWheel.transform.GetChild(0);
            jalopyController.rearLeftWheelTransform =
                jalopyController.rearLeftWheel.transform.GetChild(0);
            jalopyController.rearRightWheelTransform =
                jalopyController.rearRightWheel.transform.GetChild(0);

            jalopyController.engineAudio = jalopy.GetComponent<AudioSource>();

            jalopyController.seatTransform = jalopy.transform.GetChild(0);

            IgnoreObject(jalopy.GetComponent<Collider>(), jalopyController.frontLeftWheel);
            IgnoreObject(jalopy.GetComponent<Collider>(), jalopyController.frontRightWheel);
            IgnoreObject(jalopy.GetComponent<Collider>(), jalopyController.rearLeftWheel);
            IgnoreObject(jalopy.GetComponent<Collider>(), jalopyController.rearRightWheel);

            jalopyController.SetupWheelCollider(jalopyController.frontLeftWheel);
            jalopyController.SetupWheelCollider(jalopyController.frontRightWheel);
            jalopyController.SetupWheelCollider(jalopyController.rearLeftWheel);
            jalopyController.SetupWheelCollider(jalopyController.rearRightWheel);

            try
            {
                IgnoreObject(jalopy.GetComponent<Collider>(), null, jalopy.transform);
                IgnoreObject(
                    VRRig.LocalRig.gameObject.GetComponent<Collider>(),
                    jalopy.GetComponent<Collider>(),
                    jalopy.transform
                );
                IgnoreObject(
                    jalopy.gameObject.GetComponent<Collider>(),
                    jalopy.GetComponent<Collider>(),
                    jalopy.transform
                );
                try
                {
                    IgnoreObject(
                        GameObject.Find("Local Gorilla Player").gameObject.GetComponent<Collider>(),
                        jalopy.GetComponent<Collider>(),
                        jalopy.transform
                    );
                }
                catch (Exception ex)
                {
                    Debug.LogWarning(
                        $"Failed to ignore Local Gorilla Player collider: {ex.Message}"
                    );
                }

                Collider jalopyCol = jalopy.GetComponent<Collider>();
                if (jalopyCol != null)
                    IgnoreObject(jalopyCol, jalopy.GetComponent<Collider>(), jalopy.transform);

                if (VRRig.LocalRig != null)
                {
                    Collider rigCol = VRRig.LocalRig.gameObject.GetComponent<Collider>();
                    if (rigCol != null)
                        IgnoreObject(rigCol, null, jalopy.transform);

                    foreach (Transform child in VRRig.LocalRig.transform)
                    {
                        Collider childCol = child.GetComponent<Collider>();
                        if (childCol != null)
                            IgnoreObject(
                                childCol,
                                jalopy.GetComponent<Collider>(),
                                jalopy.transform
                            );
                    }
                }

                if (GTPlayer.Instance != null)
                {
                    foreach (Transform child in GTPlayer.Instance.transform)
                    {
                        Collider childCol = child.GetComponent<Collider>();
                        if (childCol != null)
                            IgnoreObject(
                                childCol,
                                jalopy.GetComponent<Collider>(),
                                jalopy.transform
                            );
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                Debug.LogWarning($"Failed to ignore Local Gorilla Player collider: {e.Message}");
            }

            IgnoreAllPlayerColliders(
                GameObject.Find("Local Gorilla Player"),
                jalopy.GetComponent<Collider>(),
                jalopy.transform
            );
            IgnoreAllPlayerColliders(
                GTPlayer.Instance.gameObject,
                jalopy.GetComponent<Collider>(),
                jalopy.transform
            );

            Debug.Log($"Spawned jalopy at {position}");
            createdObjects.Add(jalopy);
            return jalopy;
        }

        public GNPC SpawnControlSphere(Vector3 position, Quaternion rotation)
        {
            if (ControlSpherePrefab == null)
            {
                Debug.LogError("Control Sphere prefab is null. Cannot spawn Control Sphere.");
                return null;
            }

            GameObject controlSphereObj = Instantiate(ControlSpherePrefab, position, rotation);
            if (controlSphereObj == null)
            {
                Debug.LogError("Failed to instantiate Control Sphere.");
                return null;
            }

            ControlSphere ai = controlSphereObj.AddComponent<ControlSphere>();

            ai.idleSounds =
                ControlSphereidleSounds != null
                ? (AudioClip[])ControlSphereidleSounds.Clone()
                : new AudioClip[0];

            ai.alertSounds =
                ControlSpherealertSounds != null
                ? (AudioClip[])ControlSpherealertSounds.Clone()
                : new AudioClip[0];

            ai.attackSounds =
                ControlSphereattackSounds != null
                ? (AudioClip[])ControlSphereattackSounds.Clone()
                : new AudioClip[0];

            ai.painSounds =
                ControlSpherepainSounds != null
                ? (AudioClip[])ControlSpherepainSounds.Clone()
                : new AudioClip[0];

            ai.deathSounds =
                ControlSpheredeathSounds != null
                ? (AudioClip[])ControlSpheredeathSounds.Clone()
                : new AudioClip[0];

            ai.motorSound = ControlSpheremotorSound;

            Debug.Log($"Spawned Control Sphere at {position}");
            createdObjects.Add(controlSphereObj);
            return ai;
        }


        public GameObject SpawnBomb(Vector3 position, Quaternion rotation)
        {
            GameObject bomb = Instantiate(BombPrefab, position, rotation);
            if (bomb == null)
            {
                Debug.LogError("Failed to instantiate Bomb.");
                return null;
            }
            bomb.AddComponent<ExplosiveObject>();
            bomb.AddComponent<GPhysHoldable>();
            bomb.GetComponent<ExplosiveObject>().source = bomb
                .transform.GetChild(0)
                .gameObject.GetComponent<AudioSource>();
            bomb.GetComponent<ExplosiveObject>().effect = bomb
                .transform.GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();
            bomb.AddComponent<PhysicObject>();
            bomb.GetComponent<PhysicObject>().source = bomb.AddComponent<AudioSource>();
            bomb.GetComponent<PhysicObject>().rb = bomb.GetComponent<Rigidbody>();
            IgnoreObject(bomb.GetComponents<Collider>()[0]);
            IgnoreObject(bomb.GetComponents<Collider>()[1]);
            Debug.Log($"Spawned Bomb: {bomb.name} at {position}");

            createdObjects.Add(bomb);
            return bomb;
        }

        public GNPC SpawnPetRock(Vector3 position, Quaternion rotation)
        {
            if (petRockPrefab == null)
            {
                Debug.LogError("Pet Rock prefab is null. Cannot spawn Pet Rock.");
                return null;
            }
            GameObject petRock = Instantiate(petRockPrefab, position, rotation);
            if (petRock == null)
            {
                Debug.LogError("Failed to instantiate Pet Rock.");
                return null;
            }
            petRock.AddComponent<PetRock>();

            petRock.GetComponent<PetRock>().player = GorillaTagger.Instance.bodyCollider.transform;

            Debug.Log($"Spawned Pet Rock: {petRock.name} at {position}");
            createdObjects.Add(petRock);
            return petRock.GetComponent<PetRock>();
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

        public void UnregisterCustomPlugin(IGPhysPlugin plugin)
        {
            if (plugin == null)
            {
                Debug.LogError("Cannot unregister null plugin");
                return;
            }

            if (customPlugins.Remove(plugin))
            {
                plugin.Cleanup();
                customPlugins.Add(plugin);
                Debug.Log($"Unregistered custom plugin: {plugin.PluginName} v{plugin.Version}");
            }
            else
            {
                Debug.LogWarning($"Plugin not found during unregister: {plugin.PluginName}");
            }
        }

        public void RegisterCustomSpawnable(
            string name,
            Func<Vector3, Quaternion, GameObject> spawnFunction
        )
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

        public GameObject SpawnSCP096(Vector3 position, Quaternion rotation)
        {
            if (SCP096Prefab == null)
            {
                Debug.LogError("SCP-096 prefab is null. Cannot spawn SCP-096.");
                return null;
            }
            GameObject scp096 = Instantiate(SCP096Prefab, position, rotation);
            if (scp096 == null)
            {
                Debug.LogError("Failed to instantiate SCP-096.");
                return null;
            }
            SCP096 scp096AI = scp096.AddComponent<SCP096>();
            scp096AI.InitiateBoom();
            scp096AI.calmBreathing = scp096Sounds[0];
            scp096AI.triggerScream = scp096Sounds[1];
            scp096AI.rageRunning = scp096Sounds[2];
            createdObjects.Add(scp096);
            return scp096;
        }

        public GameObject SpawnSCP173(Vector3 position, Quaternion rotation)
        {
            if (SCP173Prefab == null)
            {
                Debug.LogError("SCP-173 prefab is null. Cannot spawn SCP-173.");
                return null;
            }
            GameObject scp173 = Instantiate(SCP173Prefab, position, rotation);
            if (scp173 == null)
            {
                Debug.LogError("Failed to instantiate SCP-173.");
                return null;
            }
            SCP173 scp173AI = scp173.AddComponent<SCP173>();
            scp173AI.target = Camera.main.transform;

            createdObjects.Add(scp173);
            return scp173;
        }

        public GNPC SpawnGunship(Vector3 position, Quaternion rotation, bool noMusic = false)
        {
            if (GunShipPrefab == null)
            {
                Debug.LogError("Gunship prefab is null. Cannot spawn Gunship.");
                return null;
            }
            GameObject gunship = Instantiate(GunShipPrefab, position, rotation);
            if (gunship == null)
            {
                Debug.LogError("Failed to instantiate Gunship.");
                return null;
            }
            GunShip gunshipAI = gunship.AddComponent<GunShip>();
            gunshipAI.dontPlayMusic = noMusic;
            gunshipAI.engineSounds =
                GSengineSounds != null ? (AudioClip[])GSengineSounds.Clone() : new AudioClip[0];
            gunshipAI.machineGunSounds =
                GSmachineGunSounds != null
                    ? (AudioClip[])GSmachineGunSounds.Clone()
                    : new AudioClip[0];
            gunshipAI.alertSounds =
                GSalertSounds != null ? (AudioClip[])GSalertSounds.Clone() : new AudioClip[0];

            createdObjects.Add(gunship);

            return gunshipAI;
        }

        public GNPC SpawnXenPlantLight(Vector3 position, Quaternion rotation)
        {
            if (XenPlantLightPrefab == null)
            {
                Debug.LogError("Xen Plant Light prefab is null. Cannot spawn Xen Plant Light.");
                return null;
            }
            GameObject xenPlantLight = Instantiate(XenPlantLightPrefab, position, rotation);
            if (xenPlantLight == null)
            {
                Debug.LogError("Failed to instantiate Xen Plant Light.");
                return null;
            }
            XenPlantLight xenPlantLightAI = xenPlantLight.AddComponent<XenPlantLight>();
            xenPlantLightAI.activationSounds =
                XenPlantLightactivationSounds != null
                    ? (AudioClip[])XenPlantLightactivationSounds.Clone()
                    : new AudioClip[0];
            xenPlantLightAI.ambientSounds =
                XenPlantLightambientSounds != null
                    ? (AudioClip[])XenPlantLightambientSounds.Clone()
                    : new AudioClip[0];
            IgnoreAllPlayerColliders(xenPlantLight, null);
            IgnoreObject(xenPlantLight.GetComponents<Collider>()[0]);
            xenPlantLight.gameObject.layer = 18; // set to "Gorilla Object" layer

            createdObjects.Add(xenPlantLight);
            return xenPlantLightAI;
        }

        public GNPC TrySpawnXenPlantLight(Vector3 position)
        {
            Vector3 spawnPosition = position + Vector3.up * 0.5f;
            Quaternion spawnRotation = Quaternion.identity;
            RaycastHit hit;
            if (Physics.Raycast(spawnPosition, Vector3.down, out hit, 20f))
            {
                spawnPosition = hit.point;
                spawnRotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
            }
            else
            {
                Debug.LogWarning(
                    "No suitable ground found for Xen Plant Light. Spawning at default height."
                );
            }
            return SpawnXenPlantLight(spawnPosition, spawnRotation);
        }

        public GNPC TrySpawnHair(Vector3 position)
        {
            Vector3 spawnPosition = position + Vector3.up * 0.5f;
            Quaternion spawnRotation = Quaternion.identity;
            RaycastHit hit;
            if (Physics.Raycast(spawnPosition, Vector3.down, out hit, 20f))
            {
                spawnPosition = hit.point;
                spawnRotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
            }
            else
            {
                Debug.LogWarning(
                    "No suitable ground found for Xen Plant Light. Spawning at default height."
                );
            }
            return SpawnHair(spawnPosition, spawnRotation);
        }

        public GNPC SpawnRoach(Vector3 position, Quaternion rotation)
        {
            if(RoachPrefab == null)
            {
                Debug.LogError("Roach prefab is null. Cannot spawn Roach.");
                return null;
            }
            GameObject roach = Instantiate(RoachPrefab, position, rotation);
            if (roach == null)
            {
                Debug.LogError("Failed to instantiate Roach.");
                return null;
            }
            Roach roachAI = roach.AddComponent<Roach>();
            roachAI.walkSounds =
                RoachwalkSounds != null
                ? (AudioClip[])RoachwalkSounds.Clone()
                : new AudioClip[0];
            roachAI.deathSounds =
                RoachdeathSounds != null
                ? (AudioClip[])RoachdeathSounds.Clone()
                : new AudioClip[0];
            roachAI.smashSounds =
                RoachsmashSounds != null
                ? (AudioClip[])RoachsmashSounds.Clone()
                : new AudioClip[0];
            createdObjects.Add(roach);
            return roachAI;
        }

        public GNPC SpawnGeneworm(Vector3 position, Quaternion rotation)
        {
            if (GenewormPrefab == null)
            {
                Debug.LogError("Geneworm prefab is null. Cannot spawn Geneworm.");
                return null;
            }

            GameObject geneworm = Instantiate(GenewormPrefab, position, rotation);
            if (geneworm == null)
            {
                Debug.LogError("Failed to instantiate Geneworm.");
                return null;
            }

            Geneworm ai = geneworm.AddComponent<Geneworm>();

            ai.bothEyesOpen = GenewormbothEyesOpen;
            ai.bothEyesClosed = GenewormbothEyesClosed;
            ai.leftEyeClosed = GenewormrightEyeClosed;
            ai.rightEyeClosed = GenewormleftEyeClosed;

            ai.idleSounds =
                GenewormidleSounds != null
                ? (AudioClip[])GenewormidleSounds.Clone()
                : new AudioClip[0];

            ai.alertSounds =
                GenewormalertSounds != null
                ? (AudioClip[])GenewormalertSounds.Clone()
                : new AudioClip[0];

            ai.attackSounds =
                GenewormattackSounds != null
                ? (AudioClip[])GenewormattackSounds.Clone()
                : new AudioClip[0];

            ai.painSounds =
                GenewormpainSounds != null
                ? (AudioClip[])GenewormpainSounds.Clone()
                : new AudioClip[0];

            ai.deathSounds =
                GenewormdeathSounds != null
                ? (AudioClip[])GenewormdeathSounds.Clone()
                : new AudioClip[0];

            ai.entrySound = GenewormentrySound;
            ai.eyePainSound = GenewormeyePainSound;
            ai.finalPainSound = GenewormfinalPainSound;
            ai.finalPainLoopSound = GenewormfinalPainLoopSound;
            ai.finalPainDestroySound = GenewormfinalPainDestroySound;

            createdObjects.Add(geneworm);
            return ai;
        }

        public GNPC SpawnPitworm(Vector3 position, Quaternion rotation)
        {
            if (PitwormPrefab == null)
            {
                Debug.LogError("Pitworm prefab is null. Cannot spawn Pitworm.");
                return null;
            }

            GameObject pitworm = Instantiate(PitwormPrefab, position, rotation);
            if (pitworm == null)
            {
                Debug.LogError("Failed to instantiate Pitworm.");
                return null;
            }

            Pitworm pitwormAI = pitworm.AddComponent<Pitworm>();

            pitwormAI.idleSounds =
                PitwormidleSounds != null
                ? (AudioClip[])PitwormidleSounds.Clone()
                : new AudioClip[0];

            pitwormAI.alertSounds =
                PitwormalertSounds != null
                ? (AudioClip[])PitwormalertSounds.Clone()
                : new AudioClip[0];

            pitwormAI.meleeAttackSounds =
                PitwormmeleeAttackSounds != null
                ? (AudioClip[])PitwormmeleeAttackSounds.Clone()
                : new AudioClip[0];

            pitwormAI.rangedAttackSounds =
                PitwormrangedAttackSounds != null
                ? (AudioClip[])PitwormrangedAttackSounds.Clone()
                : new AudioClip[0];

            pitwormAI.painSounds =
                PitwormpainSounds != null
                ? (AudioClip[])PitwormpainSounds.Clone()
                : new AudioClip[0];

            pitwormAI.deathSounds =
                PitwormdeathSounds != null
                ? (AudioClip[])PitwormdeathSounds.Clone()
                : new AudioClip[0];

            createdObjects.Add(pitworm);
            return pitwormAI;
        }

        public GNPC SpawnBoid(Vector3 position, Quaternion rotation, bool isBaby = false)
        {
            if (BoidPrefab == null)
            {
                Debug.LogError("Boid prefab is null. Cannot spawn Boid.");
                return null;
            }
            GameObject boid = Instantiate(BoidPrefab, position, rotation);
            if (boid == null)
            {
                Debug.LogError("Failed to instantiate Boid.");
                return null;
            }
            Boid boidAI = boid.AddComponent<Boid>();
            // boid has no sounds

            if (isBaby)
            {
                boid.transform.localScale = BoidPrefab.transform.localScale * 0.7f;
            }

            createdObjects.Add(boid);
            return boidAI;
        }

        public GNPC SpawnHumanGrunt(Vector3 position, Quaternion rotation)
        {
            if (humanGruntPrefab == null)
            {
                Debug.LogError("Human Grunt prefab is null. Cannot spawn Human Grunt.");
                return null;
            }
            GameObject humanGrunt = Instantiate(humanGruntPrefab, position, rotation);
            if (humanGrunt == null)
            {
                Debug.LogError("Failed to instantiate Human Grunt.");
                return null;
            }
            HumanGrunt humanGruntAI = humanGrunt.AddComponent<HumanGrunt>();
            humanGruntAI.idleQuestions =
                humanGruntidleQuestions != null
                    ? (AudioClip[])humanGruntidleQuestions.Clone()
                    : new AudioClip[0];

            humanGruntAI.idleAnswers =
                humanGruntidleAnswers != null
                    ? (AudioClip[])humanGruntidleAnswers.Clone()
                    : new AudioClip[0];

            humanGruntAI.checkInSounds =
                humanGruntcheckInSounds != null
                    ? (AudioClip[])humanGruntcheckInSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.clearSounds =
                humanGruntclearSounds != null
                    ? (AudioClip[])humanGruntclearSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.playerSpottedSounds =
                humanGruntplayerSpottedSounds != null
                    ? (AudioClip[])humanGruntplayerSpottedSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.alienSpottedSounds =
                humanGruntalienSpottedSounds != null
                    ? (AudioClip[])humanGruntalienSpottedSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.chargingSounds =
                humanGruntchargingSounds != null
                    ? (AudioClip[])humanGruntchargingSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.tauntSounds =
                humanGrunttauntSounds != null
                    ? (AudioClip[])humanGrunttauntSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.coverSounds =
                humanGruntcoverSounds != null
                    ? (AudioClip[])humanGruntcoverSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.grenadeThrowSounds =
                humanGruntgrenadeThrowSounds != null
                    ? (AudioClip[])humanGruntgrenadeThrowSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.grenadeWarningSounds =
                humanGruntgrenadeWarningSounds != null
                    ? (AudioClip[])humanGruntgrenadeWarningSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.shootSounds =
                humanGruntshootSounds != null
                    ? (AudioClip[])humanGruntshootSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.reloadSounds =
                humanGruntreloadSounds != null
                    ? (AudioClip[])humanGruntreloadSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.painSounds =
                humanGruntpainSounds != null
                    ? (AudioClip[])humanGruntpainSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.deathSounds =
                humanGruntdeathSounds != null
                    ? (AudioClip[])humanGruntdeathSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.footstepSounds =
                humanGruntfootstepSounds != null
                    ? (AudioClip[])humanGruntfootstepSounds.Clone()
                    : new AudioClip[0];

            humanGruntAI.grenadePrefab = GrenadePrefab;
            createdObjects.Add(humanGrunt);
            return humanGruntAI;
        }

        public GNPC SpawnPitdrone(Vector3 position, Quaternion rotation)
        {
            if (PitdronePrefab == null)
            {
                Debug.LogError("Pitdrone prefab is null. Cannot spawn Pitdrone.");
                return null;
            }

            GameObject pitdrone = Instantiate(PitdronePrefab, position, rotation);
            if (pitdrone == null)
            {
                Debug.LogError("Failed to instantiate Pitdrone.");
                return null;
            }

            Pitdrone pitdroneAI = pitdrone.AddComponent<Pitdrone>();

            pitdroneAI.idleSounds = PitdroneidleSounds != null ? (AudioClip[])PitdroneidleSounds.Clone() : new AudioClip[0];
            pitdroneAI.combatIdleSounds = PitdronecombatIdleSounds != null ? (AudioClip[])PitdronecombatIdleSounds.Clone() : new AudioClip[0];
            pitdroneAI.alertSounds = PitdronealertSounds != null ? (AudioClip[])PitdronealertSounds.Clone() : new AudioClip[0];
            pitdroneAI.meleeAttackSounds = PitdronemeleeAttackSounds != null ? (AudioClip[])PitdronemeleeAttackSounds.Clone() : new AudioClip[0];
            pitdroneAI.rangedAttackSounds = PitdronerangedAttackSounds != null ? (AudioClip[])PitdronerangedAttackSounds.Clone() : new AudioClip[0];
            pitdroneAI.painSounds = PitdronepainSounds != null ? (AudioClip[])PitdronepainSounds.Clone() : new AudioClip[0];
            pitdroneAI.deathSounds = PitdronedeathSounds != null ? (AudioClip[])PitdronedeathSounds.Clone() : new AudioClip[0];
            pitdroneAI.footstepSounds = PitdronefootstepSounds != null ? (AudioClip[])PitdronefootstepSounds.Clone() : new AudioClip[0];
            pitdroneAI.eatSound = PitdroneeatSound;

            createdObjects.Add(pitdrone);
            return pitdroneAI;
        }
        public GNPC SpawnShockTrooper(Vector3 position, Quaternion rotation)
        {
            if (ShockTrooperPrefab == null)
            {
                Debug.LogError("Shock Trooper prefab is null. Cannot spawn Shock Trooper.");
                return null;
            }

            GameObject shockTrooper = Instantiate(ShockTrooperPrefab, position, rotation);
            if (shockTrooper == null)
            {
                Debug.LogError("Failed to instantiate Shock Trooper.");
                return null;
            }

            ShockTrooper shockTrooperAI = shockTrooper.AddComponent<ShockTrooper>();
            shockTrooperAI.painSounds = STpainSounds != null ? (AudioClip[])STpainSounds.Clone() : new AudioClip[0];
            shockTrooperAI.attackSounds = STattackSounds != null ? (AudioClip[])STattackSounds.Clone() : new AudioClip[0];
            shockTrooperAI.fireSounds = STfireSounds != null ? (AudioClip[])STfireSounds.Clone() : new AudioClip[0];
            shockTrooperAI.deathSounds = STdeathSounds != null ? (AudioClip[])STdeathSounds.Clone() : new AudioClip[0];

            createdObjects.Add(shockTrooper);
            return shockTrooperAI;
        }

        public GNPC SpawnSprite(Vector3 position, Quaternion rotation)
        {
            if (SpritePrefab == null)
            {
                Debug.LogError("Sprite prefab is null. Cannot spawn Sprite.");
                return null;
            }
            GameObject sprite = Instantiate(SpritePrefab, position, rotation);
            if (sprite == null)
            {
                Debug.LogError("Failed to instantiate Sprite.");
                return null;
            }
            Sprite spriteAI = sprite.AddComponent<Sprite>();
            createdObjects.Add(sprite);
            return spriteAI;
        }

        public GNPC SpawnVortigore(Vector3 position, Quaternion rotation, Vortigore.VortigoreType type)
        {
            if (VortigorePrefab == null)
            {
                Debug.LogError("Vortigore prefab is null. Cannot spawn Vortigore.");
                return null;
            }

            GameObject vortigore = Instantiate(type == Vortigore.VortigoreType.Adult ? VortigorePrefab : BabyVortigorePrefab, position, rotation);
            if (vortigore == null)
            {
                Debug.LogError("Failed to instantiate Vortigore.");
                return null;
            }

            Vortigore vortigoreAI = vortigore.AddComponent<Vortigore>();
            vortigoreAI.vortigoreType = type;

            vortigoreAI.idleSounds = VortigoreidleSounds != null ? (AudioClip[])VortigoreidleSounds.Clone() : new AudioClip[0];
            vortigoreAI.alertSounds = VortigorealertSounds != null ? (AudioClip[])VortigorealertSounds.Clone() : new AudioClip[0];
            vortigoreAI.communicateSounds = VortigorecommunicateSounds != null ? (AudioClip[])VortigorecommunicateSounds.Clone() : new AudioClip[0];
            vortigoreAI.meleeAttackSounds = VortigoremeleeAttackSounds != null ? (AudioClip[])VortigoremeleeAttackSounds.Clone() : new AudioClip[0];
            vortigoreAI.rangedAttackSounds = VortigorerangedAttackSounds != null ? (AudioClip[])VortigorerangedAttackSounds.Clone() : new AudioClip[0];
            vortigoreAI.painSounds = VortigorepainSounds != null ? (AudioClip[])VortigorepainSounds.Clone() : new AudioClip[0];
            vortigoreAI.deathSounds = VortigoredeathSounds != null ? (AudioClip[])VortigoredeathSounds.Clone() : new AudioClip[0];
            vortigoreAI.footstepSounds = VortigorefootstepSounds != null ? (AudioClip[])VortigorefootstepSounds.Clone() : new AudioClip[0];

            vortigoreAI.vortigoreType = type;

            createdObjects.Add(vortigore);
            return vortigoreAI;
        }


        public GNPC SpawnShockRoach(Vector3 position, Quaternion rotation)
        {
            if (ShockRoachPrefab == null)
            {
                Debug.LogError("Shock Roach prefab is null. Cannot spawn Shock Roach.");
                return null;
            }

            GameObject shockRoach = Instantiate(ShockRoachPrefab, position, rotation);
            if (shockRoach == null)
            {
                Debug.LogError("Failed to instantiate Shock Roach.");
                return null;
            }

            ShockRoach shockRoachAI = shockRoach.AddComponent<ShockRoach>();

            shockRoachAI.idleSounds = ShockRoachidleSounds != null ? (AudioClip[])ShockRoachidleSounds.Clone() : new AudioClip[0];
            shockRoachAI.alertSounds = ShockRoachalertSounds != null ? (AudioClip[])ShockRoachalertSounds.Clone() : new AudioClip[0];
            shockRoachAI.jumpSounds = ShockRoachjumpSounds != null ? (AudioClip[])ShockRoachjumpSounds.Clone() : new AudioClip[0];
            shockRoachAI.attackSounds = ShockRoachattackSounds != null ? (AudioClip[])ShockRoachattackSounds.Clone() : new AudioClip[0];
            shockRoachAI.painSounds = ShockRoachpainSounds != null ? (AudioClip[])ShockRoachpainSounds.Clone() : new AudioClip[0];
            shockRoachAI.deathSounds = ShockRoachdeathSounds != null ? (AudioClip[])ShockRoachdeathSounds.Clone() : new AudioClip[0];
            shockRoachAI.footstepSounds = ShockRoachfootstepSounds != null ? (AudioClip[])ShockRoachfootstepSounds.Clone() : new AudioClip[0];

            createdObjects.Add(shockRoach);
            return shockRoachAI;
        }


        public GNPC[] SpawnBoids(
            Vector3 positon,
            Quaternion rotation,
            int count,
            bool isBaby = false
        )
        {
            GNPC[] boids = new GNPC[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = new Vector3(
                    UnityEngine.Random.Range(-2f, 2f),
                    UnityEngine.Random.Range(-1f, 1f),
                    UnityEngine.Random.Range(-2f, 2f)
                );
                boids[i] = SpawnBoid(positon + offset, rotation, isBaby);
            }
            return boids;
        }

        public GameObject SpawnHEVLongJumpModule(Vector3 position, Quaternion rotation)
        {
            if (LongJumpModel == null)
            {
                Debug.LogError("Long Jump Module prefab is null. Cannot spawn Long Jump Module.");
                return null;
            }
            GameObject longJumpModule = Instantiate(LongJumpModel, position, rotation);
            if (longJumpModule == null)
            {
                Debug.LogError("Failed to instantiate Long Jump Module.");
                return null;
            }
            longJumpModule.AddComponent<LJModuleObject>();
            Debug.Log($"Spawned Long Jump Module: {longJumpModule.name} at {position}");
            createdObjects.Add(longJumpModule);
            return longJumpModule;
        }

        public GNPC SpawnGargauntua(Vector3 position, Quaternion rotation)
        {
            if (GargauntuaPrefab == null)
            {
                Debug.LogError("Gargauntua prefab is null. Cannot spawn Gargauntua.");
                return null;
            }
            GameObject gargauntua = Instantiate(GargauntuaPrefab, position, rotation);
            if (gargauntua == null)
            {
                Debug.LogError("Failed to instantiate Gargauntua.");
                return null;
            }
            Gargantua gargauntuaAI = gargauntua.AddComponent<Gargantua>();
            gargauntuaAI.idleSounds =
                GargauntuaidleSounds != null
                    ? (AudioClip[])GargauntuaidleSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.alertSounds =
                GargauntuaalertSounds != null
                    ? (AudioClip[])GargauntuaalertSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.attackSounds =
                GargauntuaattackSounds != null
                    ? (AudioClip[])GargauntuaattackSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.painSounds =
                GargauntuapainSounds != null
                    ? (AudioClip[])GargauntuapainSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.footstepSounds =
                GargauntuafootstepSounds != null
                    ? (AudioClip[])GargauntuafootstepSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.flameSounds =
                GargauntuaflameSounds != null
                    ? (AudioClip[])GargauntuaflameSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.stompSounds =
                GargauntuastompSounds != null
                    ? (AudioClip[])GargauntuastompSounds.Clone()
                    : new AudioClip[0];
            gargauntuaAI.deathSounds =
                GargauntuadeathSounds != null
                    ? (AudioClip[])GargauntuadeathSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(gargauntua);
            return gargauntuaAI;
        }

        public GNPC SpawnVortigaunt(Vector3 position, Quaternion rotation)
        {
            if (VortigauntPrefab == null)
            {
                Debug.LogError("Vortigaunt prefab is null. Cannot spawn Vortigaunt.");
                return null;
            }
            GameObject vortigaunt = Instantiate(VortigauntPrefab, position, rotation);
            if (vortigaunt == null)
            {
                Debug.LogError("Failed to instantiate Vortigaunt.");
                return null;
            }
            Vortigaunt vortigauntAI = vortigaunt.AddComponent<Vortigaunt>();
            vortigauntAI.idleSounds =
                VortigauntidleSounds != null
                    ? (AudioClip[])VortigauntidleSounds.Clone()
                    : new AudioClip[0];
            vortigauntAI.alertSounds =
                VortigauntalertSounds != null
                    ? (AudioClip[])VortigauntalertSounds.Clone()
                    : new AudioClip[0];
            vortigauntAI.attackHitSounds =
                VortigauntattackHitSounds != null
                    ? (AudioClip[])VortigauntattackHitSounds.Clone()
                    : new AudioClip[0];
            vortigauntAI.attackMissSounds =
                VortigauntattackMissSounds != null
                    ? (AudioClip[])VortigauntattackMissSounds.Clone()
                    : new AudioClip[0];
            vortigauntAI.painSounds =
                VortigauntpainSounds != null
                    ? (AudioClip[])VortigauntpainSounds.Clone()
                    : new AudioClip[0];
            vortigauntAI.deathSounds =
                VortigauntdeathSounds != null
                    ? (AudioClip[])VortigauntdeathSounds.Clone()
                    : new AudioClip[0];
            vortigauntAI.zapSounds =
                VortigauntzapSounds != null
                    ? (AudioClip[])VortigauntzapSounds.Clone()
                    : new AudioClip[0];

            createdObjects.Add(vortigaunt);
            return vortigauntAI;
        }

        public GNPC SpawnRollerMine(Vector3 position, Quaternion rotation)
        {
            if (RollerMinePrefab == null)
            {
                Debug.LogError("Roller Mine prefab is null. Cannot spawn Roller Mine.");
                return null;
            }
            GameObject rollerMine = Instantiate(RollerMinePrefab, position, rotation);
            if (rollerMine == null)
            {
                Debug.LogError("Failed to instantiate Roller Mine.");
                return null;
            }
            RollerMine rollerMineAI = rollerMine.AddComponent<RollerMine>();
            rollerMineAI.idleSounds =
                RollerMineidleSounds != null
                    ? (AudioClip[])RollerMineidleSounds.Clone()
                    : new AudioClip[0];
            rollerMineAI.tauntSounds =
                RollerMinetauntSounds != null
                    ? (AudioClip[])RollerMinetauntSounds.Clone()
                    : new AudioClip[0];
            rollerMineAI.shockSounds =
                RollerMineshockSounds != null
                    ? (AudioClip[])RollerMineshockSounds.Clone()
                    : new AudioClip[0];
            rollerMineAI.warnSounds =
                RollerMinewarnSounds != null
                    ? (AudioClip[])RollerMinewarnSounds.Clone()
                    : new AudioClip[0];
            rollerMineAI.hurtSounds =
                RollerMinehurtSounds != null
                    ? (AudioClip[])RollerMinehurtSounds.Clone()
                    : new AudioClip[0];
            rollerMineAI.explosionSounds =
                RollerMineexplosionSounds != null
                    ? (AudioClip[])RollerMineexplosionSounds.Clone()
                    : new AudioClip[0];
            rollerMineAI.rollSound = RollerMinerollSound;
            rollerMineAI.rollWithSpikesSound = RollerMinerollWithSpikesSound;
            rollerMineAI.pingSound = RollerMinepingSound;
            rollerMineAI.heldSound = RollerMineheldSound;

            createdObjects.Add(rollerMine);
            return rollerMineAI;
        }

        public GameObject getXenSporePrefab(XenSpore.SporeSize size)
        {
            if (XenSporePrefab == null)
            {
                Debug.LogError("Xen Spore prefab is null. Cannot get Xen Spore prefab.");
                return null;
            }
            switch (size)
            {
                case XenSpore.SporeSize.Small:
                    return XenSporeSmallPrefab;

                case XenSpore.SporeSize.Medium:
                    return XenSporeMediumPrefab;

                case XenSpore.SporeSize.Large:
                    return XenSporePrefab;

                default:
                    return XenSporePrefab;
            }
        }

        public GNPC SpawnProtozoan(Vector3 positon, Quaternion rotation)
        {
            if (ProtozoanPrefab == null)
            {
                Debug.LogError("Protozoan prefab is null. Cannot spawn Protozoan.");
                return null;
            }
            GameObject protozoan = Instantiate(ProtozoanPrefab, positon, rotation);
            if (protozoan == null)
            {
                Debug.LogError("Failed to instantiate Protozoan.");
                return null;
            }
            Protozoan protozoanAI = protozoan.AddComponent<Protozoan>();
            createdObjects.Add(protozoan);
            return protozoanAI;
        }

        public GNPC SpawnXenSpore(Vector3 position, Quaternion rotation, XenSpore.SporeSize size)
        {
            GameObject prefab = getXenSporePrefab(size);
            if (prefab == null)
            {
                Debug.LogError("Xen Spore prefab is null. Cannot spawn Xen Spore.");
                return null;
            }
            GameObject xenSpore = Instantiate(prefab, position, rotation);
            if (xenSpore == null)
            {
                Debug.LogError("Failed to instantiate Xen Spore.");
                return null;
            }
            XenSpore xenSporeAI = xenSpore.AddComponent<XenSpore>();
            xenSporeAI.sporeSize = size;
            xenSporeAI.releaseSounds =
                XenSporereleaseSounds != null
                    ? (AudioClip[])XenSporereleaseSounds.Clone()
                    : new AudioClip[0];
            xenSporeAI.damageSounds =
                XenSporedamageSounds != null
                    ? (AudioClip[])XenSporedamageSounds.Clone()
                    : new AudioClip[0];
            xenSporeAI.ambientSounds =
                XenSporeambientSounds != null
                    ? (AudioClip[])XenSporeambientSounds.Clone()
                    : new AudioClip[0];
            IgnoreAllPlayerColliders(xenSpore, null);
            xenSpore.gameObject.layer = 18;
            createdObjects.Add(xenSpore);
            return xenSporeAI;
        }

        public void TrySpawnXenSpore(Vector3 basePos, XenSpore.SporeSize size)
        {
            float maxDistance = 100f;
            int mask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

            RaycastHit hitUp,
                hitDown;
            bool hasUp = Physics.Raycast(basePos, Vector3.up, out hitUp, maxDistance, mask);
            bool hasDown = Physics.Raycast(basePos, Vector3.down, out hitDown, maxDistance, mask);

            if (!hasUp && !hasDown)
                return;

            RaycastHit chosen =
                hasUp && hasDown
                    ? (
                        Vector3.SqrMagnitude(basePos - hitUp.point)
                        < Vector3.SqrMagnitude(basePos - hitDown.point)
                            ? hitUp
                            : hitDown
                    )
                    : (hasUp ? hitUp : hitDown);

            Vector3 forward = Vector3.ProjectOnPlane(Vector3.forward, chosen.normal).normalized;
            if (forward == Vector3.zero)
                forward = Vector3.ProjectOnPlane(Vector3.right, chosen.normal).normalized;

            Quaternion rot = Quaternion.LookRotation(forward, chosen.normal);
            SpawnXenSpore(chosen.point, rot, size);
        }

        public GNPC SpawnManta(
            Vector3 position,
            Quaternion rotation,
            bool isPassive = false,
            Transform circleTransform = null,
            float circleRadius = 15f,
            float circleHeight = 8f,
            float circleSpeed = 1f
        )
        {
            if (MantaPrefab == null)
            {
                Debug.LogError("Manta prefab is null. Cannot spawn Manta.");
                return null;
            }
            GameObject manta = Instantiate(MantaPrefab, position, rotation);
            if (manta == null)
            {
                Debug.LogError("Failed to instantiate Manta.");
                return null;
            }
            Manta mantaAI = manta.AddComponent<Manta>();
            mantaAI.idleSounds =
                MantaIdleSounds != null ? (AudioClip[])MantaIdleSounds.Clone() : new AudioClip[0];
            mantaAI.attackSounds =
                MantaAttackSounds != null
                    ? (AudioClip[])MantaAttackSounds.Clone()
                    : new AudioClip[0];
            mantaAI.deathSounds =
                MantaDeathSounds != null ? (AudioClip[])MantaDeathSounds.Clone() : new AudioClip[0];

            mantaAI.passive = isPassive;
            mantaAI.circleTarget = circleTransform;
            mantaAI.circleRadius = circleRadius;
            mantaAI.circleHeight = circleHeight;
            mantaAI.circleSpeed = circleSpeed;
            createdObjects.Add(manta);
            return mantaAI;
        }

        public GNPC SpawnXenTree(Vector3 positon, Quaternion rotaiton)
        {
            if (XenTreePrefab == null)
            {
                Debug.LogError("Xen Tree prefab is null. Cannot spawn Xen Tree.");
                return null;
            }
            GameObject xenTree = Instantiate(XenTreePrefab, positon, rotaiton);
            if (xenTree == null)
            {
                Debug.LogError("Failed to instantiate Xen Tree.");
                return null;
            }
            XenTree xenTreeAI = xenTree.AddComponent<XenTree>();
            createdObjects.Add(xenTree);
            return xenTreeAI;
        }

        public GameObject SpawnCrowbar(Vector3 position, Quaternion rotation)
        {
            if (CrowbarPrefab == null)
            {
                Debug.LogError("Crowbar prefab is null. Cannot spawn Crowbar.");
                return null;
            }
            GameObject crowbar = Instantiate(CrowbarPrefab, position, rotation);
            if (crowbar == null)
            {
                Debug.LogError("Failed to instantiate Crowbar.");
                return null;
            }
            crowbar.AddComponent<Crowbar>();
            crowbar.AddComponent<GPhysHoldable>();
            crowbar.GetComponent<Crowbar>().audioSource = crowbar.GetComponent<AudioSource>();
            //crowbar.GetComponent<Crowbar>().swingSounds = (AudioClip[])CrowbarswingSounds.Clone();
            //crowbar.GetComponent<Crowbar>().hitSounds = (AudioClip[])CrowbarhitSounds.Clone();
            crowbar.layer = 18;
            IgnoreObject(crowbar.GetComponents<Collider>()[0]);
            IgnoreObject(crowbar.GetComponents<Collider>()[1]);
            Debug.Log("Spawned Crowbar");
            createdObjects.Add(crowbar);
            return crowbar;
        }

        public GNPC SpawnStrider(Vector3 position, Quaternion rotation)
        {
            if (StriderPrefab == null)
            {
                Debug.LogError("Strider prefab is null. Cannot spawn Strider.");
                return null;
            }
            GameObject strider = Instantiate(StriderPrefab, position, rotation);
            if (strider == null)
            {
                Debug.LogError("Failed to instantiate Strider.");
                return null;
            }
            Strider striderAI = strider.AddComponent<Strider>();
            striderAI.walkSounds = StriderwalkSounds;
            striderAI.alertSounds = StrideralertSounds;
            striderAI.cannonSounds = StridercannonSounds;
            striderAI.damageSounds = StriderdamageSounds;
            striderAI.deathSounds = StriderdeathSounds;
            striderAI.animator = strider.GetComponentInChildren<Animator>();

            createdObjects.Add(strider);

            return striderAI;
        }

        public GNPC SpawnZombie(Vector3 position, Quaternion rotation, ZombieType type = ZombieType.Default)
        {
            GameObject prefab = ZombiePrefab;
            switch (type)
            {
                case ZombieType.HEV:
                    prefab = ZombieHEVPrefab;
                    break;

                case ZombieType.Default:
                    prefab = ZombiePrefab;
                    break;
            }
            if (prefab == null)
            {
                Debug.LogError("Zombie prefab is null. Cannot spawn Zombie.");
                return null;
            }
            GameObject zombie = Instantiate(prefab, position, rotation);
            if (zombie == null)
            {
                Debug.LogError("Failed to instantiate Zombie.");
                return null;
            }

            Zombie zombieAI = zombie.AddComponent<Zombie>();
            zombieAI.zombieType = type;
            switch (type)
            {
                case ZombieType.HEV:
                    zombieAI.attackSounds =
    hevFailureSounds != null
        ? (AudioClip[])hevFailureSounds.Clone()
        : new AudioClip[0];
                    zombieAI.attackHitSounds =
                        ZombieattackHitSounds != null
                            ? (AudioClip[])ZombieattackHitSounds.Clone()
                            : new AudioClip[0];
                    zombieAI.attackMissSounds =
                        ZombieattackMissSounds != null
                            ? (AudioClip[])ZombieattackMissSounds.Clone()
                            : new AudioClip[0];
                    zombieAI.idleSounds =
                        hevFailureSounds != null ? (AudioClip[])hevFailureSounds.Clone() : new AudioClip[0];
                    zombieAI.alertSounds =
                        hevFailureSounds != null
                            ? (AudioClip[])hevFailureSounds.Clone()
                            : new AudioClip[0];
                    zombieAI.painSounds =
                        hevFailureSounds != null ? (AudioClip[])hevFailureSounds.Clone() : new AudioClip[0];
                    break;

                case ZombieType.Default:
                    zombieAI.attackSounds =
    ZombieattackSounds != null
        ? (AudioClip[])ZombieattackSounds.Clone()
        : new AudioClip[0];
                    zombieAI.attackHitSounds =
                        ZombieattackHitSounds != null
                            ? (AudioClip[])ZombieattackHitSounds.Clone()
                            : new AudioClip[0];
                    zombieAI.attackMissSounds =
                        ZombieattackMissSounds != null
                            ? (AudioClip[])ZombieattackMissSounds.Clone()
                            : new AudioClip[0];
                    zombieAI.idleSounds =
                        ZombieidleSounds != null ? (AudioClip[])ZombieidleSounds.Clone() : new AudioClip[0];
                    zombieAI.alertSounds =
                        ZombiealertSounds != null
                            ? (AudioClip[])ZombiealertSounds.Clone()
                            : new AudioClip[0];
                    zombieAI.painSounds =
                        ZombiepainSounds != null ? (AudioClip[])ZombiepainSounds.Clone() : new AudioClip[0];
                    break;
            }

            createdObjects.Add(zombie);
            return zombieAI;
        }

        public GNPC SpawnIchthyosaur(Vector3 position, Quaternion rotation)
        {
            if (IchthyosaurPrefab == null)
            {
                Debug.LogError("Ichthyosaur prefab is null. Cannot spawn Ichthyosaur.");
                return null;
            }
            GameObject ichthyosaur = Instantiate(IchthyosaurPrefab, position, rotation);
            if (ichthyosaur == null)
            {
                Debug.LogError("Failed to instantiate Ichthyosaur.");
                return null;
            }
            Ichthyosaur ichthyosaurAI = ichthyosaur.AddComponent<Ichthyosaur>();
            ichthyosaurAI.idleSounds =
                IchthyosauridleSounds != null
                    ? (AudioClip[])IchthyosauridleSounds.Clone()
                    : new AudioClip[0];

            ichthyosaurAI.alertSounds =
                IchthyosauralertSounds != null
                    ? (AudioClip[])IchthyosauralertSounds.Clone()
                    : new AudioClip[0];

            ichthyosaurAI.attackSounds =
                IchthyosaurattackSounds != null
                    ? (AudioClip[])IchthyosaurattackSounds.Clone()
                    : new AudioClip[0];

            ichthyosaurAI.biteSounds =
                IchthyosaurbiteSounds != null
                    ? (AudioClip[])IchthyosaurbiteSounds.Clone()
                    : new AudioClip[0];

            ichthyosaurAI.painSounds =
                IchthyosaurpainSounds != null
                    ? (AudioClip[])IchthyosaurpainSounds.Clone()
                    : new AudioClip[0];

            ichthyosaurAI.deathSounds =
                IchthyosaurdeathSounds != null
                    ? (AudioClip[])IchthyosaurdeathSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(ichthyosaur);
            return ichthyosaurAI;
        }

        public GNPC SpawnLeech(Vector3 positon, Quaternion rotation)
        {
            if (LeechPrefab == null)
            {
                Debug.LogError("Leech prefab is null. Cannot spawn Leech.");
                return null;
            }
            GameObject leech = Instantiate(LeechPrefab, positon, rotation);
            if (leech == null)
            {
                Debug.LogError("Failed to instantiate Leech.");
                return null;
            }
            Leech leechAI = leech.AddComponent<Leech>();
            leechAI.alertSounds =
                LeechalertSounds != null ? (AudioClip[])LeechalertSounds.Clone() : new AudioClip[0];
            leechAI.attackSounds =
                LeechattackSounds != null
                    ? (AudioClip[])LeechattackSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(leech);
            return leechAI;
        }

        public GNPC spawnRandomNPC(Vector3 position, Quaternion rotation, Type[] ignoreNPCs)
        {
            var npcPrefabs = new List<(GameObject prefab, Func<Vector3, Quaternion, GNPC> spawner)>
            {
                (HeadcrabPrefab, (pos, rot) => SpawnHeadcrab(pos, rot)),
                (HoundeyePrefab, (pos, rot) => SpawnHoundeye(pos, rot)),
                (GunShipPrefab, (pos, rot) => SpawnGunship(pos, rot, true)),
                (StriderPrefab, (pos, rot) => SpawnStrider(pos, rot)),
                (BullsquidPrefab, (pos, rot) => SpawnBullSquid(pos, rot)),
                (GonarchPrefab, (pos, rot) => SpawnGonarch(pos, rot)),
            };

            const int maxTries = 10;
            for (int i = 0; i < maxTries; i++)
            {
                int idx = UnityEngine.Random.Range(0, npcPrefabs.Count);
                var (prefab, spawner) = npcPrefabs[idx];
                if (prefab != null)
                {
                    return spawner(position, rotation);
                }
            }

            Debug.LogWarning("No valid NPC prefab found to spawn after multiple attempts.");
            return null;
        }

        private ref GameObject GetHeadcrabPrefab(HeadcrabType type)
        {
            switch (type)
            {
                case HeadcrabType.Fast:
                    return ref HeadcrabPrefab;

                case HeadcrabType.Normal:
                    return ref HeadcrabSlowPrefab;

                case HeadcrabType.Poison:
                    return ref HeadcrabPoisionPrefab;

                case HeadcrabType.Baby:
                    return ref HeadcrabBabyPrefab;

                default:
                    throw new NotImplementedException();
            }
        }

        public GNPC SpawnChumtoad(Vector3 positon, Quaternion rotation)
        {
            if (ChumtoadPrefab == null)
            {
                Debug.LogError("Chumtoad prefab is null. Cannot spawn Chumtoad.");
                return null;
            }
            GameObject chumtoad = Instantiate(ChumtoadPrefab, positon, rotation);
            if (chumtoad == null)
            {
                Debug.LogError("Failed to instantiate Chumtoad.");
                return null;
            }
            Chumtoad chumtoadAI = chumtoad.AddComponent<Chumtoad>();
            chumtoadAI.idleSounds =
                ChumtoadidleSounds != null
                    ? (AudioClip[])ChumtoadidleSounds.Clone()
                    : new AudioClip[0];
            chumtoadAI.alertSounds =
                ChumtoadalertSounds != null
                    ? (AudioClip[])ChumtoadalertSounds.Clone()
                    : new AudioClip[0];
            chumtoadAI.deathSounds =
                ChumtoaddeathSounds != null
                    ? (AudioClip[])ChumtoaddeathSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(chumtoad);
            return chumtoadAI;
        }

        public GNPC SpawnTentacle(Vector3 position, Quaternion rotation)
        {
            if (TentaclePrefab == null)
            {
                Debug.LogError("Tentacle prefab is null. Cannot spawn Tentacle.");
                return null;
            }
            GameObject tentacle = Instantiate(TentaclePrefab, position, rotation);
            if (tentacle == null)
            {
                Debug.LogError("Failed to instantiate Tentacle.");
                return null;
            }
            Tentacle tentacleAI = tentacle.AddComponent<Tentacle>();
            tentacleAI.alertSounds =
                TentaclealertSounds != null
                    ? (AudioClip[])TentaclealertSounds.Clone()
                    : new AudioClip[0];

            tentacleAI.strikeSounds =
                TentaclestrikeSounds != null
                    ? (AudioClip[])TentaclestrikeSounds.Clone()
                    : new AudioClip[0];
            tentacleAI.tapSounds =
                TentacletapSounds != null
                    ? (AudioClip[])TentacletapSounds.Clone()
                    : new AudioClip[0];
            tentacleAI.roarSounds =
                TentacleroarSounds != null
                    ? (AudioClip[])TentacleroarSounds.Clone()
                    : new AudioClip[0];
            tentacleAI.searchSounds =
                TentaclesearchSounds != null
                    ? (AudioClip[])TentaclesearchSounds.Clone()
                    : new AudioClip[0];
            tentacleAI.moveSounds =
                TentaclemoveSounds != null
                    ? (AudioClip[])TentaclemoveSounds.Clone()
                    : new AudioClip[0];
            tentacleAI.ambientSounds =
                TentacleambientSounds != null
                    ? (AudioClip[])TentacleambientSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(tentacle);
            return tentacleAI;
        }

        public GNPC SpawnHeadcrab(
            Vector3 position,
            Quaternion rotation,
            HeadcrabType type = HeadcrabType.Fast
        )
        {
            ref GameObject HCPref = ref GetHeadcrabPrefab(type);

            if (HCPref == null)
            {
                Debug.LogError("Headcrab prefab is null. Cannot spawn headcrab.");
                return null;
            }

            GameObject headcrab = Instantiate(HCPref, position, rotation);
            if (headcrab == null)
            {
                Debug.LogError("Failed to instantiate Headcrab.");
                return null;
            }

            HeadcrabAI ai = headcrab.AddComponent<HeadcrabAI>();

            switch (type)
            {
                case HeadcrabType.Normal:
                    ai.HeadcrabattackSounds =
                        HeadcrabSlowattackSounds != null
                            ? (AudioClip[])HeadcrabSlowattackSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabdeathSounds =
                        HeadcrabSlowdeathSounds != null
                            ? (AudioClip[])HeadcrabSlowdeathSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabidleSounds =
                        HeadcrabSlowidleSounds != null
                            ? (AudioClip[])HeadcrabSlowidleSounds.Clone()
                            : new AudioClip[0];
                    break;

                case HeadcrabType.Baby:
                    ai.HeadcrabattackSounds =
                        HeadcrabSlowattackSounds != null
                            ? (AudioClip[])HeadcrabSlowattackSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabdeathSounds =
                        HeadcrabSlowdeathSounds != null
                            ? (AudioClip[])HeadcrabSlowdeathSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabidleSounds =
                        HeadcrabSlowidleSounds != null
                            ? (AudioClip[])HeadcrabSlowidleSounds.Clone()
                            : new AudioClip[0];
                    break;

                case HeadcrabType.Fast:
                    ai.HeadcrabattackSounds =
                        HeadcrabattackSounds != null
                            ? (AudioClip[])HeadcrabattackSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabdeathSounds =
                        HeadcrabdeathSounds != null
                            ? (AudioClip[])HeadcrabdeathSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabidleSounds =
                        HeadcrabidleSounds != null
                            ? (AudioClip[])HeadcrabidleSounds.Clone()
                            : new AudioClip[0];
                    break;

                case HeadcrabType.Poison:
                    ai.HeadcrabattackSounds =
                        HeadcrabPoisonattackSounds != null
                            ? (AudioClip[])HeadcrabPoisonattackSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabdeathSounds =
                        HeadcrabPoisondeathSounds != null
                            ? (AudioClip[])HeadcrabPoisondeathSounds.Clone()
                            : new AudioClip[0];
                    ai.HeadcrabidleSounds =
                        HeadcrabPoisonidleSounds != null
                            ? (AudioClip[])HeadcrabPoisonidleSounds.Clone()
                            : new AudioClip[0];
                    break;
            }

            ai.player = GorillaTagger.Instance.bodyCollider.transform;

            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.Headcrab,
                position,
                3f,
                int.MaxValue,
                false,
                headcrab.transform
            );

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

            return ai;
        }

        public GNPC SpawnApache(Vector3 position, Quaternion rotation)
        {
            if (ApachePrefab == null)
            {
                Debug.LogError("Apache prefab is null. Cannot spawn Apache.");
                return null;
            }

            GameObject apache = Instantiate(ApachePrefab, position, rotation);
            if (apache == null)
            {
                Debug.LogError("Failed to instantiate Apache.");
                return null;
            }

            Apache apacheAI = apache.AddComponent<Apache>();

            apacheAI.rotorSounds =
                ApacherotorSounds != null
                ? (AudioClip[])ApacherotorSounds.Clone()
                : new AudioClip[0];

            apacheAI.chainGunSounds =
                ApachechainGunSounds != null
                ? (AudioClip[])ApachechainGunSounds.Clone()
                : new AudioClip[0];

            apacheAI.rocketSounds =
                ApacherocketSounds != null
                ? (AudioClip[])ApacherocketSounds.Clone()
                : new AudioClip[0];

            apacheAI.alertSounds =
                ApachealertSounds != null
                ? (AudioClip[])ApachealertSounds.Clone()
                : new AudioClip[0];

            apacheAI.deathSounds =
                ApachedeathSounds != null
                ? (AudioClip[])ApachedeathSounds.Clone()
                : new AudioClip[0];

            createdObjects.Add(apache);
            return apacheAI;
        }


        public GNPC SpawnArcher(Vector3 position, Quaternion rotation)
        {
            if (ArcherPrefab == null)
            {
                Debug.LogError("Archer prefab is null. Cannot spawn Archer.");
                return null;
            }

            GameObject archer = Instantiate(ArcherPrefab, position, rotation);
            if (archer == null)
            {
                Debug.LogError("Failed to instantiate Archer.");
                return null;
            }

            Archer archerAI = archer.AddComponent<Archer>();

            archerAI.idleSounds =
                ArcheridleSounds != null
                ? (AudioClip[])ArcheridleSounds.Clone()
                : new AudioClip[0];

            archerAI.alertSounds =
                ArcheralertSounds != null
                ? (AudioClip[])ArcheralertSounds.Clone()
                : new AudioClip[0];

            archerAI.attackSounds =
                ArcherattackSounds != null
                ? (AudioClip[])ArcherattackSounds.Clone()
                : new AudioClip[0];

            archerAI.biteSounds =
                ArcherbiteSounds != null
                ? (AudioClip[])ArcherbiteSounds.Clone()
                : new AudioClip[0];

            archerAI.painSounds =
                ArcherpainSounds != null
                ? (AudioClip[])ArcherpainSounds.Clone()
                : new AudioClip[0];

            archerAI.deathSounds =
                ArcherdeathSounds != null
                ? (AudioClip[])ArcherdeathSounds.Clone()
                : new AudioClip[0];

            archerAI.spitSound = ArcherspitSound;

            createdObjects.Add(archer);
            return archerAI;
        }

        public GNPC SpawnScientist(Vector3 position, Quaternion rotation)
        {
            if (ScientistPrefab == null)
            {
                Debug.LogError("Scientist prefab is null. Cannot spawn Scientist.");
                return null;
            }
            GameObject scientist = Instantiate(ScientistPrefab, position, rotation);
            if (scientist == null)
            {
                Debug.LogError("Failed to instantiate Scientist.");
                return null;
            }
            Scientist ai = scientist.AddComponent<Scientist>();
            ai.idleSounds = ScientistidleSounds;
            ai.painSounds = ScientistpainSounds;
            ai.deathSounds = ScientistdeathSounds;
            ai.healSounds = ScientisthealSounds;
            ai.panicSounds = ScientistpanicSounds;
            ai.staySounds = ScientiststaySounds;
            ai.followSounds = ScientistfollowSounds;

            createdObjects.Add(scientist);
            return ai;
        }

        public GNPC SpawnHoundeye(
            Vector3 position,
            Quaternion rotation,
            HoundeyeType type = HoundeyeType.Normal
        )
        {
            GameObject prefab = type switch
            {
                HoundeyeType.Normal => HoundeyePrefab,
                HoundeyeType.Starved => StarvedHoundeyePrefab,
                HoundeyeType.Suicidal => HotDogHoundeyePrefab,
                HoundeyeType.Knockback => KnockbackHoundeyePrefab,
                _ => throw new NotImplementedException($"Houndeye type {type} not implemented"),
            };

            if (prefab == null)
            {
                Debug.LogError("Houndeye prefab is null. Cannot spawn Houndeye.");
                return null;
            }

            GameObject houndeye = Instantiate(prefab, position, rotation);
            if (houndeye == null)
            {
                Debug.LogError("Failed to instantiate Houndeye.");
                return null;
            }

            Houndeye ai = houndeye.AddComponent<Houndeye>();
            ai.houndeyeType = type;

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

            return ai;
        }

        public GNPC SpawnAlienController(Vector3 position, Quaternion rotation)
        {
            if (AlienControllerprefab == null)
            {
                Debug.LogError("Alien Controller prefab is null. Cannot spawn Alien Controller.");
                return null;
            }
            GameObject alienController = Instantiate(AlienControllerprefab, position, rotation);
            if (alienController == null)
            {
                Debug.LogError("Failed to instantiate Alien Controller.");
                return null;
            }
            AlienController ai = alienController.AddComponent<AlienController>();
            ai.idleSounds =
                AlienControlleridleSounds != null
                    ? (AudioClip[])AlienControlleridleSounds.Clone()
                    : new AudioClip[0];
            ai.alertSounds =
                AlienControlleralertSounds != null
                    ? (AudioClip[])AlienControlleralertSounds.Clone()
                    : new AudioClip[0];
            ai.attackSounds =
                AlienControllerattackSounds != null
                    ? (AudioClip[])AlienControllerattackSounds.Clone()
                    : new AudioClip[0];
            ai.painSounds =
                AlienControllerpainSounds != null
                    ? (AudioClip[])AlienControllerpainSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                AlienControllerdeathSounds != null
                    ? (AudioClip[])AlienControllerdeathSounds.Clone()
                    : new AudioClip[0];
            ai.headBallPrefab = ACheadBallPrefab;
            ai.energyBallPrefab = ACenergyBallPrefab;
            createdObjects.Add(alienController);
            return ai;
        }

        public GNPC SpawnBarnacle(Vector3 position, Quaternion rotation, BarnacleType type)
        {
            if (BarnaclePrefab == null)
            {
                Debug.LogError("Barnacle prefab is null. Cannot spawn Barnacle.");
                return null;
            }
            GameObject barnacle = Instantiate(BarnaclePrefab, position, rotation);
            if (barnacle == null)
            {
                Debug.LogError("Failed to instantiate Barnacle.");
                return null;
            }
            Barnacle barnacleAI = barnacle.AddComponent<Barnacle>();
            barnacleAI.BarnacleType = type;

            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.Barnacle,
                position,
                3f,
                int.MaxValue,
                false,
                barnacle.transform
            );

            IgnoreObject(barnacle.GetComponent<Collider>());
            IgnoreAllPlayerColliders(
                GTPlayer.Instance.gameObject,
                barnacle.GetComponent<Collider>()
            );
            IgnoreAllPlayerColliders(
                GameObject.Find("Local Gorilla Player"),
                barnacle.GetComponent<Collider>()
            );
            IgnoreAllPlayerColliders(
                GorillaTagger.Instance.bodyCollider.gameObject,
                barnacle.GetComponent<Collider>()
            );
            IgnoreObject(barnacle.GetComponent<Collider>(), null, barnacle.transform);

            barnacleAI.alertSounds =
                BarnaclealertSounds != null
                    ? (AudioClip[])BarnaclealertSounds.Clone()
                    : new AudioClip[0];
            barnacleAI.chewSounds =
                BarnaclechewSounds != null
                    ? (AudioClip[])BarnaclechewSounds.Clone()
                    : new AudioClip[0];
            barnacleAI.idleSounds =
                BarnacleidleSounds != null
                    ? (AudioClip[])BarnacleidleSounds.Clone()
                    : new AudioClip[0];
            barnacleAI.deathSounds =
                BarnacledeathSounds != null
                    ? (AudioClip[])BarnacledeathSounds.Clone()
                    : new AudioClip[0];

            barnacle.layer = 18;

            if (barnacleAI.audioSource == null)
                barnacleAI.audioSource = barnacle.AddComponent<AudioSource>();
            Debug.Log($"Spawned Barnacle: {barnacle.name} at {position}");

            createdObjects.Add(barnacle);
            return barnacleAI;
        }

        public GNPC SpawnBarneyCalhoun(Vector3 position, Quaternion rotation)
        {
            if (BarneyCalhounPrefab == null)
            {
                Debug.LogError("Barney Calhoun prefab is null. Cannot spawn Barney Calhoun.");
                return null;
            }
            GameObject barney = Instantiate(BarneyCalhounPrefab, position, rotation);
            if (barney == null)
            {
                Debug.LogError("Failed to instantiate Barney Calhoun.");
                return null;
            }
            BarneyCalhoun ai = barney.AddComponent<BarneyCalhoun>();
            ai.greetingSounds =
                BC_greetingSounds != null
                    ? (AudioClip[])BC_greetingSounds.Clone()
                    : new AudioClip[0];
            ai.idleTalkSounds =
                BC_idleTalkSounds != null
                    ? (AudioClip[])BC_idleTalkSounds.Clone()
                    : new AudioClip[0];
            ai.followSounds =
                BC_followSounds != null ? (AudioClip[])BC_followSounds.Clone() : new AudioClip[0];
            ai.attackSounds =
                BC_attackSounds != null ? (AudioClip[])BC_attackSounds.Clone() : new AudioClip[0];
            ai.painSounds =
                BC_painSounds != null ? (AudioClip[])BC_painSounds.Clone() : new AudioClip[0];
            ai.deathSounds =
                BC_deathSounds != null ? (AudioClip[])BC_deathSounds.Clone() : new AudioClip[0];
            ai.shootSounds =
                BC_shootSounds != null ? (AudioClip[])BC_shootSounds.Clone() : new AudioClip[0];
            ai.angrySounds =
                BC_angrySounds != null ? (AudioClip[])BC_angrySounds.Clone() : new AudioClip[0];

            createdObjects.Add(barney);
            return ai;
        }

        public GNPC SpawnGonarch(Vector3 position, Quaternion rotation)
        {
            if (GonarchPrefab == null)
            {
                Debug.LogError("Gonarch prefab is null. Cannot spawn Gonarch.");
                return null;
            }
            GameObject gonarch = Instantiate(GonarchPrefab, position, rotation);
            if (gonarch == null)
            {
                Debug.LogError("Failed to instantiate Gonarch.");
                return null;
            }
            Gonarch ai = gonarch.AddComponent<Gonarch>();
            ai.footstepSounds =
                GonarchfootstepSounds != null
                    ? (AudioClip[])GonarchfootstepSounds.Clone()
                    : new AudioClip[0];
            ai.sackSounds =
                GonarchsackSounds != null
                    ? (AudioClip[])GonarchsackSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                GonarchdeathSounds != null
                    ? (AudioClip[])GonarchdeathSounds.Clone()
                    : new AudioClip[0];
            ai.attackSounds =
                GonarchattackSounds != null
                    ? (AudioClip[])GonarchattackSounds.Clone()
                    : new AudioClip[0];
            ai.attackHitSounds =
                GonarchattackHitSounds != null
                    ? (AudioClip[])GonarchattackHitSounds.Clone()
                    : new AudioClip[0];
            ai.birthSounds =
                GonarchbirthSounds != null
                    ? (AudioClip[])GonarchbirthSounds.Clone()
                    : new AudioClip[0];
            ai.alertSounds =
                GonarchalertSounds != null
                    ? (AudioClip[])GonarchalertSounds.Clone()
                    : new AudioClip[0];
            ai.painSounds =
                GonarchpainSounds != null
                    ? (AudioClip[])GonarchpainSounds.Clone()
                    : new AudioClip[0];
            ai.GonarchLairSounds =
                GonarchLairSounds != null
                    ? (AudioClip[])GonarchLairSounds.Clone()
                    : new AudioClip[0];
            ai.FootstepPrefab = GonarchFootParticlePrefab;
            Debug.Log($"Spawned Gonarch: {gonarch.name} at {position}");
            createdObjects.Add(gonarch);
            return ai;
        }

        public GNPC SpawnTurret(Vector3 position, Quaternion rotation)
        {
            if (TurretPrefab == null)
            {
                Debug.LogError("Turret prefab is null. Cannot spawn Turret.");
                return null;
            }

            GameObject turret = Instantiate(TurretPrefab, position, rotation);
            if (turret == null)
            {
                Debug.LogError("Failed to instantiate Turret.");
                return null;
            }

            Turret ai = turret.AddComponent<Turret>();
            ai.fireSounds =
                TurretfireSounds != null ? (AudioClip[])TurretfireSounds.Clone() : new AudioClip[0];
            ai.pingSounds =
                TurretpingSounds != null ? (AudioClip[])TurretpingSounds.Clone() : new AudioClip[0];
            ai.activeSounds =
                TurretactiveSounds != null
                    ? (AudioClip[])TurretactiveSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                TurretdeathSounds != null
                    ? (AudioClip[])TurretdeathSounds.Clone()
                    : new AudioClip[0];
            ai.deploySounds =
                TurretdeploySounds != null
                    ? (AudioClip[])TurretdeploySounds.Clone()
                    : new AudioClip[0];
            ai.spinUpSounds =
                TurretspinUpSounds != null
                    ? (AudioClip[])TurretspinUpSounds.Clone()
                    : new AudioClip[0];
            ai.spinDownSounds =
                TurretspinDownSounds != null
                    ? (AudioClip[])TurretspinDownSounds.Clone()
                    : new AudioClip[0];
            ai.searchSounds =
                TurretsearchSounds != null
                    ? (AudioClip[])TurretsearchSounds.Clone()
                    : new AudioClip[0];
            ai.alertSounds =
                TurretalertSounds != null
                    ? (AudioClip[])TurretalertSounds.Clone()
                    : new AudioClip[0];

            if (Vector3.Dot(transform.up, Vector3.down) > 0.5f)
            {
                ai.ceilingMounted = true;
            }
            else
            {
                ai.ceilingMounted = false;
            }

            createdObjects.Add(turret);
            return ai;
        }

        public GNPC SpawnAntlion(Vector3 position, Quaternion rotation)
        {
            if (AntlionPrefab == null)
            {
                Debug.LogError("Antlion prefab is null. Cannot spawn Antlion.");
                return null;
            }
            GameObject antlion = Instantiate(AntlionPrefab, position, rotation);
            if (antlion == null)
            {
                Debug.LogError("Failed to instantiate Antlion.");
                return null;
            }
            Antlion ai = antlion.AddComponent<Antlion>();
            ai.idleSounds =
                AntlionidleSounds != null
                    ? (AudioClip[])AntlionidleSounds.Clone()
                    : new AudioClip[0];
            ai.attackSounds =
                AntlionattackSounds != null
                    ? (AudioClip[])AntlionattackSounds.Clone()
                    : new AudioClip[0];
            ai.chargeSounds =
                AntlionchargeSounds != null
                    ? (AudioClip[])AntlionchargeSounds.Clone()
                    : new AudioClip[0];
            ai.emergeSounds =
                AntlionemergeSounds != null
                    ? (AudioClip[])AntlionemergeSounds.Clone()
                    : new AudioClip[0];
            ai.burrowSounds =
                AntlionburrowSounds != null
                    ? (AudioClip[])AntlionburrowSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                AntliondeathSounds != null
                    ? (AudioClip[])AntliondeathSounds.Clone()
                    : new AudioClip[0];
            ai.footstepSounds =
                AntlionfootstepSounds != null
                    ? (AudioClip[])AntlionfootstepSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(antlion);
            return ai;
        }

        public GNPC SpawnAntlionGuard(Vector3 position, Quaternion rotation)
        {
            if (AntlionGuardPrefab == null)
            {
                Debug.LogError("Antlion Guard prefab is null. Cannot spawn Antlion Guard.");
                return null;
            }
            GameObject antlionGuard = Instantiate(AntlionGuardPrefab, position, rotation);
            if (antlionGuard == null)
            {
                Debug.LogError("Failed to instantiate Antlion Guard.");
                return null;
            }
            AntlionGuard ai = antlionGuard.AddComponent<AntlionGuard>();
            ai.idleSounds =
                AntlionGuardidleSounds != null
                    ? (AudioClip[])AntlionGuardidleSounds.Clone()
                    : new AudioClip[0];
            ai.roarSounds =
                AntlionGuardroarSounds != null
                    ? (AudioClip[])AntlionGuardroarSounds.Clone()
                    : new AudioClip[0];
            ai.chargeSounds =
                AntlionGuardchargeSounds != null
                    ? (AudioClip[])AntlionGuardchargeSounds.Clone()
                    : new AudioClip[0];
            ai.slamSounds =
                AntlionGuardslamSounds != null
                    ? (AudioClip[])AntlionGuardslamSounds.Clone()
                    : new AudioClip[0];
            ai.footstepSounds =
                AntlionGuardfootstepSounds != null
                    ? (AudioClip[])AntlionGuardfootstepSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                AntlionGuarddeathSounds != null
                    ? (AudioClip[])AntlionGuarddeathSounds.Clone()
                    : new AudioClip[0];

            createdObjects.Add(antlionGuard);
            return ai;
        }

        public GNPC SpawnCityScanner(Vector3 position, Quaternion rotation)
        {
            if (CityScannerPrefab == null)
            {
                Debug.LogError("CityScanner prefab is null. Cannot spawn City Scanner.");
                return null;
            }
            GameObject cityScanner = Instantiate(CityScannerPrefab, position, rotation);
            if (cityScanner == null)
            {
                Debug.LogError("Failed to instantiate City Scanner.");
                return null;
            }
            CityScanner ai = cityScanner.AddComponent<CityScanner>();
            ai.alertSounds =
                CityScanneralertSounds != null
                    ? (AudioClip[])CityScanneralertSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                CityScannerdeathSounds != null
                    ? (AudioClip[])CityScannerdeathSounds.Clone()
                    : new AudioClip[0];
            ai.idleSounds =
                CityScanneridleSounds != null
                    ? (AudioClip[])CityScanneridleSounds.Clone()
                    : new AudioClip[0];
            ai.flashSounds =
                CityScannerflashSounds != null
                    ? (AudioClip[])CityScannerflashSounds.Clone()
                    : new AudioClip[0];

            createdObjects.Add(cityScanner);
            return ai;
        }

        public GNPC SpawnAlienGrunt(Vector3 position, Quaternion rotation)
        {
            if (AlienGruntPrefab == null)
            {
                Debug.LogError("Alien Grunt prefab is null. Cannot spawn Alien Grunt.");
                return null;
            }

            GameObject alienGrunt = Instantiate(AlienGruntPrefab, position, rotation);
            if (alienGrunt == null)
            {
                Debug.LogError("Failed to instantiate Alien Grunt.");
                return null;
            }

            AlienGrunt ai = alienGrunt.AddComponent<AlienGrunt>();

            // Assign all sound arrays, cloning to avoid reference issues
            ai.idleSounds =
                AlienGruntidleSounds != null
                    ? (AudioClip[])AlienGruntidleSounds.Clone()
                    : new AudioClip[0];
            ai.alertSounds =
                AlienGruntalertSounds != null
                    ? (AudioClip[])AlienGruntalertSounds.Clone()
                    : new AudioClip[0];
            ai.attackSounds =
                AlienGruntattackSounds != null
                    ? (AudioClip[])AlienGruntattackSounds.Clone()
                    : new AudioClip[0];
            ai.painSounds =
                AlienGruntpainSounds != null
                    ? (AudioClip[])AlienGruntpainSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                AlienGruntdeathSounds != null
                    ? (AudioClip[])AlienGruntdeathSounds.Clone()
                    : new AudioClip[0];
            ai.attackHitSounds =
                AlienGruntattackHitSounds != null
                    ? (AudioClip[])AlienGruntattackHitSounds.Clone()
                    : new AudioClip[0];
            ai.attackMissSounds =
                AlienGruntattackMissSounds != null
                    ? (AudioClip[])AlienGruntattackMissSounds.Clone()
                    : new AudioClip[0];
            ai.hornetFireSounds =
                AlienGrunthornetFireSounds != null
                    ? (AudioClip[])AlienGrunthornetFireSounds.Clone()
                    : new AudioClip[0];
            ai.footstepSounds =
                AlienGruntfootstepSounds != null
                    ? (AudioClip[])AlienGruntfootstepSounds.Clone()
                    : new AudioClip[0];

            // Add to created objects for tracking
            createdObjects.Add(alienGrunt);
            return ai;
        }

        public GNPC SpawnHornet(Vector3 position, Quaternion rotation)
        {
            if (HornetPrefab == null)
            {
                Debug.LogError("Hornet prefab is null. Cannot spawn Hornet.");
                return null;
            }
            GameObject hornet = Instantiate(HornetPrefab, position, rotation);
            if (hornet == null)
            {
                Debug.LogError("Failed to instantiate Hornet.");
                return null;
            }
            Hornet ai = hornet.AddComponent<Hornet>();
            createdObjects.Add(hornet);
            return ai;
        }

        public GNPC SpawnManHack(Vector3 position, Quaternion rotation)
        {
            if (ManHackPrefab == null)
            {
                Debug.LogError("ManHack prefab is null. Cannot spawn ManHack.");
                return null;
            }
            GameObject manHack = Instantiate(ManHackPrefab, position, rotation);
            if (manHack == null)
            {
                Debug.LogError("Failed to instantiate ManHack.");
                return null;
            }
            ManHack ai = manHack.AddComponent<ManHack>();
            ai.alertSounds =
                ManHackalertSounds != null
                    ? (AudioClip[])ManHackalertSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                ManHackdeathSounds != null
                    ? (AudioClip[])ManHackdeathSounds.Clone()
                    : new AudioClip[0];
            ai.idleSounds =
                ManHackidleSounds != null
                    ? (AudioClip[])ManHackidleSounds.Clone()
                    : new AudioClip[0];
            ai.attackSounds =
                ManHackattackSounds != null
                    ? (AudioClip[])ManHackattackSounds.Clone()
                    : new AudioClip[0];

            createdObjects.Add(manHack);
            return ai;
        }

        public GNPC SpawnSnark(Vector3 position, Quaternion rotation, Transform owner)
        {
            if (SnarkPrefab == null)
            {
                Debug.LogError("Snark prefab is null. Cannot spawn Snark.");
                return null;
            }
            GameObject snark = Instantiate(SnarkPrefab, position, rotation);
            if (snark == null)
            {
                Debug.LogError("Failed to instantiate Snark.");
                return null;
            }
            Snark ai = snark.AddComponent<Snark>();
            ai.huntSounds =
                SnarkhuntSounds != null ? (AudioClip[])SnarkhuntSounds.Clone() : new AudioClip[0];
            ai.bounceSounds =
                SnarkbounceSounds != null
                    ? (AudioClip[])SnarkbounceSounds.Clone()
                    : new AudioClip[0];
            ai.deploySound = SnarkdeploySound;
            ai.deathSound = SnarkdeathSound;
            ai.explosionSound = SnarkexplosionSound;
            ai.SetOwner(owner);
            createdObjects.Add(snark);
            return ai;
        }

        public GNPC SpawnSnarkNest(Vector3 position, Quaternion rotation)
        {
            if (SnarkNestPrefab == null)
            {
                Debug.LogError("Snark Nest prefab is null. Cannot spawn Snark Nest.");
                return null;
            }
            GameObject snarkNest = Instantiate(SnarkNestPrefab, position, rotation);
            if (snarkNest == null)
            {
                Debug.LogError("Failed to instantiate Snark Nest.");
                return null;
            }
            SnarkNest ai = snarkNest.AddComponent<SnarkNest>();
            ai.idleSounds =
                SNidleSounds != null ? (AudioClip[])SNidleSounds.Clone() : new AudioClip[0];
            // an array, not a singular sound
            ai.deathSound =
                SNdeathSound != null ? (AudioClip[])SNdeathSound.Clone() : new AudioClip[0];

            createdObjects.Add(snarkNest);
            return ai;
        }

        public GNPC SpawnNihilanth(Vector3 position, Quaternion rotation)
        {
            if (NihilanthPrefab == null)
            {
                Debug.LogError("Nihilanth prefab is null. Cannot spawn Nihilanth.");
                return null;
            }
            GameObject nihilanth = Instantiate(NihilanthPrefab, position, rotation);
            if (nihilanth == null)
            {
                Debug.LogError("Failed to instantiate Nihilanth.");
                return null;
            }
            Nihilanth ai = nihilanth.AddComponent<Nihilanth>();
            ai.deathSounds =
                NihilanthdeathSounds != null
                    ? (AudioClip[])NihilanthdeathSounds.Clone()
                    : new AudioClip[0];
            ai.attackSounds =
                NihilanthattackSounds != null
                    ? (AudioClip[])NihilanthattackSounds.Clone()
                    : new AudioClip[0];
            ai.ballSounds =
                NihilanthballSounds != null
                    ? (AudioClip[])NihilanthballSounds.Clone()
                    : new AudioClip[0];
            ai.zapSounds =
                NihilanthzapSounds != null
                    ? (AudioClip[])NihilanthzapSounds.Clone()
                    : new AudioClip[0];
            ai.laughSounds =
                NihilanthlaughSounds != null
                    ? (AudioClip[])NihilanthlaughSounds.Clone()
                    : new AudioClip[0];
            ai.painSounds =
                NihilanthpainSounds != null
                    ? (AudioClip[])NihilanthpainSounds.Clone()
                    : new AudioClip[0];
            ai.rechargeSounds =
                NihilanthrechargeSounds != null
                    ? (AudioClip[])NihilanthrechargeSounds.Clone()
                    : new AudioClip[0];
            ai.energyBallPrefab = energyBallPrefab;

            createdObjects.Add(nihilanth);
            return ai;
        }

        public GNPC SpawnBullSquid(Vector3 position, Quaternion rotation)
        {
            if (BullsquidPrefab == null)
            {
                Debug.LogError("Bullsquid prefab is null. Cannot spawn BullSquid.");
                return null;
            }

            GameObject bullSquid = Instantiate(BullsquidPrefab, position, rotation);
            if (bullSquid == null)
            {
                Debug.LogError("Failed to instantiate BullSquid.");
                return null;
            }

            BullSquid ai = bullSquid.AddComponent<BullSquid>();

            if (ai.GetComponent<Rigidbody>() != null)
                ai.rb = ai.GetComponent<Rigidbody>();
            else
                ai.rb = bullSquid.AddComponent<Rigidbody>();

            ai.biteSound = BullSquidbiteSound;
            ai.spitSound = BullSquidspitSound;
            ai.movementSounds =
                BullSquidmovementSounds != null
                    ? (AudioClip[])BullSquidmovementSounds.Clone()
                    : new AudioClip[0];
            ai.alertSounds =
                BullSquidgrowlSounds != null
                    ? (AudioClip[])BullSquidgrowlSounds.Clone()
                    : new AudioClip[0];
            ai.attackSounds =
                BullSquidroarSounds != null
                    ? (AudioClip[])BullSquidroarSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                BullSquidDeathsounds != null
                    ? (AudioClip[])BullSquidDeathsounds.Clone()
                    : new AudioClip[0];
            ai.painSounds =
                BullSquidPainSounds != null
                    ? (AudioClip[])BullSquidPainSounds.Clone()
                    : new AudioClip[0];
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
            return ai;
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
                Debug.LogError(
                    $"Index {index} is out of range. Valid range: 0 to {allPrefabs.Count - 1}."
                );
                return null;
            }
            return allPrefabs[index].Prefab;
        }

        public void Cleanup(GameObject[] exclude = null)
        {
            if (exclude == null || exclude.Length == 0)
            {
                createdObjects.ForEach(GameObject.Destroy);
            }
            else
            {
                foreach (var obj in createdObjects)
                {
                    if (Array.IndexOf(exclude, obj) < 0)
                    {
                        GameObject.Destroy(obj);
                    }
                }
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

            // Use pooled lists to avoid allocations for large numbers of colliders
            var playerColliders = ListPool<Collider>.Get();
            var parentColliders = ListPool<Collider>.Get();

            playerObject.GetComponentsInChildren(true, playerColliders);
            if (parent != null)
                parent.GetComponentsInChildren(parentColliders);
            int parentCollidersLen = parentColliders.Count;

            // Use index-based for loops for best performance
            for (int i = 0, len = playerColliders.Count; i < len; i++)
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

            ListPool<Collider>.Release(playerColliders);
            ListPool<Collider>.Release(parentColliders);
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
                Debug.LogError("Collider is null. Cannot ignore object.");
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

        public Ragdoll SetupRagdoll(
            Transform target,
            bool autoRagdoll = false,
            string[] boneNamesIgnore = null
        )
        {
            if (target == null)
            {
                Debug.LogError("Target transform is null. Cannot setup ragdoll.");
                return null;
            }
            Ragdoll rag = target.AddComponent<Ragdoll>();
            rag.startAsRagdoll = autoRagdoll;
            rag.GenerateRagdollFromRoot(target, boneNamesIgnore);

            return rag;
        }

        public Ragdoll SetupRagdoll(
            GameObject target,
            bool autoRagdoll = false,
            string[] boneNamesIgnore = null
        )
        {
            if (target == null)
            {
                Debug.LogError("Target transform is null. Cannot setup ragdoll.");
                return null;
            }
            Ragdoll rag = target.AddComponent<Ragdoll>();
            rag.startAsRagdoll = autoRagdoll;
            rag.GenerateRagdollFromRoot(target.transform, boneNamesIgnore);

            return rag;
        }

        #endregion Functions
        #region GUI

        public bool menuEnabled = false;
        public KeyCode menuKey = KeyCode.R;
        public Texture2D[] objectIcons;

        private readonly Dictionary<string, Texture2D> iconDictionary = new Dictionary<
            string,
            Texture2D
        >(32);

        private GUIStyle headerStyle,
            categoryStyle,
            itemButtonStyle,
            utilityButtonStyle,
            infoStyle,
            tabButtonStyle,
            addonButtonStyle;

        private enum MenuTab
        {
            Spawnables,
            Addons,
            GameModes,
            Settings,
            Music
        }

        private MenuTab currentTab = MenuTab.Spawnables;

        private Vector2 addonsScrollPosition = Vector2.zero,
            spawnablesScrollPosition = Vector2.zero;

        private readonly List<AddonInfo> availableAddons = new List<AddonInfo>(16);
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

        private void MapIconsToPrefabs()
        {
            string[] objectNames =
            {
                "Template",
                "Barrel",
                "PhysGun",
                "Bomb",
                "ToolGun",
                "Headcrab",
                "Houndeye",
                "BullSquid",
                "Airboat",
                "PetRock",
                "ScoutCar",
                "Pistol",
                "RocketLauncher",
                "SCP173",
                "SCP096",
                "Magnet",
                "StasisCannon",
                "Barnacle",
            };
            int len = Math.Min(objectNames.Length, objectIcons?.Length ?? 0);
            for (int i = 0; i < len; i++)
                iconDictionary[objectNames[i]] = objectIcons[i];
        }

        public AudioClip hoverAudioClip;
        public AudioClip clickAudioClip;
        public AudioSource uiAudioSource;

        private void InitializeStyles()
        {
            if (!alreadyLoaded && !loadAddonsFailed)
                StartCoroutine(LoadAddons());

            Texture2D MakeRoundedTexture(Color col, int radius = 12)
            {
                int size = radius * 2;
                Texture2D tex = new Texture2D(size, size);
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        // Circle mask
                        float dx = x - radius + 0.5f;
                        float dy = y - radius + 0.5f;
                        tex.SetPixel(x, y, (dx * dx + dy * dy <= radius * radius) ? col : Color.clear);
                    }
                }
                tex.Apply();
                return tex;
            }
            Font customFont = AssetBundle.LoadAsset<Font>("DINMittelschriftStd.ttf");
            uiAudioSource = gameObject.AddComponent<AudioSource>();
            hoverAudioClip = AssetBundle.LoadAsset<AudioClip>("ui_hover");
            clickAudioClip = AssetBundle.LoadAsset<AudioClip>("ui_click");

            // Header style
            headerStyle = new GUIStyle
            {
                font = customFont,
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal =
    {
        textColor = Color.white,
        background = MakeRoundedTexture(Color.grey * 0.15f, 12)
    },
                margin = new RectOffset(0, 0, 10, 15),
                padding = new RectOffset(8, 8, 4, 4)
            };

            // Category style
            categoryStyle = new GUIStyle
            {
                font = customFont,
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal =
    {
        textColor = Color.white,
    },
                margin = new RectOffset(5, 0, 5, 10),
                padding = new RectOffset(6, 6, 4, 4)
            };

            // Item button style
            itemButtonStyle = new GUIStyle(GUI.skin.button)
            {
                font = customFont,
                fontSize = 12,
                alignment = TextAnchor.LowerCenter,
                imagePosition = ImagePosition.ImageAbove,
                fixedWidth = 100,
                fixedHeight = 100,
                margin = new RectOffset(5, 5, 5, 5),
                padding = new RectOffset(5, 5, 5, 25),
                normal = { textColor = Color.white, background = MakeRoundedTexture(Color.grey * 0.25f, 16) },
                hover = { background = MakeRoundedTexture(Color.grey * 0.35f, 16) },
                active = { background = MakeRoundedTexture(Color.grey * 0.40f, 16) }
            };

            // Utility button style
            utilityButtonStyle = new GUIStyle(GUI.skin.button)
            {
                font = customFont,
                fontSize = 14,
                alignment = TextAnchor.MiddleCenter,
                fixedHeight = 30,
                margin = new RectOffset(5, 5, 5, 5),
                normal = { textColor = Color.white, background = MakeRoundedTexture(Color.grey * 0.22f, 12) },
                hover = { background = MakeRoundedTexture(Color.grey * 0.30f, 12) },
                active = { background = MakeRoundedTexture(Color.grey * 0.33f, 12) },
                padding = new RectOffset(4, 4, 2, 2)
            };

            // Info style
            infoStyle = new GUIStyle(GUI.skin.box)
            {
                font = customFont,
                fontSize = 12,
                alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(6, 6, 6, 6),
                richText = true,
                normal = { textColor = Color.white, background = MakeRoundedTexture(Color.grey * 0.18f, 12) }
            };

            // Tab button style
            tabButtonStyle = new GUIStyle(GUI.skin.button)
            {
                font = customFont,
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                fixedHeight = 30,
                margin = new RectOffset(2, 2, 0, 5),
                padding = new RectOffset(10, 10, 5, 5),
                normal = { textColor = Color.white, background = MakeRoundedTexture(Color.grey * 0.24f, 12) },
                hover = { background = MakeRoundedTexture(Color.grey * 0.32f, 12) },
                active = { background = MakeRoundedTexture(Color.grey * 0.36f, 12) }
            };

            // Addon button style
            addonButtonStyle = new GUIStyle(itemButtonStyle)
            {
                font = customFont,
                fontSize = 14,
                alignment = TextAnchor.LowerCenter,
                fixedWidth = 150,
                fixedHeight = 150,
                normal = { textColor = Color.white, background = MakeRoundedTexture(Color.grey * 0.25f, 16) },
                hover = { background = MakeRoundedTexture(Color.grey * 0.35f, 16) },
                active = { background = MakeRoundedTexture(Color.grey * 0.40f, 16) }
            };
        }

        private void LoadSampleAddons()
        {
            try
            {
                StartCoroutine(LoadAddons());
            }
            catch (Exception ex)
            {
                Debug.LogError($"Failed to load addons: {ex.Message}");
            }
        }

        private IEnumerator LoadAddons()
        {
            if (alreadyLoaded || loadAddonsFailed)
                yield break;

            Debug.Log("[GPhys][LoadAddons] Starting addon loading process.");
            using (UnityWebRequest www = UnityWebRequest.Get(jsonUrl))
            {
                yield return www.SendWebRequest();
                Debug.Log($"[GPhys][LoadAddons] Web request completed. Result: {www.result}");

                if (www.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"[GPhys][LoadAddons] Failed to load addons: {www.error}");
                    loadAddonsFailed = true;
                    yield break;
                }

                string raw = www.downloadHandler.text;
                if (string.IsNullOrWhiteSpace(raw) || raw.Trim() == "[]")
                {
                    Debug.LogError(
                        "[GPhys][LoadAddons] Failed to load addons: Received no data in response"
                    );
                    loadAddonsFailed = true;
                    yield break;
                }

                try
                {
                    AddonInfo[] addonsArray = JsonConvert.DeserializeObject<AddonInfo[]>(raw);

                    if (addonsArray == null || addonsArray.Length == 0)
                    {
                        Debug.LogError("[GPhys][LoadAddons] Parsed addon array is null or empty.");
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

                    Debug.Log("[GPhys][LoadAddons] Addon loading process completed successfully.");

                    ReinstallAllAddons();
                    alreadyLoaded = true;
                }
                catch (Exception e)
                {
                    Debug.LogError(
                        $"[GPhys][LoadAddons] Exception while parsing addons: {e.Message}\n{e.StackTrace}"
                    );
                    loadAddonsFailed = true;
                }
            }
        }

        private string ExtractDllFileName(string downloadPath)
        {
            string path = downloadPath.Replace('/', Path.DirectorySeparatorChar);
            int dllIndex = path.LastIndexOf(".dll", StringComparison.OrdinalIgnoreCase);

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
                            Debug.LogError(
                                $"[GPhys][ReinstallAllAddons] Failed to download addon: {req.error}"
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
                            Debug.Log(
                                $"[GPhys][ReinstallAllAddons] Reinstalled addon: {addon.name}"
                            );
                        }
                        catch (IOException ioEx)
                        {
                            Debug.LogError(
                                $"[GPhys][ReinstallAllAddons] File replace/move failed for {addon.name}: {ioEx.Message}"
                            );
                            if (File.Exists(tempPath))
                                File.Delete(tempPath);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError(
                        $"[GPhys][ReinstallAllAddons] Exception for {addon.name}: {ex.Message}"
                    );
                }
            }

            PluginLoader.LoadPluginsFromDirectory(pluginsPath, this);
        }

        private bool focusInputField = false;

        public void OnGUI()
        {
            if (commandLineOpen)
                DrawCommandLine();

            if (!menuEnabled)
                return;

            if (
                infoStyle == null
                || headerStyle == null
                || categoryStyle == null
                || itemButtonStyle == null
                || utilityButtonStyle == null
                || tabButtonStyle == null
            )
                InitializeStyles();

            // Draw main menu frame
            GUI.Box(
                new Rect(0, 0, Screen.width, Screen.height),
                "",
                new GUIStyle { normal = { background = MakeTexture(new Color(0, 0, 0, 0.8f)) } }
            );
            GUI.Box(
                new Rect(20, 20, Screen.width - 40, Screen.height - 40),
                "",
                new GUIStyle(GUI.skin.box)
            );
            GUI.Label(new Rect(20, 30, Screen.width - 40, 30), "GPhys - PC Menu", headerStyle);

            DrawTabButtons();

            // Draw content area
            GUI.Box(
                new Rect(40, 70, Screen.width - 80, Screen.height - 180),
                "",
                new GUIStyle(GUI.skin.box)
            );
            switch (currentTab)
            {
                case MenuTab.Spawnables:
                    GUI.Label(new Rect(50, 75, 200, 25), "Spawnables", categoryStyle);
                    DrawSpawnablesContent();
                    break;

                case MenuTab.Addons:
                    GUI.Label(new Rect(50, 75, 200, 25), "Addons", categoryStyle);
                    DrawAddonsContent();
                    break;

                case MenuTab.GameModes:
                    GUI.Label(new Rect(50, 75, 200, 25), "GameModes", categoryStyle);
                    DrawGameModesContent();
                    break;

                case MenuTab.Settings:
                    GUI.Label(new Rect(50, 75, 200, 25), "Settings", categoryStyle);
                    DrawSettingsContent();
                    break;

                case MenuTab.Music:
                    GUI.Label(new Rect(50, 75, 200, 25), "Music", categoryStyle);
                    DrawMusicContent();
                    break;
            }

            // Draw utility buttons section
            GUI.Box(
                new Rect(40, Screen.height - 100, Screen.width - 80, 60),
                "",
                new GUIStyle(GUI.skin.box)
            );
            GUI.Label(new Rect(50, Screen.height - 95, 200, 25), "Utilities", categoryStyle);
            DrawUtilityButtons();

            // Draw custom plugin UIs
            for (int i = 0, count = customPlugins.Count; i < count; i++)
                customPlugins[i].OnGUI();
        }

        static int selectedSong = 0;

        public void DrawMusicContent()
        {
            // UI layout parameters
            int centerWidth = 400, centerHeight = 200;
            int listWidth = 320, listHeight = Screen.height - 180;
            int buttonHeight = 36, margin = 8;
            int centerX = (Screen.width - centerWidth - listWidth - margin) / 2;
            int centerY = 120;
            int listX = centerX + centerWidth + margin;
            int listY = centerY;
            if (selectedSong < 0 || selectedSong >= MusicClips.Length) selectedSong = 0;

            // Centered music player UI
            GUI.Box(new Rect(centerX, centerY, centerWidth, centerHeight), "", new GUIStyle(GUI.skin.box));
            string songName = MusicClips.Length > 0 && MusicClips[selectedSong] != null ? MusicClips[selectedSong].name : "No Song Selected";
            GUI.Label(new Rect(centerX + 20, centerY + 30, centerWidth - 40, 40), $"Now Playing:\n<b>{songName}</b>", new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, richText = true });

            if (GUI.Button(new Rect(centerX + 120, centerY + centerHeight - 60, 160, 40), "Play"))
            {
                if (MusicClips.Length > 0 && MusicClips[selectedSong] != null)
                {
                    Music2D.clip = MusicClips[selectedSong];
                    Music2D.Play();
                }
            }
            if (GUI.Button(new Rect(centerX + 120, centerY + centerHeight - 20, 160, 30), "Stop"))
            {
                Music2D.Stop();
            }

            // Song list (right side)
            GUI.Box(new Rect(listX, listY, listWidth, listHeight), "Songs", new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.UpperCenter });
            Vector2 scrollPos = Vector2.zero;
            int contentHeight = MusicClips.Length * (buttonHeight + margin);
            scrollPos = GUI.BeginScrollView(new Rect(listX + 8, listY + 32, listWidth - 16, listHeight - 40), scrollPos, new Rect(0, 0, listWidth - 32, contentHeight));
            int y = 0;
            for (int i = 0; i < MusicClips.Length; i++)
            {
                string clipName = MusicClips[i] != null ? MusicClips[i].name : "Unknown";
                bool isSelected = (i == selectedSong);
                GUIStyle style = new GUIStyle(GUI.skin.button) { fontSize = 14, alignment = TextAnchor.MiddleLeft };
                if (isSelected) style.normal.textColor = Color.green;
                if (GUI.Button(new Rect(0, y, listWidth - 32, buttonHeight), clipName, style))
                {
                    selectedSong = i;
                }
                y += buttonHeight + margin;
            }
            GUI.EndScrollView();
        }

        private Dictionary<string, Type> enumMappings = new Dictionary<string, Type>()
{
    { "HealthDisplayType", typeof(HealthType) },
    { "RocketLauncherDirType", typeof(RocketDirType) }
};

        public void DrawSettingsContent()
        {
            if (configParser == null)
            {
                string configPath = Path.Combine(Paths.ConfigPath, "Steve.GPhys.cfg");
                configParser = new GPhys.Types.CFGParser(configPath);
            }

            int sectionY = 0;
            int sectionHeight = 40;
            int sliderWidth = 300;
            int labelWidth = 180;
            int sliderHeight = 30;
            int margin = 20;

            // Calculate content height
            int configContentHeight = 0;
            foreach (var sectionName in configParser.GetSections())
            {
                configContentHeight += sectionHeight + margin; // section header
                configContentHeight += configParser.GetKeys(sectionName).Count() * (sliderHeight + margin + 16); // extra space for comment
                configContentHeight += 10;
            }
            configContentHeight += 40; // Save button

            int audioSectionCount = 4;
            int audioContentHeight = audioSectionCount * (sliderHeight + margin) + sectionHeight + 10;
            int totalContentHeight = audioContentHeight + configContentHeight + 40;

            Rect viewRect = new Rect(50, 110, Screen.width - 100, Screen.height - 200);
            Rect contentRect = new Rect(0, 0, Screen.width - 120, totalContentHeight);

            addonsScrollPosition = GUI.BeginScrollView(viewRect, addonsScrollPosition, contentRect);

            // --- Audio Section Header ---
            GUI.Label(
                new Rect(0, sectionY, Screen.width - 120, sectionHeight),
                "<b>Audio Settings</b>",
                new GUIStyle(GUI.skin.label)
                {
                    fontSize = 18,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft,
                    richText = true,
                    normal = { textColor = Color.white },
                }
            );
            sectionY += sectionHeight + 10;

            void DrawSlider(string label, float value, Action<float> setter, string tooltip = null)
            {
                int x = 40;
                int y = sectionY;
                GUI.Label(
                    new Rect(x, y, labelWidth, sliderHeight),
                    new GUIContent(label, tooltip ?? ""),
                    new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 14,
                        alignment = TextAnchor.MiddleLeft,
                        normal = { textColor = Color.white },
                    }
                );
                float newValue = GUI.HorizontalSlider(
                    new Rect(x + labelWidth + 10, y + 7, sliderWidth, 16),
                    value,
                    0f,
                    1f
                );
                setter(newValue);
                sectionY += sliderHeight + margin;
            }

            DrawSlider("Master Volume", GetMasterVolume(), SetMasterVolume, "Controls all audio output.");
            DrawSlider("SFX Volume", GetVolume("SoundVolume"), v => SetVolume("SoundVolume", v), "Controls sound effects volume.");
            DrawSlider("Music Volume", GetVolume("MusicVolume"), v => SetVolume("MusicVolume", v), "Controls music volume.");
            DrawSlider("HEV Suit Volume", GetVolume("HEVVolume"), v => SetVolume("HEVVolume", v), "Controls H.E.V. suit voice volume.");

            // save the volumes
            SaveAudioSettings();

            // --- Config Section(s) ---
            foreach (var sectionName in configParser.GetSections().ToList())
            {
                GUI.Label(
                    new Rect(0, sectionY, Screen.width - 120, sectionHeight),
                    $"<b>{sectionName}</b>",
                    new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 18,
                        fontStyle = FontStyle.Bold,
                        alignment = TextAnchor.MiddleLeft,
                        richText = true,
                        normal = { textColor = Color.white },
                    }
                );
                sectionY += sectionHeight + 10;

                var lines = configParser.GetLines(sectionName);

                foreach (var line in lines)
                {
                    // Draw pre-comments
                    foreach (var preComment in line.PreComments)
                    {
                        if (!string.IsNullOrEmpty(preComment))
                        {
                            GUI.Label(
                                new Rect(40, sectionY, labelWidth + sliderWidth, 16),
                                preComment.TrimStart('#', ' '),
                                new GUIStyle(GUI.skin.label)
                                {
                                    fontSize = 12,
                                    fontStyle = FontStyle.Italic,
                                    normal = { textColor = Color.gray },
                                }
                            );
                            sectionY += 16;
                        }
                    }

                    // Draw based on type
                    Type enumType = null;
                    if (enumMappings.TryGetValue(sectionName + "." + line.Key, out enumType))
                    {
                        Array enumValues = Enum.GetValues(enumType);
                        int selectedIndex = Array.IndexOf(enumValues, Enum.Parse(enumType, line.Value));

                        string[] options = enumValues.Cast<Enum>().Select(e => e.ToString()).ToArray();
                        selectedIndex = GUI.SelectionGrid(
                            new Rect(40, sectionY, labelWidth + sliderWidth, sliderHeight),
                            selectedIndex,
                            options,
                            options.Length
                        );

                        Enum newEnumValue = (Enum)enumValues.GetValue(selectedIndex);
                        line.Value = newEnumValue.ToString();
                    }
                    else if (bool.TryParse(line.Value, out bool boolVal))
                    {
                        bool newVal = GUI.Toggle(
                            new Rect(40, sectionY, labelWidth + sliderWidth, sliderHeight),
                            boolVal,
                            line.Key
                        );
                        line.Value = newVal.ToString();
                    }
                    else if (float.TryParse(line.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float floatVal))
                    {
                        GUI.Label(
                            new Rect(40, sectionY, labelWidth, sliderHeight),
                            line.Key,
                            new GUIStyle(GUI.skin.label)
                            {
                                fontSize = 14,
                                alignment = TextAnchor.MiddleLeft,
                                normal = { textColor = Color.white },
                            }
                        );

                        float newVal = GUI.HorizontalSlider(
                            new Rect(40 + labelWidth + 10, sectionY + 7, sliderWidth, 16),
                            floatVal,
                            0f,
                            1f
                        );
                        line.Value = newVal.ToString(CultureInfo.InvariantCulture);
                    }
                    else
                    {
                        GUI.Label(
                            new Rect(40, sectionY, labelWidth, sliderHeight),
                            line.Key,
                            new GUIStyle(GUI.skin.label)
                            {
                                fontSize = 14,
                                alignment = TextAnchor.MiddleLeft,
                                normal = { textColor = Color.white },
                            }
                        );

                        string newVal = GUI.TextField(
                            new Rect(40 + labelWidth + 10, sectionY, sliderWidth, sliderHeight),
                            line.Value
                        );
                        line.Value = newVal;
                    }

                    // Draw inline comment
                    if (!string.IsNullOrEmpty(line.InlineComment))
                    {
                        GUI.Label(
                            new Rect(40, sectionY + sliderHeight, labelWidth + sliderWidth, 16),
                            line.InlineComment.TrimStart('#', ' '),
                            new GUIStyle(GUI.skin.label)
                            {
                                fontSize = 12,
                                fontStyle = FontStyle.Italic,
                                normal = { textColor = Color.gray },
                            }
                        );
                    }

                    sectionY += sliderHeight + margin + 16; // space for comment
                }

                sectionY += 10;
            }

            // Save button
            if (GUI.Button(new Rect(40, sectionY, 150, 30), "Save Settings"))
            {
                configParser.Save();
            }

            GUI.EndScrollView();
        }

        public void SaveAudioSettings()
        {
            var audioConfig = EmbeddableCF.Load();

            audioConfig.MasterVolume = GetMasterVolume();
            audioConfig.SoundVolume = GetVolume("SoundVolume");
            audioConfig.MusicVolume = GetVolume("MusicVolume");
            audioConfig.HEVVolume = GetVolume("HEVVolume");

            EmbeddableCF.Save(audioConfig);
        }

        public void DrawSettingsContent2()
        {
            int sectionY = 0;
            int sectionHeight = 40;
            int sliderWidth = 300;
            int labelWidth = 180;
            int sliderHeight = 30;
            int margin = 20;

            // Calculate content height dynamically based on config
            int contentHeight = 0;
            foreach (var section in configParser.GetSections())
            {
                contentHeight += sectionHeight + margin; // section header
                contentHeight += configParser.GetKeys(section).Count() * (sliderHeight + margin);
            }
            contentHeight += 40;

            Rect viewRect = new Rect(50, 110, Screen.width - 100, Screen.height - 200);
            Rect contentRect = new Rect(0, 0, Screen.width - 120, contentHeight);

            addonsScrollPosition = GUI.BeginScrollView(viewRect, addonsScrollPosition, contentRect);

            foreach (var section in configParser.GetSections())
            {
                // Draw section header
                GUI.Label(
                    new Rect(0, sectionY, Screen.width - 120, sectionHeight),
                    $"<b>{section}</b>",
                    new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 18,
                        fontStyle = FontStyle.Bold,
                        alignment = TextAnchor.MiddleLeft,
                        richText = true,
                        normal = { textColor = Color.white },
                    }
                );
                sectionY += sectionHeight + 10;

                foreach (var key in configParser.GetKeys(section))
                {
                    string value = configParser.GetValue(section, key);

                    // Determine type automatically
                    if (bool.TryParse(value, out bool boolVal))
                    {
                        bool newVal = GUI.Toggle(
                            new Rect(40, sectionY, labelWidth + sliderWidth, sliderHeight),
                            boolVal,
                            key
                        );
                        configParser.SetValue(section, key, newVal.ToString());
                    }
                    else if (float.TryParse(value, out float floatVal))
                    {
                        GUI.Label(
                            new Rect(40, sectionY, labelWidth, sliderHeight),
                            key,
                            new GUIStyle(GUI.skin.label)
                            {
                                fontSize = 14,
                                alignment = TextAnchor.MiddleLeft,
                                normal = { textColor = Color.white },
                            }
                        );

                        float newVal = GUI.HorizontalSlider(
                            new Rect(40 + labelWidth + 10, sectionY + 7, sliderWidth, 16),
                            floatVal,
                            0f,
                            1f
                        );
                        configParser.SetValue(section, key, newVal.ToString());
                    }
                    else
                    {
                        // treat as string
                        GUI.Label(
                            new Rect(40, sectionY, labelWidth, sliderHeight),
                            key,
                            new GUIStyle(GUI.skin.label)
                            {
                                fontSize = 14,
                                alignment = TextAnchor.MiddleLeft,
                                normal = { textColor = Color.white },
                            }
                        );

                        string newVal = GUI.TextField(
                            new Rect(40 + labelWidth + 10, sectionY, sliderWidth, sliderHeight),
                            value
                        );
                        configParser.SetValue(section, key, newVal);
                    }

                    sectionY += sliderHeight + margin;
                }

                sectionY += 10; // extra spacing between sections
            }

            // Save button
            if (GUI.Button(new Rect(40, sectionY, 150, 30), "Save Settings"))
            {
                configParser.Save();
            }

            GUI.EndScrollView();
        }

        private void DrawCommandLine()
        {
            GUI.SetNextControlName("CommandInputField");

            if (focusInputField)
            {
                GUI.FocusControl("CommandInputField");
                focusInputField = false;
            }

            int width = 600,
                height = 160;
            int x = (Screen.width - width) / 2,
                y = Screen.height - height - 40;

            // Draw command line background
            GUI.Box(
                new Rect(x, y, width, height),
                "",
                new GUIStyle(GUI.skin.box)
                {
                    normal = { background = MakeTexture(new Color(0, 0, 0, 0.95f)) },
                }
            );

            // Draw header
            if (headerStyle != null)
                GUI.Label(
                    new Rect(x + 10, y + 8, width - 20, 22),
                    "GPhys Command Line",
                    headerStyle
                );
            else
                GUI.Label(new Rect(x + 10, y + 8, width - 20, 22), "GPhys Command Line");

            // Command input field
            GUI.SetNextControlName("CommandInputField");
            commandInput = GUI.TextField(
                new Rect(x + 10, y + 40, width - 20, 28),
                commandInput,
                256
            );

            // Process keyboard input when command field is focused
            if (
                GUI.GetNameOfFocusedControl() == "CommandInputField"
                && UnityEngine.InputSystem.Keyboard.current != null
            )
            {
                var keyboard = UnityEngine.InputSystem.Keyboard.current;

                if (
                    keyboard.enterKey.wasPressedThisFrame
                    || keyboard.numpadEnterKey.wasPressedThisFrame
                )
                {
                    ExecuteCommand(commandInput);
                    commandHistory.Add(commandInput);
                    commandHistoryIndex = commandHistory.Count;
                    commandInput = "";
                }
                else if (
                    keyboard.upArrowKey.wasPressedThisFrame
                    && commandHistory.Count > 0
                    && commandHistoryIndex > 0
                )
                {
                    commandHistoryIndex--;
                    commandInput = commandHistory[commandHistoryIndex];
                }
                else if (keyboard.downArrowKey.wasPressedThisFrame && commandHistory.Count > 0)
                {
                    if (commandHistoryIndex < commandHistory.Count - 1)
                    {
                        commandHistoryIndex++;
                        commandInput = commandHistory[commandHistoryIndex];
                    }
                    else if (commandHistoryIndex == commandHistory.Count - 1)
                    {
                        commandHistoryIndex++;
                        commandInput = "";
                    }
                }
                else if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    commandLineOpen = false;
                }
            }

            // Command output area with scrolling
            commandScroll = GUI.BeginScrollView(
                new Rect(x + 10, y + 75, width - 20, height - 85),
                commandScroll,
                new Rect(0, 0, width - 40, 1000)
            );

            if (infoStyle != null)
                GUI.Label(new Rect(0, 0, width - 40, 1000), commandOutput, infoStyle);
            else
                GUI.Label(new Rect(0, 0, width - 40, 1000), commandOutput);

            GUI.EndScrollView();
        }

        private void DrawTabButtons()
        {
            const int tabCount = 4,
                tabWidth = 160,
                tabHeight = 36,
                spacing = 12;
            int totalWidth = tabCount * tabWidth + (tabCount - 1) * spacing;
            int startX = (Screen.width - totalWidth) / 2;
            int startY = 65;

            // Create active and inactive tab styles
            GUIStyle activeTabStyle = new GUIStyle(tabButtonStyle)
            {
                normal = { background = MakeTexture(new Color(0.3f, 0.5f, 0.8f)) },
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(6, 6, 6, 6),
                padding = new RectOffset(10, 10, 5, 5),
            };

            GUIStyle inactiveTabStyle = new GUIStyle(tabButtonStyle)
            {
                normal = { background = MakeTexture(new Color(0.2f, 0.2f, 0.2f)) },
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(6, 6, 6, 6),
                padding = new RectOffset(10, 10, 5, 5),
            };

            // Draw tab buttons
            if (
                GUI.Button(
                    new Rect(startX, startY, tabWidth, tabHeight),
                    "Spawnables",
                    currentTab == MenuTab.Spawnables ? activeTabStyle : inactiveTabStyle
                )
            )
                currentTab = MenuTab.Spawnables;

            if (
                GUI.Button(
                    new Rect(startX + (tabWidth + spacing), startY, tabWidth, tabHeight),
                    "Addons",
                    currentTab == MenuTab.Addons ? activeTabStyle : inactiveTabStyle
                )
            )
                currentTab = MenuTab.Addons;

            if (
                GUI.Button(
                    new Rect(startX + 2 * (tabWidth + spacing), startY, tabWidth, tabHeight),
                    "GameModes",
                    currentTab == MenuTab.GameModes ? activeTabStyle : inactiveTabStyle
                )
            )
                currentTab = MenuTab.GameModes;

            if (
                GUI.Button(
                    new Rect(startX + 3 * (tabWidth + spacing), startY, tabWidth, tabHeight),
                    "Settings",
                    currentTab == MenuTab.Settings ? activeTabStyle : inactiveTabStyle
                )
            )
                currentTab = MenuTab.Settings;

            if (
                GUI.Button(
                    new Rect(startX + 4 * (tabWidth + spacing), startY, tabWidth, tabHeight),
                    "Music",
                    currentTab == MenuTab.Music ? activeTabStyle : inactiveTabStyle
                )
            )
                currentTab = MenuTab.Music;
        }

        private int lastCalculatedContentHeight = 600; // fallback value

        private void DrawSpawnablesContent()
        {
            // Calculate the height for the scroll view
            int utilSectionHeight = 100; // Height of the utility section at the bottom
            int topMargin = 110;
            int bottomMargin = 40; // Extra margin above the utility section
            int scrollViewHeight = Screen.height - topMargin - utilSectionHeight - bottomMargin;
            int contentHeight = lastCalculatedContentHeight;

            // Define scroll view areas
            Rect contentRect = new Rect(0, 0, Screen.width - 120, contentHeight);
            Rect viewRect = new Rect(50, topMargin, Screen.width - 100, scrollViewHeight);

            // Draw scroll view with content
            spawnablesScrollPosition = GUI.BeginScrollView(
                viewRect,
                spawnablesScrollPosition,
                contentRect
            );
            DrawSpawnableButtons();
            GUI.EndScrollView();
        }

        private void DrawAddonsContent()
        {
            Rect viewRect = new Rect(50, 110, Screen.width - 100, Screen.height - 200);
            Rect contentRect = new Rect(0, 0, Screen.width - 120, 800);

            addonsScrollPosition = GUI.BeginScrollView(viewRect, addonsScrollPosition, contentRect);
            DrawAddonList();
            GUI.EndScrollView();
        }

        public void DrawGameModesContent()
        {
            Rect viewRect = new Rect(50, 110, Screen.width - 100, Screen.height - 200);
            Rect contentRect = new Rect(0, 0, Screen.width - 120, 800);

            GUI.BeginScrollView(viewRect, spawnablesScrollPosition, contentRect);
            // Game modes content will go here
            GUI.EndScrollView();
        }

        public string currentGameMode = "Default";
        public CGPhysGameMode[] cGPhysGameModes = new CGPhysGameMode[1] { new Cascade() };

        public void DrawGameModesList()
        {
            var gameModes = new List<(string Name, string Description, Action spawnAction)>
            {
                ("Default", "Your current non-modded gamemode", null),
                (
                    "Cascade",
                    "You are stuck in a residence cascade, do you have what it takes to survive?",
                    () => cGPhysGameModes[0].SetGameMode()
                ),
            };

            const int buttonWidth = 300,
                buttonHeight = 60,
                margin = 20;
            int startX = 60,
                startY = 120;

            for (int i = 0; i < gameModes.Count; i++)
            {
                int y = startY + i * (buttonHeight + margin);
                var mode = gameModes[i];

                if (
                    GUI.Button(
                        new Rect(startX, y, buttonWidth, buttonHeight),
                        mode.Name,
                        utilityButtonStyle
                    )
                )
                {
                    // Optionally call mode.spawnAction
                }

                GUI.Label(
                    new Rect(startX + buttonWidth + 10, y, 500, buttonHeight),
                    mode.Description,
                    new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 14,
                        alignment = TextAnchor.MiddleLeft,
                        normal = { textColor = Color.white },
                    }
                );
            }
        }

        private void DrawAddonList()
        {
            const int buttonWidth = 150,
                buttonHeight = 150,
                margin = 20;
            int buttonsPerRow = Mathf.FloorToInt((Screen.width - 120) / (buttonWidth + margin));

            if (availableAddons.Count == 0)
                LoadSampleAddons();

            for (int i = 0; i < availableAddons.Count; i++)
            {
                AddonInfo addon = availableAddons[i];
                int column = i % buttonsPerRow,
                    row = i / buttonsPerRow;
                int x = column * (buttonWidth + margin),
                    y = row * (buttonHeight + margin);

                if (
                    GUI.Button(
                        new Rect(x, y, buttonWidth, buttonHeight),
                        new GUIContent(addon.icon),
                        addonButtonStyle
                    )
                )
                {
                    Debug.Log($"Selected addon: {addon.name}");

                    if (!addon.isInstalled)
                        InstallAddon(addon);
                    else
                        UninstallAddon(addon);
                }

                // Draw addon name and author
                GUI.Label(
                    new Rect(x, y + buttonHeight - 40, buttonWidth, 20),
                    $"{addon.name}",
                    new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = 14,
                        fontStyle = FontStyle.Bold,
                        normal = { textColor = Color.white },
                    }
                );

                GUI.Label(
                    new Rect(x, y + buttonHeight - 20, buttonWidth, 20),
                    $"by {addon.author}",
                    new GUIStyle(GUI.skin.label)
                    {
                        alignment = TextAnchor.MiddleCenter,
                        fontSize = 12,
                        normal = { textColor = Color.white },
                    }
                );

                // Draw warning indicator if there are cleanup issues
                if (addon.hasCleanupIssues)
                {
                    int warningLabelHeight = 16;
                    int warningLabelWidth = buttonWidth - 40;
                    int warningLabelX = x + (buttonWidth - warningLabelWidth) / 2;
                    int warningLabelY = y + (buttonHeight - warningLabelHeight) / 2;

                    GUI.Label(
                        new Rect(
                            warningLabelX,
                            warningLabelY,
                            warningLabelWidth,
                            warningLabelHeight
                        ),
                        "!!!",
                        new GUIStyle(GUI.skin.label)
                        {
                            alignment = TextAnchor.MiddleCenter,
                            fontSize = 12,
                            normal = { textColor = Color.red },
                        }
                    );
                }

                // Draw status indicator
                Color statusColor = addon.isInstalled ? Color.green : Color.gray;
                GUI.Box(
                    new Rect(x + buttonWidth - 20, y + 5, 15, 15),
                    "",
                    new GUIStyle(GUI.skin.box)
                    {
                        normal = { background = MakeTexture(statusColor) },
                    }
                );
            }
        }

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
                        Debug.LogError($"Failed to download addon: {req.error}");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"Addon installation failed: {ex.Message}");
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
                    Debug.LogWarning($"Addon file not found: {filePath}");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"Addon uninstallation failed: {ex.Message}");
            }
        }

        public Dictionary<string, string> spawnableNames = new Dictionary<string, string>(8)
        {
            { "Template", "Template" },
            { "Barrel_P", "Barrel" },
            { "TungstenCube", "Tungsten Cube" },
        };

        public GameObject TPC;
        public string currentHovered = "";

        private void DrawSpawnableButtons()
        {
            if (TPC == null)
                TPC = GameObject.Find("Shoulder Camera");

            Vector3 basePos = !Keyboard.current.uKey.isPressed
                ? GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0, 0.4f, 0)
                : TPC.transform.position;

            const int buttonWidth = 100,
                margin = 10;
            int buttonsPerRow = Mathf.FloorToInt((Screen.width - 120) / (buttonWidth + margin));
            int sectionY = 0;
            int currentIndex = 0;

            void DrawSectionHeader(string title)
            {
                const int headerHeight = 30;
                GUI.Label(
                    new Rect(0, sectionY, Screen.width - 120, headerHeight),
                    $"<b>{title}</b>",
                    new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 18,
                        fontStyle = FontStyle.Bold,
                        alignment = TextAnchor.MiddleLeft,
                        richText = true,
                        normal = { textColor = Color.white },
                    }
                );
                sectionY += headerHeight;
                currentIndex = 0;
            }

            void EndSection()
            {
                int rowsUsed = (currentIndex + buttonsPerRow - 1) / buttonsPerRow;
                sectionY += rowsUsed * (buttonWidth + margin);
                lastCalculatedContentHeight = sectionY;
            }

            void Draw(string name, Action action)
            {
                int column = currentIndex % buttonsPerRow;
                int row = currentIndex / buttonsPerRow;
                int x = column * (buttonWidth + margin);
                int y = sectionY + row * (buttonWidth + margin);

                if (!iconDictionary.TryGetValue(name, out Texture2D icon) || icon == null)
                    icon = MakeTexture(Color.gray);

                Rect buttonRect = new Rect(x, y, buttonWidth, buttonWidth);

                // Detect hover
                bool isHover = buttonRect.Contains(Event.current.mousePosition);

                // Optionally change style on hover
                GUIStyle style = new GUIStyle(itemButtonStyle);
                if (isHover)
                {
                    style.normal.textColor = Color.yellow; // example hover effect
                                                           // You can also change background, fontStyle, etc.
                }

                if (GUI.Button(buttonRect, new GUIContent(name, icon), style))
                {
                    action();
                    OnNetworkEventHappened();
                    uiAudioSource.PlayOneShot(clickAudioClip);
                }

                // Optional: store the hovered button name somewhere
                if (isHover)
                {
                    if (currentHovered != name)
                    {
                        uiAudioSource.PlayOneShot(hoverAudioClip);
                        currentHovered = name;
                    }
                }

                currentIndex++;
            }

            // Group GPhysObjects by ObjectType
            var groupedObjects = allPrefabs
                .Where(obj => obj != null && obj.Prefab != null && obj.Info != null)
                .GroupBy(obj => obj.Info.ObjectType)
                .OrderBy(group => allPrefabs.FindIndex(p => p.Info != null && p.Info.ObjectType == group.Key));

            // Draw each section based on ObjectType
            foreach (var group in groupedObjects)
            {
                DrawSectionHeader(group.Key);

                // Draw buttons in the original order of allPrefabs
                foreach (var gphysObj in allPrefabs.Where(obj => obj != null && obj.Prefab != null && obj.Info != null && obj.Info.ObjectType == group.Key))
                {
                    string displayName = !string.IsNullOrEmpty(gphysObj.Info.NickName)
                        ? gphysObj.Info.NickName
                        : gphysObj.Prefab.name;

                    Draw(displayName, () =>
                    {
                        if (gphysObj.RaycastedSpawnAction != null)
                        {
                            gphysObj.RaycastedSpawnAction(basePos);
                        }
                        else if (gphysObj.SpawnAction != null)
                        {
                            gphysObj.SpawnAction(basePos, Quaternion.identity);
                        }
                        else
                        {
                            Debug.LogWarning($"No spawn action available for {displayName}");
                        }
                    });
                }

                EndSection();
            }

            // Draw custom spawnable section if any exist
            if (customSpawnables.Count > 0)
            {
                DrawSectionHeader("Addons");
                foreach (var customSpawnable in customSpawnables)
                    Draw(
                        customSpawnable.Key,
                        () => SpawnCustomObject(customSpawnable.Key, basePos, Quaternion.identity)
                    );
                EndSection();
            }
        }

        private void TrySpawnBarnacle(Vector3 basePos)
        {
            Vector3 origin = basePos + new Vector3(0, 0, 2);
            if (
                Physics.Raycast(
                    origin,
                    Vector3.up,
                    out RaycastHit hit,
                    100f,
                    LayerMask.GetMask("Gorilla Object", "Default", "NoMirror")
                )
            )
                SpawnBarnacle(hit.point, Quaternion.identity, BarnacleType.Default);
            else
                Debug.LogWarning("No valid surface found above player to spawn Barnacle.");
        }

        public void TrySpawnXenTree(Vector3 basePos)
        {
            float maxDistance = 100f;
            int mask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

            RaycastHit hitUp,
                hitDown;
            bool hasUp = Physics.Raycast(basePos, Vector3.up, out hitUp, maxDistance, mask);
            bool hasDown = Physics.Raycast(basePos, Vector3.down, out hitDown, maxDistance, mask);

            if (!hasUp && !hasDown)
                return;

            RaycastHit chosen =
                hasUp && hasDown
                    ? (
                        Vector3.SqrMagnitude(basePos - hitUp.point)
                        < Vector3.SqrMagnitude(basePos - hitDown.point)
                            ? hitUp
                            : hitDown
                    )
                    : (hasUp ? hitUp : hitDown);

            Vector3 forward = Vector3.ProjectOnPlane(Vector3.forward, chosen.normal).normalized;
            if (forward == Vector3.zero)
                forward = Vector3.ProjectOnPlane(Vector3.right, chosen.normal).normalized;

            Quaternion rot = Quaternion.LookRotation(forward, chosen.normal);
            SpawnXenTree(chosen.point, rot);
        }

        public void TrySpawnTurret(Vector3 basePos)
        {
            float maxDistance = 100f;
            int mask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

            RaycastHit hitUp,
                hitDown;
            bool hasUp = Physics.Raycast(basePos, Vector3.up, out hitUp, maxDistance, mask);
            bool hasDown = Physics.Raycast(basePos, Vector3.down, out hitDown, maxDistance, mask);

            if (!hasUp && !hasDown)
                return;

            RaycastHit chosen =
                hasUp && hasDown
                    ? (
                        Vector3.SqrMagnitude(basePos - hitUp.point)
                        < Vector3.SqrMagnitude(basePos - hitDown.point)
                            ? hitUp
                            : hitDown
                    )
                    : (hasUp ? hitUp : hitDown);

            Vector3 forward = Vector3.ProjectOnPlane(Vector3.forward, chosen.normal).normalized;
            if (forward == Vector3.zero)
                forward = Vector3.ProjectOnPlane(Vector3.right, chosen.normal).normalized;

            Quaternion rot = Quaternion.LookRotation(forward, chosen.normal);
            SpawnTurret(chosen.point, rot);
        }

        public Dictionary<string, Action> utilityButtons = new Dictionary<string, Action>(8)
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
            { "Test Campaign", () => CampaignManager.EnterCampaignMode(typeof(XenChapter)) },
            {
                "Spawn Fire",
                () =>
                    FlameManager.SpawnFlame(
                        "Default",
                        GorillaTagger.Instance.offlineVRRig.bodyTransform.position + new Vector3(0, 0, 2),
                        Quaternion.identity,
                        15f
                    )
            },
            {
                "Explosion Fire",
                () =>
                    FlameManager.SpawnFlameExplosion(
                        "Default",
                        GorillaTagger.Instance.offlineVRRig.bodyTransform.position + new Vector3(0, 0, 2),
                        6,
                        15f,
                        5f,
                        1f,
                        15f
                    )
            },
            { "Give HEV", () => HEVSuit.Instance.hevEquiped = true },
            { "Give HEV LJM", () => HEVSuit.Instance.AddExtension(new HEVLongJumpModule()) },
            { "Give HEV GM", () => HEVSuit.Instance.AddExtension(new HEVGrenadeModule()) },
            { "Kill All GNPCs", () => KillAllNPCs() },
            { "Toggle GodMode", () => GTHealth.Instance.godMode = !GTHealth.Instance.godMode },
            { "Cleanup", () => Plugin.Instance.Cleanup() },
        };

        private static void KillAllNPCs()
        {
            var gnpcs = FindObjectsOfType<GNPC>();
            for (int i = 0, len = gnpcs.Length; i < len; i++)
            {
                var npc = gnpcs[i];
                if (npc != null && npc.gameObject != null)
                {
                    try
                    {
                        npc.TakeDamage(float.MaxValue);
                    }
                    catch (Exception e)
                    {
                        Debug.LogError($"Failed to kill GNPC {npc.name}: {e.Message}");
                    }
                }
            }

            var barnacles = FindObjectsOfType<Barnacle>();
            for (int i = 0, len = barnacles.Length; i < len; i++)
            {
                var barnacle = barnacles[i];
                if (barnacle != null && barnacle.gameObject != null)
                {
                    try
                    {
                        barnacle.TakeDamage(float.MaxValue);
                    }
                    catch (Exception e)
                    {
                        Debug.LogError($"Failed to kill Barnacle {barnacle.name}: {e.Message}");
                    }
                }
            }
        }

        private bool commandLineOpen = false;
        private string commandInput = "";
        private string commandOutput = "";
        private Vector2 commandScroll = Vector2.zero;
        private readonly List<string> commandHistory = new List<string>(32);
        private int commandHistoryIndex = -1;

        private void DrawUtilityButtons()
        {
            const int buttonWidth = 150,
                margin = 10;
            int buttonCount = utilityButtons.Count;
            int totalWidth = buttonWidth * buttonCount + margin * (buttonCount - 1);
            int startX = (Screen.width - totalWidth) / 2;
            int y = Screen.height - 80;

            int i = 0;
            foreach (var kvp in utilityButtons)
            {
                int x = startX + i * (buttonWidth + margin);
                if (GUI.Button(new Rect(x, y, buttonWidth, 30), kvp.Key, utilityButtonStyle))
                {
                    try
                    {
                        kvp.Value?.Invoke();
                    }
                    catch (Exception e)
                    {
                        Debug.LogError($"Utility button '{kvp.Key}' failed: {e.Message}");
                    }
                }
                i++;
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

        public GameObject SpawnObjectWithName(string name, Vector3 position, Quaternion rotation)
        {
            Debug.Log($"SpawnObjectWithName: Attempting to spawn '{name}' at {position} with rotation {rotation}.");
            var exact = allPrefabs.FirstOrDefault(obj =>
                obj.Prefab != null &&
                obj.Prefab.name.Trim().Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

            if (exact?.SpawnFunc != null)
                return exact.SpawnFunc(position, rotation);

            string Normalize(string s) =>
                s.Replace("_P", "", StringComparison.OrdinalIgnoreCase)
                 .Replace("Prefab", "", StringComparison.OrdinalIgnoreCase);

            var normalized = allPrefabs.FirstOrDefault(obj =>
                obj.Prefab != null &&
                Normalize(obj.Prefab.name).Trim().Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

            if (normalized?.SpawnFunc != null)
                return normalized.SpawnFunc(position, rotation);

            var fuzzy = allPrefabs
                .Where(obj => obj.Prefab != null)
                .Select(obj => new
                {
                    Obj = obj,
                    Distance = obj.Prefab.name.Trim().ComputeDistance(name.Trim())
                })
                .Where(x => x.Distance <= 3) 
                .OrderBy(x => x.Distance)
                .FirstOrDefault();

            if (fuzzy?.Obj?.SpawnFunc != null)
                return fuzzy.Obj.SpawnFunc(position, rotation);

            if (customSpawnables.TryGetValue(name, out var spawnFunc))
                return spawnFunc(position, rotation);

            Debug.LogWarning($"SpawnObjectWithName: No prefab or custom spawnable found for '{name}'.");
            return null;
        }

        public static async Task TakePhotoAsync(
            Camera camera,
            string outputPath = "",
            bool hasCombineEffects = false,
            string name = "",
            int width = 400,
            int height = 300
        )
        {
            if (camera == null)
            {
                Debug.LogError("Camera is null.");
                return;
            }

            if (string.IsNullOrWhiteSpace(outputPath))
            {
                Debug.LogError("Output path is invalid or empty.");
                return;
            }

            RenderTexture rt = null;
            try
            {
                rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
                if (rt == null)
                {
                    Debug.LogError("failed to create text.");
                    return;
                }

                camera.targetTexture = rt;
                camera.Render();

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
                    Debug.LogError("GPU readback error.");
                    return;
                }

                var data = request.GetData<byte>();
                if (data.Length == 0)
                {
                    Debug.LogError("GPU readback returned empty data.");
                    return;
                }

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

                await Task.Run(() =>
                {
                    try
                    {
                        string dir = Path.GetDirectoryName(outputPath);
                        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        {
                            Directory.CreateDirectory(dir);
                            Debug.Log($"Created directory: {dir}");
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
                                    Debug.LogError(
                                        $"Failed to send photo to webhook: {response.ReasonPhrase}"
                                    );
                                else
                                    Debug.Log("Photo sent to City Scanner webhook successfully.");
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
                                    Debug.LogError(
                                        $"Failed to send to PHP server: {response.ReasonPhrase}"
                                    );
                                else
                                    Debug.Log("Photo sent to PHP server.");
                            }
                        }

                        Debug.Log($"Photo saved to: {outputPath}");
                    }
                    catch (Exception e)
                    {
                        Debug.LogError($"Failed to save photo: {e}");
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.LogError($"Unexpected error during TakePhotoAsync: {ex}");
            }
            finally
            {
                if (camera != null)
                    camera.targetTexture = null;

                if (rt != null)
                    RenderTexture.ReleaseTemporary(rt);
            }
        }

        public static Vector2 GetJoystickAxis(bool left)
        {
            if (playerOnSteam)
            {
                return left
                    ? SteamVR_Actions.gorillaTag_LeftJoystick2DAxis.GetAxis(
                        left ? SteamVR_Input_Sources.LeftHand : SteamVR_Input_Sources.RightHand
                    )
                    : SteamVR_Actions.gorillaTag_RightJoystick2DAxis.GetAxis(
                        left ? SteamVR_Input_Sources.LeftHand : SteamVR_Input_Sources.RightHand
                    );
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
                return left
                    ? SteamVR_Actions.gorillaTag_LeftJoystickClick.stateDown
                    : SteamVR_Actions.gorillaTag_RightJoystickClick.stateDown;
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
                return left
                    ? SteamVR_Actions.gorillaTag_LeftJoystickClick.state
                    : SteamVR_Actions.gorillaTag_RightJoystickClick.state;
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
        #endregion
        #region Callbacks

        public void OnSceneLoaded(Scene scene, LoadSceneMode mode) => UpdateWaterVols();

        public void OnNetworkEventHappened() => UpdateProps();

        public void UpdateProps()
        {
            try
            {

                if (!HavePropKey.Value)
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
                gphys["IsInCampaign"] = CampaignManager.IsInCampaignMode();
                gphys["CampaignChapter"] =
                    CampaignManager.IsInCampaignMode() && CampaignManager.Instance.CurrentMap != null
                        ? CampaignManager.Instance.CurrentMap.GetType().Name
                        : "None";

                GPhysProperties["GPhys"] = gphys;

                PhotonNetwork.SetPlayerCustomProperties(GPhysProperties);

                Debug.Log($"[GPhys] Current Props: {PhotonNetwork.LocalPlayer.CustomProperties}");
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to update props: {e.Message}");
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

        private void ExecuteCommand(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return;

            string[] parts = input.Trim().Split(' ');
            string cmd = parts[0].ToLowerInvariant();
            string[] args = parts.Length > 1 ? parts[1..] : Array.Empty<string>();

            try
            {
                switch (cmd)
                {
                    case "help":
                        commandOutput += "\nCommands:\nhelp\nspawn <object>\nkill\ncleanup\nlist\n";
                        break;

                    case "spawn":
                        if (args.Length == 0)
                        {
                            commandOutput += "\nUsage: spawn <object> <vector3> <rotation>";
                        }
                        else
                        {
                            string objName = args[0];
                            Vector3 spawnPoint =
                                args.Length > 1
                                    ? ParseVector3(args[1])
                                    : GorillaTagger.Instance.bodyCollider.transform.position
                                        + new Vector3(0, 0.4f, 0);
                            Quaternion spawnRotation =
                                args.Length > 2
                                    ? Quaternion.Euler(ParseVector3(args[2]))
                                    : Quaternion.identity;
                            SpawnObjectWithName(objName, spawnPoint, spawnRotation);
                        }
                        break;

                    case "kill":
                        if (GTHealth.Instance != null)
                        {
                            GTHealth.Instance.Damage(1000f);
                            commandOutput += "\nPlayer killed.";
                        }
                        else
                        {
                            commandOutput += "\nGTHealth.Instance is null.";
                        }
                        break;

                    case "cleanup":
                        Cleanup();
                        commandOutput += "\nCleaned up spawned objects.";
                        break;

                    case "list":
                        commandOutput += "\nAvailable objects:";
                        foreach (var p in allPrefabs)
                        {
                            if (p != null)
                                commandOutput += $"\n- {p.Prefab.name}";
                        }
                        foreach (var k in customSpawnables.Keys)
                        {
                            commandOutput += $"\n- {k} (custom)";
                        }
                        break;

                    default:
                        commandOutput += $"\nUnknown command: {cmd}";
                        break;
                }
            }
            catch (Exception ex)
            {
                commandOutput += $"\nError: {ex.Message}";
            }
            if (commandOutput.Length > 4000)
                commandOutput = commandOutput.Substring(commandOutput.Length - 4000);
        }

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
            catch
            {
                // Ignore parsing errors
            }
            return Vector3.zero; // Default fallback
        }

        #endregion Callbacks
        #region AudioMixer Stuff

        public void SetMasterVolume(float volume)
        {
            if (mainMixer != null)
            {
                float dB;
                if (volume <= 0.0001f)
                    dB = -80f; // Minimum dB value
                else
                    dB = 20f * Mathf.Log10(volume);
                mainMixer.SetFloat("MasterVolume", dB);
            }
        }

        public float GetMasterVolume()
        {
            if (mainMixer != null)
            {
                if (mainMixer.GetFloat("MasterVolume", out float dB))
                {
                    float volume = Mathf.Pow(10f, dB / 20f);
                    return volume;
                }
            }
            return 1f; // Default volume
        }

        public void SetVolume(string param, float volume)
        {
            if (mainMixer != null)
            {
                float dB;
                if (volume <= 0.0001f)
                    dB = -80f;
                else
                    dB = 20f * Mathf.Log10(volume);
                mainMixer.SetFloat(param, dB);
            }
        }

        public float GetVolume(string param)
        {
            if (mainMixer != null)
            {
                if (mainMixer.GetFloat(param, out float dB))
                {
                    float volume = Mathf.Pow(10f, dB / 20f);
                    return volume;
                }
            }
            return 1f;
        }

        #endregion AudioMixer Stuff
    }

    public class PluginInfo
    {
        internal const string GUID = "Steve.GPhys",
            Name = "GPhys",
            BuildNumber = "8",
            Version = "0.2";
    }
}