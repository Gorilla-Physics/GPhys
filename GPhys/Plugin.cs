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
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Achievements;
using GPhys.Types.Blobby;
using GPhys.Types.GameModes;
using GPhys.Types.HEVModules;
using GPhys.Types.Maps;
using GPhys.Types.Maps.Xen;
using GPhys.Types.Networking;
using GPhys.Types.Objects;
using GPhys.Types.Objects.BossNPCs;
using GPhys.Types.Objects.Extensions;
using GPhys.Types.Objects.FishNPCs;
using GPhys.Types.Objects.FlyingNPCs;
using GPhys.Types.Objects.Healers;
using GPhys.Types.Objects.Insect;
using GPhys.Types.Objects.Nextbots;
using GPhys.Types.Objects.NPCForks;
using GPhys.Types.Objects.RaceX.PitFamily;
using GPhys.Types.Objects.RaceX.ShockFamily;
using GPhys.Types.Objects.RaceX.ShockFamily.Heavy;
using GPhys.Types.Objects.RaceX.StandFamily;
using GPhys.Types.Objects.SCPs;
using GPhys.Types.Objects.Vehicles;
using GPhys.Types.Patches;
using GPhys.Types.PSVR2;
using GPhys.Types.Shake;
using HarmonyLib;
using Newtonsoft.Json;
using OVR.OpenVR;
using Photon.Pun;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using Unity.Burst.Intrinsics;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.HID;
using UnityEngine.Networking;
using UnityEngine.Pool;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.XR;
using Valve.VR;
using static GPhys.Types.HEVSuit;
using static GPhys.Types.ImpactSoundManager;
using Color = UnityEngine.Color;
using Debug = UnityEngine.Debug;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using OpenVR = Valve.VR.OpenVR;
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

        #region Assets & Prefabs

        public class GPhysObject
        {
            public class Data
            {
                public string NickName;
                public string ObjectType;
            }

            public GameObject Prefab;
            public Action<Vector3, Quaternion> SpawnAction;
#nullable enable
            public Action<Vector3>? RaycastedSpawnAction;
#nullable disable
            public Func<Vector3, Quaternion, GameObject> SpawnFunc;
            public Data Info;
            public Texture2D Icon;

            // reload icon func (and after action)
            public Action<Action<Texture2D>> ReloadIconFunc;
        }

        public AssetBundle AssetBundle { get; private set; }
        public AudioClip[] HitSFX { get; private set; } = new AudioClip[4];
        public AudioClip[] PhysGunSFX { get; private set; } = new AudioClip[17];
        public AudioClip SpawnSFX { get; private set; }
        public AudioClip boomSFX;
        public List<GameObject> PhysicPrefabs { get; private set; } = new List<GameObject>();
        public GameObject PhysGunPrefab { get; private set; }
        public GameObject GravGunPrefab;
        public GameObject ToolGunPrefab { get; private set; }
        public GameObject BombPrefab { get; private set; }
        public GameObject HeadcrabPrefab = null;
        public GameObject HeadcrabSlowPrefab = null;                                         // for the slow headcrab, yuh
        public GameObject HeadcrabPoisionPrefab = null;                                      // for the poison headcrab, spooky ass headcrab
        public GameObject HeadcrabBabyPrefab = null;
        public AudioClip[] HeadcrabidleSounds;
        public AudioClip[] HeadcrabattackSounds;
        public AudioClip[] HeadcrabdeathSounds;
        public AudioClip[] HeadcrabSlowidleSounds;
        public AudioClip[] HeadcrabSlowattackSounds;
        public AudioClip[] HeadcrabSlowdeathSounds;
        public AudioClip[] HeadcrabPoisonidleSounds;
        public AudioClip[] HeadcrabPoisonattackSounds;
        public AudioClip[] PoisionScreams;
        public AudioClip[] poisionJunmps;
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
        public GameObject HawkTuahPrefab { get; private set; } = null;                       // hawk, tuah!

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
        public AudioClip AirBoatshootLoop;
        public AudioClip[] AirBoatlastShoot;
        public AudioClip[] MusicClips;
        public AudioSource Music2D;

        public AudioClip[] SuspenceClips;
        public AudioSource Suspence2D;

        public GameObject ScoutCarPrefab;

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
        public GameObject NPCPistolPrefab { get; private set; } = null;
        public AudioClip[] PistolshootSounds;
        public AudioClip[] PistolreloadSounds;
        public AudioClip[] PistolemptyClickSounds;

        public GameObject SCP096Prefab { get; private set; } = null;

        public AudioClip[] scp096Sounds { get; private set; } =
            new AudioClip[3]
            {
                null,                                                                        // 0
                null,                                                                        // 1
                null,                                                                        // 2
            };

        public AudioClip[] scp173Sounds { get; private set; } =
            new AudioClip[5] { null, null, null, null, null };

        public AudioClip[] horrorSFX { get; private set; } =
            new AudioClip[21]
            {
                null,                                                                        // 0
                null,                                                                        // 1
                null,                                                                        // 2
                null,                                                                        // 3
                null,                                                                        // 4
                null,                                                                        // 5
                null,                                                                        // 6
                null,                                                                        // 7
                null,                                                                        // 8
                null,                                                                        // 9
                null,                                                                        // 10
                null,                                                                        // 11
                null,                                                                        // 12
                null,                                                                        // 13
                null,                                                                        // 14
                null,                                                                        // 15
                null,                                                                        // 16
                null                                                                         // 17
                ,
                null,                                                                        // 18
                null,                                                                        // 19
                null,                                                                        // 20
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
                null,                                                                        // 0 - launch sound
                null,                                                                        // 1 - explode sound
            };

        public GameObject CumLauncherPrefab { get; private set; } = null;                    // mortar launcher, just renamed it to be funny

        public AudioClip[] CumLauncherSounds { get; private set; } =
            new AudioClip[1]
            {
                null,                                                                        // 0 - launch sound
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

        public GameObject PlasmaGunShipPrefab;
        public GameObject GunShipPrefab;
        public AudioClip[] GSengineSounds;
        public AudioClip[] GSmachineGunSounds;
        public AudioClip[] GSalertSounds;

        public GameObject Classic_StriderPrefab;
        public AudioClip[] Classic_StriderwalkSounds;
        public AudioClip[] Classic_StrideralertSounds;
        public AudioClip[] Classic_StridercannonSounds;
        public AudioClip[] Classic_StriderdamageSounds;
        public AudioClip[] Classic_StriderdeathSounds;
        public AudioClip[] Classic_StriderShootWarningLayerSounds; // shoot_warning_layer_01 - shoot_warning_layer_03
        public AudioClip[] Classic_StriderBodyLoopSounds; // body_loop_a, body_loop_b
        public AudioClip[] Classic_StriderPingSounds; // ping_dry, ping_wet
        public AudioClip[] Classic_StriderTargetAcquiredSounds; // target_acquired, target_acquired_wet
        public AudioClip[] Classic_StriderMovementGruntSounds; // dry_01 - dry_09, wet_01 - wet_09 (from movement_grunt)
        public AudioClip[] Classic_StriderIdleVoxSounds; // vox_dry_01 - vox_dry_08, vox_wet_01 - vox_wet_08 (from idle)
        public AudioClip[] Classic_StriderDamagedFlinchSounds; // flinch_01 - flinch_03, flinch_wet_01 - flinch_wet_03

        public GameObject StriderPrefab;
        public AudioClip[] striderFootstepSound;
        public AudioClip[] striderSkewerSound;
        public AudioClip[] striderMinigun;
        public AudioClip[] striderAlert;
        public AudioClip striderDeath;
        public AudioClip[] striderPain;

        public GameObject JalopyPrefab;
        public GameObject APCPrefab;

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

        public GameObject ClassicCityScannerPrefab { get; private set; } = null;
        public AudioClip[] ClassicCityScanneridleSounds;
        public AudioClip[] ClassicCityScanneralertSounds;
        public AudioClip[] ClassicCityScannerflashSounds;
        public AudioClip[] ClassicCityScannerdeathSounds;

        public GameObject CityScannerPrefab;
        public GameObject ShieldScannerPrefab;

        public GameObject ManHackPrefab { get; private set; } = null;
        public AudioClip[] ManHackidleSounds;
        public AudioClip[] ManHackalertSounds;
        public AudioClip[] ManHackattackSounds;
        public AudioClip[] ManHackdeathSounds;

        public GameObject AntlionPrefab { get; private set; } = null;
        public GameObject AntlionWorkerPrefab;
        public AudioClip[] AntlionidleSounds;
        public AudioClip[] AntlionattackSounds;
        public AudioClip[] AntlionchargeSounds;
        public AudioClip[] AntlionemergeSounds;
        public AudioClip[] AntlionburrowSounds;
        public AudioClip[] AntliondeathSounds;
        public AudioClip[] AntlionfootstepSounds;
        public Material[] antlionSkins;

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
        public GameObject MiniTurretPrefab;
        public GameObject SentryPrefab;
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
        public GameObject TPTPrtedPrefab;                                                    // TeleporterPrefab but it doesnt constantly animate
        public AudioClip TeleportSound;

        public GameObject MantaPrefab;
        public AudioClip[] MantaIdleSounds;
        public AudioClip[] MantaAttackSounds;
        public AudioClip[] MantaDeathSounds;

        public GameObject BoidPrefab;                                                        // boring because it doesnt have sounds yet im too lazy to make them

        public GameObject XenTreePrefab;                                                     // Also known as "Hacker Tree", no sounds because they aren't physically able to make sounds

        // i spelt all these wrong, too lazy to change them
        public GameObject GargauntuaPrefab;                                                  // big boi, actually can make sounds so let's do it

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
        public AudioClip zapCharge;
        public AudioClip zapDispell;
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
        private GameObject aGruntPrefab;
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
        private GameObject controllerPrefab;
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

        public GameObject ThumperPrefab;

        // ive done it, ive added all of the xen creatures from half life 1!
        // im so proud of myself :3

        public GameObject BatteryPrefab;

        public AudioClip achiveGotten;
        public AudioClip screenShot;

        public AudioClip[] hevFailureSounds;                                                 // zombie HEV sounds

        public GameObject humanGruntPrefab;
        private GameObject hGruntPrefab;
        private GameObject hassasinPrefab;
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
        public GameObject SMGGrenadePrefab;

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

        public GameObject SpritePrefab;                                                      // no sounds for the sprite, its a silent killer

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

        public GameObject ExplosionEffect;
        public GameObject SmokeExplosion;
        public GameObject SmokeTrail;
        public GameObject SmokeSteam;

        public GameObject ArcherPrefab;
        public AudioClip[] ArcheridleSounds;
        public AudioClip[] ArcheralertSounds;
        public AudioClip[] ArcherattackSounds;
        public AudioClip[] ArcherbiteSounds;
        public AudioClip[] ArcherpainSounds;
        public AudioClip[] ArcherdeathSounds;
        public AudioClip ArcherspitSound;

        public GameObject ApacheClassicPrefab;
        public GameObject ApacheRocketPrefab;
        public AudioClip[] ApacherotorSounds;
        public AudioClip[] ApachechainGunSounds;
        public AudioClip[] ApacherocketSounds;
        public AudioClip[] ApachealertSounds;
        public AudioClip[] ApachedeathSounds;

        public GameObject ApachePrefab;

        public GameObject HeadcrabCanisterPrefab;
        public AudioClip CanisterLaunchSound;
        public AudioClip CanisterImpactSound;
        public AudioClip CanisterExplosionSound;
        public AudioClip CanisterIncomingSound;
        public AudioClip CanisterOpenSound;
        public AudioClip CanisterAfterLandingSound;
        public GameObject CanisterExplosionEffect;
        public GameObject CanisterSmokeEffect;
        public GameObject CanisterTrailEffect;

        public Transform CanisterLaunchPosition;
        public AudioClip CanisterSirenSound;
        public AudioClip CanisterAlarmSound;

        public GameObject LambdaCachePrefab;

        public GameObject OspreyPrefab;

        public Material WaterMaterial;

        public AudioMixer mainMixer;

        public GameObject BluePortalPrefab;
        public GameObject OrangePortalPrefab;

        public GameObject GunshipMachineProjectile;
        public GameObject GunshipMachineProjectile_Hit;
        public GameObject DefaultProjectile;
        public GameObject DefaultProjectile_Hit;
        public GameObject GunshipMachineProjectile_FleshHit;
        public GameObject ChainGunProjectile;
        public GameObject ChainGunProjectile_Hit;
        public GameObject ChopperProjectile;
        public GameObject ChopperProjectile_Hit;

        public AudioClip gunship_belly_chargeUp;
        public AudioClip gunship_belly_attack;

        public GameObject AttackChopperPrefab;
        public GameObject FriendlyAttackChopperPrefab;
        public GameObject Ka12Prefab;
        /*
        02/01/2026  02:12 PM            70,448 aheli_charge_up.wav
        02/01/2026  02:12 PM             9,702 aheli_crash_alert2.wav
        02/01/2026  02:12 PM            11,990 aheli_damaged_alarm1.wav
        02/01/2026  02:12 PM            36,116 aheli_megabomb_siren1.wav
        02/01/2026  02:12 PM            25,910 aheli_mine_drop1.wav
        02/01/2026  02:12 PM            99,118 aheli_mine_seek_loop1.wav
        02/01/2026  02:12 PM           518,904 aheli_rotor_loop1.wav
        02/01/2026  02:12 PM           211,816 aheli_wash_loop3.wav
        02/01/2026  02:12 PM           171,484 aheli_weapon_fire_loop3.wav 
        */
        public AudioClip AttackChopperchargeUp;
        public AudioClip AttackChoppergunSound;
        public AudioClip[] AttackChopperbombSounds;
        public AudioClip[] AttackChopperalertSounds;
        public AudioClip[] AttackChopperdeathSounds;

        public AudioClip Ka12Charge;
        public AudioClip Ka12GunSound;
        public AudioClip[] Ka12AlertAndDeath;

        public GameObject HunterFlechetteProjectile;
        public GameObject HunterFlechetteProjectile_Hit;

        /*02/02/2026  04:34 PM            67,628 flechetteltor01.wav
02/02/2026  04:34 PM            73,916 flechetteltor02.wav
02/02/2026  04:34 PM            52,528 flechetteltor03.wav
02/02/2026  04:34 PM            78,924 flechetteltor04.wav
02/02/2026  04:34 PM            74,486 flechette_explode1.wav
02/02/2026  04:34 PM            57,124 flechette_explode2.wav
02/02/2026  04:34 PM            89,660 flechette_explode3.wav
02/02/2026  04:34 PM            25,104 flechette_flesh_impact1.wav
02/02/2026  04:34 PM            21,652 flechette_flesh_impact2.wav
02/02/2026  04:34 PM            30,066 flechette_flesh_impact3.wav
02/02/2026  04:34 PM            25,944 flechette_flesh_impact4.wav
02/02/2026  04:34 PM            23,646 flechette_impact_stick1.wav
02/02/2026  04:34 PM            25,480 flechette_impact_stick2.wav
02/02/2026  04:34 PM            27,710 flechette_impact_stick3.wav
02/02/2026  04:34 PM            12,496 flechette_impact_stick4.wav
02/02/2026  04:34 PM            12,250 flechette_impact_stick5.wav
02/02/2026  04:34 PM            66,654 hunter_alert1.wav
02/02/2026  04:34 PM            63,694 hunter_alert2.wav
02/02/2026  04:34 PM            55,978 hunter_alert3.wav
02/02/2026  04:34 PM           179,988 hunter_angry1.wav
02/02/2026  04:34 PM            94,974 hunter_angry2.wav
02/02/2026  04:34 PM            94,074 hunter_angry3.wav
02/02/2026  04:34 PM            96,334 hunter_charge3.wav
02/02/2026  04:34 PM           108,600 hunter_charge4.wav
02/02/2026  04:34 PM            37,142 hunter_defendstrider1.wav
02/02/2026  04:34 PM            36,914 hunter_defendstrider2.wav
02/02/2026  04:34 PM            50,432 hunter_defendstrider3.wav
02/02/2026  04:34 PM           100,244 hunter_die2.wav
02/02/2026  04:34 PM           111,902 hunter_die3.wav
02/02/2026  04:34 PM           160,184 hunter_fire_loop3.wav
02/02/2026  04:34 PM            88,318 hunter_flank_announce1.wav
02/02/2026  04:34 PM            50,952 hunter_flank_announce2.wav
02/02/2026  04:34 PM            96,038 hunter_flechette_preexplode1.wav
02/02/2026  04:34 PM            57,116 hunter_flechette_preexplode2.wav
02/02/2026  04:34 PM            61,812 hunter_flechette_preexplode3.wav
02/02/2026  04:34 PM            29,768 hunter_foundenemy1.wav
02/02/2026  04:34 PM            26,794 hunter_foundenemy2.wav
02/02/2026  04:34 PM            29,922 hunter_foundenemy3.wav
02/02/2026  04:34 PM            48,492 hunter_foundenemy_ack1.wav
02/02/2026  04:34 PM            51,288 hunter_foundenemy_ack2.wav
02/02/2026  04:34 PM            59,738 hunter_foundenemy_ack3.wav
02/02/2026  04:34 PM            64,468 hunter_idle1.wav
02/02/2026  04:34 PM            55,992 hunter_idle2.wav
02/02/2026  04:34 PM           124,630 hunter_idle3.wav
02/02/2026  04:34 PM            67,158 hunter_laugh1.wav
02/02/2026  04:34 PM            26,650 hunter_laugh2.wav
02/02/2026  04:34 PM            60,360 hunter_laugh3.wav
02/02/2026  04:34 PM            87,160 hunter_laugh4.wav
02/02/2026  04:34 PM            74,100 hunter_laugh5.wav
02/02/2026  04:34 PM            43,458 hunter_pain2.wav
02/02/2026  04:34 PM            63,664 hunter_pain4.wav
02/02/2026  04:34 PM            66,558 hunter_prestrike1.wav
02/02/2026  04:34 PM           200,216 hunter_scan1.wav
02/02/2026  04:34 PM           229,326 hunter_scan2.wav
02/02/2026  04:34 PM           244,848 hunter_scan3.wav
02/02/2026  04:34 PM           128,062 hunter_scan4.wav
02/02/2026  04:34 PM           138,172 ministrider_fire1.wav
02/02/2026  04:34 PM            35,326 ministrider_footstep1.wav
02/02/2026  04:34 PM            43,810 ministrider_footstep2.wav
02/02/2026  04:34 PM            34,140 ministrider_footstep3.wav
02/02/2026  04:34 PM            45,166 ministrider_footstep4.wav
02/02/2026  04:34 PM            34,154 ministrider_footstep5.wav
02/02/2026  04:34 PM           117,660 ministrider_preflechette.wav
02/02/2026  04:34 PM           129,776 ministrider_skewer1.wav
        */

        public GameObject HunterPrefab;
        public GameObject MiniStriderPrefab;
        public AudioClip[] HunteridleSounds;
        public AudioClip[] HunteralertSounds;
        public AudioClip[] HunterattackSounds;
        public AudioClip[] HunterchargeSounds;
        public AudioClip[] HunterpainSounds;
        public AudioClip[] HunterdeathSounds;
        public AudioClip HunterflechetteFireSound;

        public GameObject DropshipPrefab;
        public GameObject OralDropshipPrefab;
        public GameObject DropshipContainerPrefab;

        public GameObject MetrocopPrefab;
        public GameObject SMGPrefab;
        public AudioClip smgShotSound;
        public AudioClip smgGrenadeShotSound;
        public AudioClip[] smgReloadSounds;
        public AudioClip[] smgEmptyClickSounds;

        public GameObject AR2Prefab;
        public AudioClip ar2ShotSound;
        public AudioClip ar2AltFireSound;
        public AudioClip ar2ReloadFirst;
        public AudioClip ar2ReloadLast;
        public AudioClip ar2Charge;

        public GameObject StriderBusterPrefab;

        public GameObject CombineBallPrefab;
        public AudioClip[] cbslip;
        public AudioClip[] cbhit;
        public AudioClip[] cbkill;

        public GameObject HopperMinePrefab;

        public GameObject RotorWash;

        public GameObject ChopperBomb;
        public Texture2D BombOff;
        public Texture2D BombOn;

        public GameObject FloorTurretPrefab;
        public AudioClip FloorTurretdeploySound;
        public AudioClip FloorTurretretractSound;
        public AudioClip FloorTurretalertSound;
        public AudioClip FloorTurretactiveSound; // before starts shooting
        public AudioClip FloorTurretpingSound;
        public AudioClip[] FloorTurretshootSounds;

        public GameObject Door01Prefab;

        public GameObject gunshipBellyBoom;

        public GameObject StalkerPrefab;

        public Texture2D GPhysIconWithBG;
        public bool didGameFinallyInit = false;

        public bool isInPSVR2 = false;

        public RenderTexture OnGUITexture; // renders only the ongui
        public Camera guiCamera;

        public AudioClip drip3;

        public GameObject CommentaryNodePrefab;
        public Material highlightCommentary;
        public Material nonHighlightCommentary;
        public AudioClip AttackChopperCommentary;
        public AudioClip DropshipCommentary;
        public AudioClip GunshipCommentary;
        public AudioClip HeadcrabCommentary;
        public AudioClip HeadcrabCanisterCommentary;
        public AudioClip HoundeyeCommentary;

        public GameObject MissileDefensePrefab;

        public GameObject CrabSynthPrefab;
        public GameObject MortarSynthPrefab;
        public GameObject BigMamaPrefab;
        public GameObject DogPrefab;

        public GameObject[] BalloonPrefabs;

        #region Ragdoll Counterparts

        public GameObject ScientistCounterpart;
        public GameObject SlowHeadcrabCounterpart;
        public GameObject BarneyCalhounCounterpart;
        public GameObject HassasinCounterpart;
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
        public GameObject HunterCounterpart;
        public GameObject PitdroneCounterpart;
        public GameObject ShockRoachCounterpart;
        public GameObject VortigoreCounterpart;
        public GameObject BabyVortigoreCounterpart;
        public GameObject ShockTrooperCounterpart;
        public GameObject GunShipCounterpart;

        #endregion Ragdoll Counterparts

        #endregion Assets & Prefabs

        #region Campaign Assets & Prefabs

        public AssetBundle ScenesBundle { get; private set; } = null;
        public AssetBundle ImpressionBundle { get; private set; } = null;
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

        public class CustomSpawnable
        {
            public string name;
            public Func<Vector3, Quaternion, GameObject> spawnFunction;
            public Texture2D icon;
            public CustomSpawnable(string name, Func<Vector3, Quaternion, GameObject> spawnFunction)
            {
                this.name = name;
                this.spawnFunction = spawnFunction;
            }
            public CustomSpawnable(string name, Func<Vector3, Quaternion, GameObject> spawnFunction, Texture2D icon)
            {
                this.name = name;
                this.spawnFunction = spawnFunction;
                this.icon = icon;
            }
        }

        public Dictionary<string, CustomSpawnable> customSpawnables =
            new Dictionary<string, CustomSpawnable>();

        #endregion Addons

        #endregion Fields
        #region Config Values

        public static ConfigEntry<bool> HavePropKey { get; private set; }                    // If disabled, it will not have the Photon Custom Prop for GPhys.
        public static ConfigEntry<HealthType> HealthDisplayType { get; private set; }        // How the health is displayed on the HUD.

        //public static ConfigEntry<bool> CityScannerTakePhoto { get; private set; }         // If enabled, when the city scanner takes a photo, it will actually save it to the player's CityScanner folder in the bepinex folder.
        public static ConfigEntry<string> CityScannerWebhook { get; private set; }           // If set, the city scanner will send a webhook to the specified URL when it takes a photo. (discord normally)

        // public static ConfigEntry<RocketDirType> RocketLauncherDirType { get; private set; } // If the rocket launcher should follow the rotation of the head or the hand
        public static ConfigEntry<bool> ShouldUseCaptions { get; private set; }              // pretty obvious, innit
        public static ConfigEntry<bool> ToolgunVoiceCommands { get; private set; }           // if true, you can use voice commands with the toolgun
        public static ConfigEntry<bool> VehicleHeadRotation { get; private set; }            // if false, the player will not rotate with vehicles
        public static ConfigEntry<bool> AngryAntlions { get; private set; }              // if true, antlions will spawn when touching the sand.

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

        // this sucks, but I don't care
        public static List<string> SpawnedGNPCs = new List<string>() { };

        public static List<GNPC> SpawnedGNPCs_GNPCType = new List<GNPC>() { };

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
            // if we're actually using steamVR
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
            Debug.Log("GPhys plugin initializing..."); // initializing my ass
            Instance = this;
            _ = Init_Async();
        }

        public async Task Init_Async()
        {
            Debug.Log("Initializing GPhys plugin...");

            // if Time.timeScale == 0f, wait until it's not. This is so it doesnt interfere with other mods (like startup screen mods that pause time)

            if (CanRunSteamVRInit())
            {
                var comp = OpenVR.Compositor;
                comp.FadeGrid(10, false);
            }

            while (Time.timeScale == 0f)
            {
                Debug.Log("Waiting for Time.timeScale to be non-zero...");
                await Task.Delay(100);
            }

            Run(() => InitializeHarmonyPatches(), "Failed to apply Harmony patches");
            await RunAsync(() => LoadAssetBundles(), "Failed to load asset bundles");
            await RunAsync(() => SetupCoreComponents(), "Failed to setup core components");
            await RunAsync(() => SetupSystems(), "Failed to setup systems");
            await RunAsync(() => InitializeNetworking(), "Failed to initialize networking");
            await RunAsync(() => FinalizeInitialization(), "Failed to finalize initialization");

            finishLoad = true;
            Debug.Log("GPhys plugin initialization completed successfully.");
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
                Debug.Log("Waiting for GPhys asset bundle to load...");
                Debug.LogWarning("If this message persists, bundle is most likely null.");
                await Task.Delay(1000);
            }

            Debug.Log("GPhys asset bundle loaded successfully.");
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
            svc.WarmUp();

            SetupNewRenderer();

            ErrorPrefab = AssetBundle.LoadAsset<GameObject>("ERROR_P");
            ErrorMaterial = AssetBundle.LoadAsset<Material>("Mat_null");
            Combinelogo = AssetBundle.LoadAsset<Texture2D>("Combine_main_symbol");
            mainMixer = AssetBundle.LoadAsset<AudioMixer>("MainMixer");

            // OnGUITexture = new RenderTexture(1024, 1024, 24);

            WaterMaterial = AssetBundle.LoadAsset<Material>("goon 1");
        }

        private void LoadAssetsFromBundle()
        {
            LoadAudioClips();
            LoadPrefabs();
            //LoadVideos();

            GibSystem.Init();
            GibSystem.RegisterGibTypes(
                "GorillaGib",
                new List<GameObject>(4)
                {
            AssetBundle.LoadAsset<GameObject>("Gib1_P"),
            AssetBundle.LoadAsset<GameObject>("Gib2_P"),
            AssetBundle.LoadAsset<GameObject>("Gib3_P"),
            AssetBundle.LoadAsset<GameObject>("Gib4_P"),
                }
            );

            FlameManager.Init();
            FlameManager.RegisterFlameType("Default", AssetBundle.LoadAsset<GameObject>("FirePrefab_P"));
            FlameManager.RegisterNPCFirePrefab(AssetBundle.LoadAsset<GameObject>("NPCFireEntity_P"));
            FlameManager.RegisterPlayerFirePrefab(AssetBundle.LoadAsset<GameObject>("NPCFireEntity_P"));
            RicManager.Instance.ItsAliveee(); // yeah, this is to initialize the ricochet manager and load its assets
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
            GTHealth.Instance.soundPlayer = GorillaTagger.Instance.AddComponent<AudioSource>();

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

        // no idea if this works, its worth a shot tho
        public void SetupNewRenderer()
        {
            var urpAsset = LoadAsset<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("URP-HighFidelity");
            GraphicsSettings.renderPipelineAsset = urpAsset;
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

        private void SetupDamageSounds()
        {
            GTHealth.Instance.deathSound = AssetBundle.LoadAsset<AudioClip>("plyrdeath1");
            GTHealth.Instance.weakDamage = new AudioClip[] { AssetBundle.LoadAsset<AudioClip>("pl_pain7") };
            GTHealth.Instance.mediumDamage = new AudioClip[]
            {
        AssetBundle.LoadAsset<AudioClip>("pl_pain6"),
        AssetBundle.LoadAsset<AudioClip>("pl_pain5")
            };
            GTHealth.Instance.strongDamage = new AudioClip[]
            {
        AssetBundle.LoadAsset<AudioClip>("pl_fallpain1"),
        AssetBundle.LoadAsset<AudioClip>("pl_fallpain3")
            };
        }

        private void SetupGUI()
        {
            MapIconsToPrefabs();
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
            new GameObject("Blobulator").AddComponent<Blobulator>();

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
            Run(() => SetupTeleporter(), "Failed to setup campaign teleporter");
            Run(() => SetupWaterAndScenes(), "Failed to setup water and scenes");
            Run(() => InitializeCanisterSystem(), "Failed to initialize canister system");

            await RunAsync(() => SetupCampaignSystem(), "Failed to setup campaign system");
            await RunAsync(() => SetupAchievements(), "Failed to setup achievements");
            Run(() => SetupLambdaCacheSpawner(), "dick");
        }


        public void SetupGlobalEffects()
        {
            ((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).supportsCameraOpaqueTexture = true;
            ((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).supportsCameraDepthTexture = true;

            GlobalEffects.ScreenEffects screenEffects = new GameObject("ScreenEffects").AddComponent<GlobalEffects.ScreenEffects>();
            GlobalEffects.AudioEffects audioEffects = new GameObject("AudioEffects").AddComponent<GlobalEffects.AudioEffects>();
            audioEffects.Init();

            EZBHaptic.Instance.Init();
            FizzleManager.Instance.fizzleMaterial = LoadAsset<Material>("dissolvemurderdiething");

            ExplosionLibrary.Instance.RegisterExplosionType("Default", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("explode3normal"),
                    LoadAsset<AudioClip>("explode4normal"),
                    LoadAsset<AudioClip>("explode5normal"),
                },
                ParticlePrefab = LoadAsset<GameObject>("ExplosionEffect"),
                DamagePlayer = true,
                DamageAmount = 90f,
            });

            ExplosionLibrary.Instance.RegisterExplosionType("GunshipBelly_Explode", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("explode00"),
                    LoadAsset<AudioClip>("explode01"),
                    LoadAsset<AudioClip>("explode02"),
                    LoadAsset<AudioClip>("explode03"),
                    LoadAsset<AudioClip>("explode04"),
                    LoadAsset<AudioClip>("explode05"),
                    LoadAsset<AudioClip>("explode06")
                },
                ParticlePrefab = LoadAsset<GameObject>("GunshipBelly_Explode"),
                DamagePlayer = true,
                DamageAmount = 300f,
                AudioDistanceMultiplier = 17f,
                ExplosionRadius = 20f,
                ExplosionForce = 29942f,
                earRing = false,
            });
            ExplosionLibrary.Instance.RegisterExplosionType("PlasmaBelly_Supersplode", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("land_flavor"),
                },
                ParticlePrefab = LoadAsset<GameObject>("PlasmaBelly_Supersplode"),
                DamagePlayer = true,
                DamageAmount = 9999f,
                AudioDistanceMultiplier = 527f,
                ExplosionRadius = 1200f,
                ExplosionForce = 29942f,
                earRing = false,
            });
            ExplosionLibrary.Instance.RegisterExplosionType("PlasmaBelly_Explode", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("explode00"),
                    LoadAsset<AudioClip>("explode01"),
                    LoadAsset<AudioClip>("explode02"),
                    LoadAsset<AudioClip>("explode03"),
                    LoadAsset<AudioClip>("explode04"),
                    LoadAsset<AudioClip>("explode05"),
                    LoadAsset<AudioClip>("explode06")
                },
                ParticlePrefab = LoadAsset<GameObject>("PlasmaBelly_Explode"),
                DamagePlayer = true,
                DamageAmount = 300f,
                AudioDistanceMultiplier = 17f,
                ExplosionRadius = 20f,
                ExplosionForce = 29942f,
                earRing = false,
            });

            ExplosionLibrary.Instance.RegisterExplosionType("VisualDefault", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("explode3normal"),
                    LoadAsset<AudioClip>("explode4normal"),
                    LoadAsset<AudioClip>("explode5normal"),
                },
                ParticlePrefab = LoadAsset<GameObject>("ExplosionEffect"),
                DamagePlayer = false,
                DamageAmount = 0f,
                doWeDamageAtAllOrAreWeVisible = false,
            });
            ExplosionLibrary.Instance.RegisterExplosionType("VisualGunship", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                   // LoadAsset<AudioClip>("gunship_explode2"),
                    LoadAsset<AudioClip>("explode3normal"),
                    LoadAsset<AudioClip>("explode4normal"),
                    LoadAsset<AudioClip>("explode5normal"),
                },
                ParticlePrefab = LoadAsset<GameObject>("ExplosionEffect"),
                DamagePlayer = false,
                DamageAmount = 0f,
                doWeDamageAtAllOrAreWeVisible = false,
                EffectScale = 1f,
                AudioDistanceMultiplier = 88f,
                AudioVolume = 0.8f,
                RolloffMode = AudioRolloffMode.Linear,
            });
            ExplosionLibrary.Instance.RegisterExplosionType("VisualGunshipDeath", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("gunship_explode2"),
                },
                ParticlePrefab = LoadAsset<GameObject>("ExplosionEffect"),
                DamagePlayer = false,
                DamageAmount = 0f,
                doWeDamageAtAllOrAreWeVisible = false,
                EffectScale = 1.4f,
                AudioDistanceMultiplier = 88f,
                AudioVolume = 1.2f,
                RolloffMode = AudioRolloffMode.Linear,
            });
            ExplosionLibrary.Instance.RegisterExplosionType("combineball", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("energy_sing_explosion2"),
                },
                ParticlePrefab = LoadAsset<GameObject>("CombineBallExplosion_P"),
                DamagePlayer = true,
                AudioVolume = 0.4f,
                EffectScale = 6.5f,
                AudioDistanceMultiplier = 0.4f,
                DamageAmount = 120f,
                ExplosionRadius = 12f,
                ExplosionForce = 8000f,
            });


            ExplosionLibrary.Instance.RegisterExplosionType("Flechette", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("flechette_explode1"),
                    LoadAsset<AudioClip>("flechette_explode2"),
                    LoadAsset<AudioClip>("flechette_explode3"),
                },
                ParticlePrefab = LoadAsset<GameObject>("Flechsplosion"),
                DamagePlayer = true,
                DamageAmount = 90f,
                IsLethal = false,
                earRing = false,
                ExplosionForce = 0, // we dont add any force
            });
            ExplosionLibrary.Instance.RegisterExplosionType("GFlech", new ExplosionLibrary.ExplosionData()
            {
                BoomSFX = new AudioClip[] {
                    LoadAsset<AudioClip>("flechette_explode1"),
                    LoadAsset<AudioClip>("flechette_explode2"),
                    LoadAsset<AudioClip>("flechette_explode3"),
                },
                ParticlePrefab = LoadAsset<GameObject>("GFlechSplosion"),
                DamagePlayer = true,
                DamageAmount = 120f,
                IsLethal = false,
                earRing = false,
                ExplosionForce = 8000f, // we dont add any force
            });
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

            var psvr = PSVR2Lib.Instance;
            psvr.ConnectToPSVR2();
            psvr.OnConnected += Psvr_OnConnected;

            CreditScreen = AssetBundle.LoadAsset<GameObject>("creditScreen");
            IntroScreen = AssetBundle.LoadAsset<GameObject>("introScreen");

            SetupConfiguration();

            vortiGauntShockMat = AssetBundle.LoadAsset<Material>("Chrome_1.bmp 1");

            this.DelayedAction(5f, () => SetupConsoleCommands());
        }

        public void SetupConsoleCommands()
        {
            Action<string, Action<object[]>> registerCommand = (name, action) =>
            {
                GConsole.Instance.RegisterCommand(name, action);
            };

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
            PSVR2Lib.Instance.DisconnectFromPSVR2();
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
        }

        private async Task SetupSoundsManager()
        {
            LoadingScreen.UpdateLoadingText("Setting up sounds manager...");

            string filePath = Path.Combine(Application.streamingAssetsPath, "gphys_game_sounds.txt");
            string url = "https://quantumleapstudios.org/gt_bundles/gphys_game_sounds.txt";

            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }

            HttpClient client = new HttpClient();
            byte[] data = await client.GetByteArrayAsync(url);
            await File.WriteAllBytesAsync(filePath, data);

            SoundsManager.Instance.LoadSoundscripts(filePath);
        }

        private async Task SetupAchievements()
        {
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
            spawnerObj.AddComponent<LambdaCacheSpawner>();
            DontDestroyOnLoad(spawnerObj);
        }

        private async Task SetupSentenceSystem()
        {
            HttpClient httpClient = new HttpClient();
            string sentencesData = await httpClient.GetStringAsync("https://quantumleapstudios.org/gt_bundles/sentences.txt");
            string pathSentences = Path.Combine(Application.persistentDataPath, "sentences.txt");
            await File.WriteAllTextAsync(pathSentences, sentencesData);

            SentencesSystem.CreateInstance();
            SentencesSystem.Instance.LoadSentences(pathSentences);

            await SetupSoundsManager();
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
        /// <summary>
        /// Initialize HeadcrabCanister and HeadcrabCanisterManager systems
        /// </summary>
        public void InitializeCanisterSystem()
        {
            // Load canister assets from bundle
            HeadcrabCanisterPrefab = LoadAsset<GameObject>("HeadcrabCanOfBeans_P");
            CanisterLaunchSound = LoadAsset<AudioClip>("hc_launch");
            CanisterExplosionSound = LoadAsset<AudioClip>("hc_explosion");
            CanisterImpactSound = CanisterExplosionSound;
            CanisterIncomingSound = LoadAsset<AudioClip>("hc_incoming");
            CanisterOpenSound = LoadAsset<AudioClip>("headcrab_canister_open1");
            CanisterAfterLandingSound = LoadAsset<AudioClip>("headcrab_canister_ambient4");
            CanisterExplosionEffect = SmokeExplosion;  // Reuse existing explosion effect
            CanisterSmokeEffect = SmokeExplosion;       // Reuse existing smoke effect
            CanisterTrailEffect = SmokeTrail;           // Reuse existing trail effect
            CanisterSirenSound = CanisterAfterLandingSound;
            CanisterAlarmSound = CanisterAfterLandingSound;

            // Create default launch position
            GameObject launchPosObj = new GameObject("HeadcrabCanisterLaunchPosition");
            CanisterLaunchPosition = launchPosObj.transform;
            CanisterLaunchPosition.position = new Vector3(-300f, 0f, -300f);

            // Initialize static resources for HeadcrabCanister
            HeadcrabCanister.InitializeCanisterResources(
                launch: CanisterLaunchSound,
                impact: CanisterImpactSound,
                explosion: CanisterExplosionSound,
                incoming: CanisterIncomingSound,
                open: CanisterOpenSound,
                afterLanding: CanisterAfterLandingSound,
                explosionEffect: CanisterExplosionEffect,
                smokeEffect: CanisterSmokeEffect,
                trailEffect: CanisterTrailEffect
            );

            // Initialize static resources for HeadcrabCanisterManager
            HeadcrabCanisterManager.InitializeManagerResources(
                canisterPrefab: HeadcrabCanisterPrefab,
                launchPosition: CanisterLaunchPosition,
                flightTime: 8f,
                flightSpeed: 50f,
                siren: CanisterSirenSound,
                alarm: CanisterAlarmSound,
                barrages: CreateDefaultBarrages()
            );

            // Create the manager instance
            GameObject managerObj = new GameObject("HeadcrabCanisterManager");
            managerObj.AddComponent<HeadcrabCanisterManager>();

            Debug.Log("HeadcrabCanister system initialized successfully");
        }

        /// <summary>
        /// Create some default barrage configurations
        /// </summary>
        private List<CanisterBarrage> CreateDefaultBarrages()
        {
            List<CanisterBarrage> barrages = new List<CanisterBarrage>();

            // Small attack barrage
            CanisterBarrage smallAttack = new CanisterBarrage
            {
                barrageId = "small_attack",
                strikeInterval = 1f,
                randomizeOrder = false,
                strikes = new List<CanisterStrike>(),
            };

            // Medium attack barrage
            CanisterBarrage mediumAttack = new CanisterBarrage
            {
                barrageId = "medium_attack",
                strikeInterval = 0.8f,
                randomizeOrder = true,
                strikes = new List<CanisterStrike>()
            };

            // Large attack barrage
            CanisterBarrage largeAttack = new CanisterBarrage
            {
                barrageId = "large_attack",
                strikeInterval = 0.5f,
                randomizeOrder = true,
                strikes = new List<CanisterStrike>()
            };

            barrages.Add(smallAttack);
            barrages.Add(mediumAttack);
            barrages.Add(largeAttack);

            return barrages;
        }

        /// <summary>
        /// Spawn a headcrab canister that launches at the specified target
        /// </summary>
        public GameObject SpawnHeadcrabCanister(Vector3 targetPosition, HeadcrabType headcrabType = HeadcrabType.Normal, int headcrabCount = 4)
        {
            if (HeadcrabCanisterPrefab == null)
            {
                Debug.LogError("HeadcrabCanister prefab is null. Cannot spawn Headcrab Canister.");
                return null;
            }

            GameObject canisterObj = Instantiate(HeadcrabCanisterPrefab, CanisterLaunchPosition.position, Quaternion.identity);
            HeadcrabCanister canister = canisterObj.GetComponent<HeadcrabCanister>();

            if (canister == null)
            {
                canister = canisterObj.AddComponent<HeadcrabCanister>();
            }

            canister.headcrabType = headcrabType;
            canister.headcrabCount = headcrabCount;
            canister.impactPosition = targetPosition;
            canister.launchPosition = CanisterLaunchPosition;

            canister.LaunchCanister();

            createdObjects.Add(canisterObj);
            return canisterObj;
        }

        private async Task SetupDeveloperStatus()
        {
            isDeveloper = await GPhys_Server.IsDeveloperAsync(NetworkSystem.Instance.LocalPlayer.UserId);
            Debug.Log(NetworkSystem.Instance.LocalPlayer.UserId);
            Debug.Log($"Is developer: {isDeveloper}");
            Debug.Log($"Is player on Steam: {playerOnSteam}");
        }

        private async Task FinalizeInitialization()
        {
            LoadingScreen.UpdateLoadingText("Finalizing initialization...");

            await Task.Delay(2000);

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
            // GLua.Instance.Init();
        }

        public void TestGLua()
        {
            Debug.Log("we worked!");
        }

        private void SetupConfigurationParser()
        {
            string configPath = Path.Combine(Paths.ConfigPath, "Steve.GPhys.cfg");
            configParser = new CFGParser(configPath);
        }

        private void LoadAudioSettings()
        {
            if (File.Exists("config.bin"))
            {
                Config cfg = EmbeddableCF.Load();
                SetMasterVolume(cfg.MasterVolume);
                SetVolume("SoundVolume", cfg.SoundVolume);
                SetVolume("MusicVolume", cfg.MusicVolume);
                SetVolume("HEVVolume", cfg.HEVVolume);
            }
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
        }

        public T LoadAsset<T>(string name) where T : UnityEngine.Object => AssetBundle.LoadAsset<T>(name);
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


        public Dictionary<string, string> spawnableNames = new Dictionary<string, string>(8)
        {
            { "Template", "Template" },
            { "Barrel_P", "Barrel" },
            { "TungstenCube", "Tungsten Cube" },
            { "DisplacementCube_P", "Displacement Cube" },
            { "Camera_P", "Camera" },
            { "Doll_P", "Doll" },
            { "Flunkug_P", "Flunkug" },
            { "HotAirBalloon_P", "Hot Air Balloon" },
            { "LightTube_P", "Light Tube" },
            { "MotionSensor_P", "Motion Sensor" },
            { "OilDrum_P", "Oil Drum" },
            { "Rocket01_P", "Rocket" },
            { "Torch_P", "Torch" },
            { "Torpedo_P", "Torpedo" },
            { "Train_P", "Train" },
            { "Wheel_P", "Wheel" },
            { "Wheel2_P", "Wheel 2" },
            { "Button01_P", "Button 1" },
            { "Button02_P", "Button 2" },
            { "Button03_P", "Button 3" },
            { "Button04_P", "Button 4" },
            { "Button05_P", "Button 5" },
            { "Button06_P", "Button 6" },
            { "Button07_P", "Button 7" },
            { "Burger_P", "Burger" },
            { "Hotdog_P", "Hotdog" },
            { "Chair_Airboat", "Airboat Chair" },
            { "Chair_Arm", "Arm Chair" },
            { "Chair_Buggy", "Buggy Chair" },
            { "Chair_Jalopy", "Jalopy Chair" },
            { "Chair_Office", "Office Chair" },
            { "Chair_Office2", "Office Chair 2" },
            { "Chair_Plastic", "Plastic Chair" },
            { "Chair_Wood", "Wood Chair" }
        };

        public void LoadPrefabs()
        {
            PhysicPrefabs.Add(LoadAsset<GameObject>("Template"));
            PhysicPrefabs.Add(LoadAsset<GameObject>("Barrel_P"));
            PhysicPrefabs.Add(LoadAsset<GameObject>("TungstenCube"));
            PhysicPrefabs.Add(LoadAsset<GameObject>("DisplacementCube_P"));
            PhysicPrefabs.AddRange(new GameObject[] {
                // Regular Props
                LoadAsset<GameObject>("Camera_P"),
                LoadAsset<GameObject>("Doll_P"),
                LoadAsset<GameObject>("Flunkug_P"),
                LoadAsset<GameObject>("HotAirBalloon_P"),
                LoadAsset<GameObject>("LightTube_P"),
                LoadAsset<GameObject>("MotionSensor_P"),
                LoadAsset<GameObject>("OilDrum_P"),
                LoadAsset<GameObject>("Rocket01_P"),
                LoadAsset<GameObject>("Torch_P"),
                LoadAsset<GameObject>("Torpedo_P"), // explosive! index: 13
                LoadAsset<GameObject>("Train_P"),
                LoadAsset<GameObject>("Wheel_P"),
                LoadAsset<GameObject>("Wheel2_P"),

                // Buttons ( 17 - 23 )
                LoadAsset<GameObject>("Button01_P"),
                LoadAsset<GameObject>("Button02_P"),
                LoadAsset<GameObject>("Button03_P"),
                LoadAsset<GameObject>("Button04_P"),
                LoadAsset<GameObject>("Button05_P"),
                LoadAsset<GameObject>("Button06_P"),
                LoadAsset<GameObject>("Button07_P"),

                // Food
                LoadAsset<GameObject>("Burger_P"),
                LoadAsset<GameObject>("Hotdog_P"),

                // Chairs (sitting soon), ( 26 - 33 )
                LoadAsset<GameObject>("Chair_Airboat"),
                LoadAsset<GameObject>("Chair_Arm"),
                LoadAsset<GameObject>("Chair_Buggy"),
                LoadAsset<GameObject>("Chair_Jalopy"),
                LoadAsset<GameObject>("Chair_Office"),
                LoadAsset<GameObject>("Chair_Office2"),
                LoadAsset<GameObject>("Chair_Plastic"),
                LoadAsset<GameObject>("Chair_Wood"),
            });
            PhysGunPrefab = LoadAsset<GameObject>("PhysGun_P");
            GravGunPrefab = LoadAsset<GameObject>("GravGun_P");
            BombPrefab = LoadAsset<GameObject>("Bomb_P");
            ChopperBomb = LoadAsset<GameObject>("HelicopterBomb_P");
            CommentaryNodePrefab = LoadAsset<GameObject>("CommentaryNode_P");
            highlightCommentary = LoadAsset<Material>("speech_info");
            nonHighlightCommentary = LoadAsset<Material>("speech_info_off");
            RotorWash = LoadAsset<GameObject>("RotorWash_P");
            BombOff = LoadAsset<Texture2D>("helicopter_bomb_off01");
            BombOn = LoadAsset<Texture2D>("helicopter_bomb01");
            ToolGunPrefab = LoadAsset<GameObject>("ToolGun_P");
            HeadcrabPrefab = LoadAsset<GameObject>("Headcrab_P");
            HeadcrabSlowPrefab = LoadAsset<GameObject>("SlowHeadcrab_P");
            HeadcrabPoisionPrefab = LoadAsset<GameObject>("PoisonHeadcrab_P");
            HeadcrabBabyPrefab = LoadAsset<GameObject>("BabyHeadcrab_P");           // used by gonarch but is spawnable by toolgun
            HoundeyePrefab = LoadAsset<GameObject>("Houndeye_P");
            HotDogHoundeyePrefab = LoadAsset<GameObject>("Hoteye_P");               // houndeye with a hotdog costume, adorable (or a suicidal houndeye)
            KnockbackHoundeyePrefab = LoadAsset<GameObject>("KnockbackHoundeye_P"); // idk
            StarvedHoundeyePrefab = LoadAsset<GameObject>("StarvedHoundeye_P");     // skinny houndeye, someone should've fed him, he looks like he needs food badly
            BullsquidPrefab = LoadAsset<GameObject>("Bullsquid_P");
            HawkTuahPrefab = LoadAsset<GameObject>("HawkTuah_P");                   // used by bullsquid for acid spit, not for toolgun or all prefabs
            AirboatPrefab = LoadAsset<GameObject>("Airboat_P");
            LavaPrefab = LoadAsset<GameObject>("RisingLava_P");
            petRockPrefab = LoadAsset<GameObject>("PetRock_P");
            ScoutCarPrefab = LoadAsset<GameObject>("ScoutCar_P");
            PistolPrefab = LoadAsset<GameObject>("Pistol_P");
            NPCPistolPrefab = LoadAsset<GameObject>("NPCPistol_P");
            BulletHolePrefab = LoadAsset<GameObject>("GunshotHole_P");
            BulletHoleBloodPrefab = LoadAsset<GameObject>("GunshotHole_P");
            SCP173Prefab = LoadAsset<GameObject>("SCP173_P");
            SCP096Prefab = LoadAsset<GameObject>("SCP096_P");
            MagnetPrefab = LoadAsset<GameObject>("Magnet_P");
            StasisCannonPrefab = LoadAsset<GameObject>("StasisCannonGun_P");
            RocketLauncherPrefab = LoadAsset<GameObject>("RocketLauncher_P");
            CumLauncherPrefab = LoadAsset<GameObject>("CumLauncher_P");
            RocketProjectilePrefab = LoadAsset<GameObject>("RocketProjectile_P");
            BarnaclePrefab = LoadAsset<GameObject>("ClassicBarnacle_P");
            GunShipPrefab = LoadAsset<GameObject>("Gunship_P");
            PlasmaGunShipPrefab = LoadAsset<GameObject>("PlasmaGunship_P");
            Classic_StriderPrefab = LoadAsset<GameObject>("ClassicStrider_P");
            StriderPrefab = LoadAsset<GameObject>("Strider_P");
            JalopyPrefab = LoadAsset<GameObject>("Jalopy_P");
            APCPrefab = LoadAsset<GameObject>("APC_P");
            GonarchPrefab = LoadAsset<GameObject>("Gonarch_P");
            GonarchFootParticlePrefab = LoadAsset<GameObject>("GonarchStep_P");
            mortarPrefab = LoadAsset<GameObject>("Mortar_P");                       // looks ass tbh
            mortarBoomPrefab = LoadAsset<GameObject>("MortarBoom_P");
            NihilanthPrefab = LoadAsset<GameObject>("Nihilanth_P");
            energyBallPrefab = LoadAsset<GameObject>("EnergyBall_P");
            ScientistPrefab = LoadAsset<GameObject>("Scientist_P");
            CityScannerPrefab = LoadAsset<GameObject>("CityScanner_P");
            ShieldScannerPrefab = LoadAsset<GameObject>("ShieldScanner_P");
            ManHackPrefab = LoadAsset<GameObject>("ManHack_P");
            AntlionPrefab = LoadAsset<GameObject>("Antlion_P");
            AntlionWorkerPrefab = LoadAsset<GameObject>("AntlionWorker_P");
            // 7 skins
            antlionSkins = new Material[] {
                LoadAsset<Material>("antlion_high"),
                LoadAsset<Material>("antlion_high_alt 1"),
                LoadAsset<Material>("antlion_high_alt 2"),
                LoadAsset<Material>("antlion_high_alt 3"),
                LoadAsset<Material>("antlion_high_alt 4"),
                LoadAsset<Material>("antlion_high_alt 5"),
                LoadAsset<Material>("antlion_high_alt 6"),
                LoadAsset<Material>("antlion_high_alt 7"),
            };
            AntlionGuardPrefab = LoadAsset<GameObject>("AntlionGuard_P");
            BarneyCalhounPrefab = LoadAsset<GameObject>("Barney_P");
            bloodPrefab = LoadAsset<GameObject>("BloodShot_P");
            BulletHoleBloodPrefab = bloodPrefab;
            TurretPrefab = LoadAsset<GameObject>("Turret_P");
            MiniTurretPrefab = LoadAsset<GameObject>("MiniTurret_P");
            SentryPrefab = LoadAsset<GameObject>("Sentry_P");
            MantaPrefab = LoadAsset<GameObject>("Manta_P");
            BoidPrefab = LoadAsset<GameObject>("Boid_P");
            XenTreePrefab = LoadAsset<GameObject>("XenTree_P");
            GargauntuaPrefab = LoadAsset<GameObject>("Gargantua_P");
            CrowbarPrefab = LoadAsset<GameObject>("Crowbar_P");
            RollerMinePrefab = LoadAsset<GameObject>("RollerMine_P");
            XenPlantLightPrefab = LoadAsset<GameObject>("XenPlantLight_P");
            XenSporePrefab = LoadAsset<GameObject>("XenSpore_P");
            XenSporeSmallPrefab = LoadAsset<GameObject>("XenSporeSmall_P");
            XenSporeMediumPrefab = LoadAsset<GameObject>("XenSporeMedium_P");
            XenSporeCloudPrefab = LoadAsset<GameObject>("XenSporeCloud_P");
            PlanePrefab = LoadAsset<GameObject>("Plane_P");
            VortigauntPrefab = LoadAsset<GameObject>("Vortigaunt_P");
            VortiGauntChargeEffect = LoadAsset<GameObject>("ChargeEffectVorti_P");
            VortiGauntZapEffect = LoadAsset<GameObject>("ZapEffectVorti_P");
            TauCannonPrefab = LoadAsset<GameObject>("TauCannon_P");
            AlienGruntPrefab = LoadAsset<GameObject>("AlienGrunt_P");
            aGruntPrefab = LoadAsset<Material>("agrunt_muzzleflash") != null ? LoadAsset<GameObject>("AGrunt_P") : null;
            HornetPrefab = LoadAsset<GameObject>("Hornet_P");
            AlienControllerprefab = LoadAsset<GameObject>("AlienController_P");
            controllerPrefab = LoadAsset<Material>("Controller Energy Sprite") != null ? LoadAsset<GameObject>("Controller_P") : null;
            ACenergyBallPrefab = LoadAsset<GameObject>("EnergyOrb_P");
            ACheadBallPrefab = LoadAsset<GameObject>("EnergyHeadOrb_P");
            LongJumpModel = LoadAsset<GameObject>("HEVLongJump_P");
            ZombiePrefab = LoadAsset<GameObject>("Zombie_P");
            ZombieHEVPrefab = LoadAsset<GameObject>("HEVZombie_P");
            IchthyosaurPrefab = LoadAsset<GameObject>("Ichthyosaur_P");
            LeechPrefab = LoadAsset<GameObject>("Leech_P");
            ProtozoanPrefab = LoadAsset<GameObject>("Protozoan_P");
            ChumtoadPrefab = LoadAsset<GameObject>("Chumtoad_P");
            TentaclePrefab = LoadAsset<GameObject>("Tentacle_P");
            SnarkPrefab = LoadAsset<GameObject>("Snark_P");
            SnarkNestPrefab = LoadAsset<GameObject>("SnarkNest_P");
            BugPrefab = LoadAsset<GameObject>("Bug_P");
            HairPrefab = LoadAsset<GameObject>("Hair_P");
            BatteryPrefab = LoadAsset<GameObject>("Battery_P");
            humanGruntPrefab = LoadAsset<GameObject>("HumanGrunt_P");
            hGruntPrefab = LoadAsset<GameObject>("HGrunt_P");
            hassasinPrefab = LoadAsset<GameObject>("Hassasin_P");
            GrenadePrefab = LoadAsset<GameObject>("Grenade_P");
            SMGGrenadePrefab = LoadAsset<GameObject>("AR2Grenade_P");
            PitdronePrefab = LoadAsset<GameObject>("PitDrone_P");
            Pitdrone.spikeProjectilePrefab = LoadAsset<GameObject>("PitdroneHorn_P");
            ShockRoachPrefab = LoadAsset<GameObject>("ShockRoach_P");
            VortigorePrefab = LoadAsset<GameObject>("Vortigore_P");
            BabyVortigorePrefab = LoadAsset<GameObject>("VortigoreBaby_P");
            Vortigore.electricBallPrefab = LoadAsset<GameObject>("VortigoreProjectile_P");
            Vortigore.electricBallExplosionPrefab = LoadAsset<GameObject>("VortigoreProjectileBoom_P");
            ShockTrooperPrefab = LoadAsset<GameObject>("ShockTrooper_P");
            ShockTrooper.sporeGrenadePrefab = LoadAsset<GameObject>("SporeGrenade_P");
            ShockTrooper.sporeGrenadePrefabBoom = LoadAsset<GameObject>("SporeGrenadeBoom_P");
            ShockTrooper.shockBeamPrefab = LoadAsset<GameObject>("ShockProjectile_P");
            ShockTrooper.shockBeamPrefabBoom = LoadAsset<GameObject>("ShockProjectileBoom_P");
            SpritePrefab = LoadAsset<GameObject>("Sprite_P");
            PitwormPrefab = LoadAsset<GameObject>("Pitworm_P");                     // finally! an npc that DOESNT need a ragdoll counterpart! or any static props for that matter!
            GenewormPrefab = LoadAsset<GameObject>("Geneworm_P");
            GenewormbothEyesOpen = LoadAsset<Texture2D>("geneworm_eye1");
            GenewormbothEyesClosed = LoadAsset<Texture2D>("geneworm_eye4");
            GenewormleftEyeClosed = LoadAsset<Texture2D>("geneworm_lefteyeclosed");
            GenewormrightEyeClosed = LoadAsset<Texture2D>("geneworm_righteyeclosed");
            Geneworm.biotoxinProjectilePrefab = LoadAsset<GameObject>("BiotoxinProjectile_P");
            RoachPrefab = LoadAsset<GameObject>("Roach_P");
            ControlSpherePrefab = LoadAsset<GameObject>("ControlSphere_P");
            ExplosionEffect = LoadAsset<GameObject>("ExplosionEffect");
            SmokeExplosion = LoadAsset<GameObject>("SmokeBoom_P");
            SmokeTrail = LoadAsset<GameObject>("SmokeTrail_P");
            SmokeSteam = LoadAsset<GameObject>("Smoking_P");
            ArcherPrefab = LoadAsset<GameObject>("Archer_P");
            ApacheClassicPrefab = LoadAsset<GameObject>("ClassicApache_P");
            ApachePrefab = LoadAsset<GameObject>("Apache_P");
            ApacheRocketPrefab = LoadAsset<GameObject>("ApacheMissile_P");
            ClassicApache.RocketPrefab = ApacheRocketPrefab;
            Types.Objects.Vehicles.Apache.RocketPrefab = ApacheRocketPrefab;
            OspreyPrefab = LoadAsset<GameObject>("Osprey_P");
            DefaultProjectile = LoadAsset<GameObject>("DefaultProjectile");
            DefaultProjectile_Hit = LoadAsset<GameObject>("DefaultProjectile_Impact");
            GunshipMachineProjectile = LoadAsset<GameObject>("GunshipMachine");
            GunshipMachineProjectile_Hit = LoadAsset<GameObject>("GunshipMachine_Impact");
            GunshipMachineProjectile_FleshHit = LoadAsset<GameObject>("GunshipMachine_FleshImpact");
            HunterFlechetteProjectile = LoadAsset<GameObject>("FlechetteProjectile");
            ChainGunProjectile = LoadAsset<GameObject>("ChopperMachine");
            ChainGunProjectile_Hit = LoadAsset<GameObject>("ChainGunProjectile_Impact");
            ChopperProjectile = LoadAsset<GameObject>("ChopperMachine");
            ChopperProjectile_Hit = LoadAsset<GameObject>("ChopperMachine_Impact");
            AttackChopperPrefab = LoadAsset<GameObject>("HunterChopper_P");
            FriendlyAttackChopperPrefab = LoadAsset<GameObject>("LambdaHunterChopper_P");
            Ka12Prefab = LoadAsset<GameObject>("Ka27_P");
            HunterPrefab = LoadAsset<GameObject>("Hunter_P");
            MiniStriderPrefab = LoadAsset<GameObject>("MiniStrider_P");
            LambdaCachePrefab = LoadAsset<GameObject>("LambdaCache_P");
            BluePortalPrefab = LoadAsset<GameObject>("Portal_P");
            OrangePortalPrefab = LoadAsset<GameObject>("Orange_Portal_P");
            DropshipPrefab = LoadAsset<GameObject>("Dropship_P");
            OralDropshipPrefab = LoadAsset<GameObject>("OralShip_P");
            DropshipContainerPrefab = LoadAsset<GameObject>("Cargo_P");
            MetrocopPrefab = LoadAsset<GameObject>("Metrocop_P");
            SMGPrefab = LoadAsset<GameObject>("SMG_P");
            CombineBallPrefab = LoadAsset<GameObject>("Comball_P");
            AR2Prefab = LoadAsset<GameObject>("AR2_P");
            StriderBusterPrefab = LoadAsset<GameObject>("StriderBuster_P");
            HopperMinePrefab = LoadAsset<GameObject>("CombineMine_P");
            FloorTurretPrefab = LoadAsset<GameObject>("FloorTurret_P");
            Door01Prefab = LoadAsset<GameObject>("Door_P");
            StalkerPrefab = LoadAsset<GameObject>("Stalker_P");
            ThumperPrefab = LoadAsset<GameObject>("Thumper_P");
            MissileDefensePrefab = LoadAsset<GameObject>("MissileDefense_P");
            CrabSynthPrefab = LoadAsset<GameObject>("CrabSynth_P");
            MortarSynthPrefab = LoadAsset<GameObject>("MortarSynth_P");
            BigMamaPrefab = LoadAsset<GameObject>("BigMama_P");
            DogPrefab = LoadAsset<GameObject>("Dog_P");
            BalloonPrefabs = new GameObject[]
            {
                LoadAsset<GameObject>("Balloon_Classic_P"),
                LoadAsset<GameObject>("Balloon_Heart_P"),
                LoadAsset<GameObject>("Balloon_Star_P"),
                LoadAsset<GameObject>("Balloon_Dog_P"),
                LoadAsset<GameObject>("Balloon_GMan_P"),
                LoadAsset<GameObject>("Balloon_Mossman_P"),
            };

            #region Ragdoll Counterparts (not spawnable)

            ScientistCounterpart = LoadAsset<GameObject>("ScientistRagdoll_P");
            SlowHeadcrabCounterpart = LoadAsset<GameObject>("SlowHeadcrabRagdoll_P");
            BarneyCalhounCounterpart = LoadAsset<GameObject>("BarneyCalhounRagdoll_P");
            HassasinCounterpart = LoadAsset<GameObject>("HassasinRagdoll_P");
            HeadcrabCounterpart = LoadAsset<GameObject>("HeadcrabRagdoll_P");
            PoisonHeadcrabCounterpart = LoadAsset<GameObject>("PoisonHeadcrabRagdoll_P");
            BabyHeadcrabCounterpart = LoadAsset<GameObject>("BabyHeadcrabRagdoll_P");
            HoundeyeCounterpart = LoadAsset<GameObject>("HoundeyeRagdoll_P");
            KBHoundeyeCounterpart = LoadAsset<GameObject>("KnockbackHoundeyeRagdoll_P");
            BullsquidCounterpart = LoadAsset<GameObject>("BullsquidRagdoll_P");
            AntlionCounterpart = LoadAsset<GameObject>("AntlionRagdoll_P");
            ZombieCounterpart = LoadAsset<GameObject>("ZombieRagdoll_P");
            HEVZombieCounterpart = LoadAsset<GameObject>("HEVZombieRagdoll_P");
            VortigauntCounterpart = LoadAsset<GameObject>("VortigauntRagdoll_P");
            HumanGruntCounterpart = LoadAsset<GameObject>("HumanGruntRagdoll_P");
            StriderCounterpart = LoadAsset<GameObject>("StriderRagdoll_P");
            HunterCounterpart = LoadAsset<GameObject>("HunterRagdoll_P");
            PitdroneCounterpart = LoadAsset<GameObject>("PitdroneRagdoll_P");
            ShockRoachCounterpart = LoadAsset<GameObject>("ShockRoachRagdoll_P");
            VortigoreCounterpart = LoadAsset<GameObject>("VortigoreRagdoll_P");
            BabyVortigoreCounterpart = LoadAsset<GameObject>("VortigoreBabyRagdoll_P");
            ShockTrooperCounterpart = LoadAsset<GameObject>("ShockTrooperRagdoll_P");
            GunShipCounterpart = LoadAsset<GameObject>("GunshipRagdoll_P");

            #endregion Ragdoll Counterparts (not spawnable)

            BloodSystem.BloodPrefab = bloodPrefab;
            DecalSystem.bulletHolePrefab = BulletHolePrefab;
            DecalSystem.bulletHoleBloodPrefab = BulletHoleBloodPrefab;

            AssignGPhysObjects();

            TeleporterPrefab = LoadAsset<GameObject>("Teleporter_P");
            TPTPrtedPrefab = LoadAsset<GameObject>("TeleporterTeleported_P");

            SnarkNest.explosionEffect = LoadAsset<ParticleSystem>("Snark GutSplash");
        }
        private readonly ImageDownloadQueue imageDownloads = new();

        public void EnqueueImageDownload(string url, Action<Texture2D> callback, int maxRetries = int.MaxValue) =>
            imageDownloads.Enqueue(this, url, callback, maxRetries);

        public void AssignGPhysObjects()
        {
            GPhysObject CreateGPhysObject(GameObject prefab, Action<Vector3, Quaternion> onSpawn, GPhysObject.Data data, Func<Vector3, Quaternion, GameObject> spawnFunc, Action<Vector3> raycastedSpawn = null, string textureURL = null)
            {
                var gphysObj = new GPhysObject();
                gphysObj.Prefab = prefab;
                gphysObj.SpawnAction = onSpawn;
                gphysObj.RaycastedSpawnAction = raycastedSpawn;
                gphysObj.SpawnFunc = spawnFunc;
                gphysObj.Info = data;
                if (textureURL != null)
                {
                    imageDownloads.Enqueue(this, textureURL, texture =>
                    {
                        if (gphysObj.Icon == null && texture != null) gphysObj.Icon = texture;
                        gphysObj.Icon = texture;
                    }, maxRetries: 256, maxDimension: 256);
                    gphysObj.ReloadIconFunc = onComplete =>
                        imageDownloads.Enqueue(this, textureURL, texture =>
                        {
                            if (gphysObj.Icon == null && texture != null) gphysObj.Icon = texture;
                            onComplete?.Invoke(gphysObj.Icon);
                        }, maxRetries: 256, maxDimension: 256);
                }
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
                                ObjectType = "Props"
                            },
                            (pos, rot) => SpawnPhysicObject(p, pos, rot)
                        )
                    )
                );

            allPrefabs.Add(CreateGPhysObject(
                BatteryPrefab,
                (pos, rot) => SpawnBattery(pos + new Vector3(0, 2, 2), rot),
                new GPhysObject.Data { NickName = "Battery", ObjectType = "Props" },
                (pos, rot) => SpawnBattery(pos + new Vector3(0, 2, 2), rot)
            , null, "https://quantumleapstudios.org/gt_bundles/spawnable/Battery.png"));

            //allPrefabs.Add(CreateGPhysObject(BluePortalPrefab, (pos, rot) => SpawnPortal(pos, rot), new GPhysObject.Data { NickName = "Portal", ObjectType = "Phys Objects" }, (pos, rot) => SpawnPortal(pos, rot), (pos) => SpawnPortal(pos, Quaternion.identity)));
            allPrefabs.Add(CreateGPhysObject(Door01Prefab, (pos, rot) => SpawnDoor(pos, rot), new GPhysObject.Data { NickName = "Door01", ObjectType = "Phys Objects" }, (pos, rot) => SpawnDoor(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Door.png"));
            allPrefabs.Add(CreateGPhysObject(ThumperPrefab, (pos, rot) => SpawnThumper(pos, rot), new GPhysObject.Data { NickName = "Thumper", ObjectType = "Phys Objects" }, (pos, rot) => SpawnThumper(pos, rot).gameObject, (pos) => TrySpawnThumper(pos, Quaternion.identity), "https://quantumleapstudios.org/gt_bundles/spawnable/Thumper.png"));
            // Weapons
            /* allPrefabs.Add(CreateGPhysObject(PhysGunPrefab, (pos, rot) => SpawnPhysGun(pos, rot), new GPhysObject.Data { NickName = "PhysGun", ObjectType = "Weapons" }, (pos, rot) => SpawnGravGun(pos, rot)));
             allPrefabs.Add(CreateGPhysObject(GravGunPrefab, (pos, rot) => SpawnGravGun(pos, rot), new GPhysObject.Data { NickName = "GravGun", ObjectType = "Weapons" }, (pos, rot) => SpawnGravGun(pos, rot)));
             allPrefabs.Add(CreateGPhysObject(ToolGunPrefab, (pos, rot) => SpawnToolGun(pos, rot), new GPhysObject.Data { NickName = "ToolGun", ObjectType = "Weapons" }, (pos, rot) => SpawnToolGun(pos, rot)));
             */
            allPrefabs.Add(CreateGPhysObject(BombPrefab, (pos, rot) => SpawnBomb(pos, rot), new GPhysObject.Data { NickName = "Bomb", ObjectType = "Weapons" }, (pos, rot) => SpawnBomb(pos, rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Bomb.png"));
            allPrefabs.Add(CreateGPhysObject(ChopperBomb, (pos, rot) => SpawnHelicopterBomb(pos, rot), new GPhysObject.Data { NickName = "Chopper Bomb", ObjectType = "Weapons" }, (pos, rot) => SpawnHelicopterBomb(pos, rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Chopper%20Bomb.png"));
            /*allPrefabs.Add(CreateGPhysObject(PistolPrefab, (pos, rot) => SpawnPistol(pos, rot), new GPhysObject.Data { NickName = "Pistol", ObjectType = "Weapons" }, (pos, rot) => SpawnPistol(pos, rot)));
            allPrefabs.Add(CreateGPhysObject(RocketLauncherPrefab, (pos, rot) => SpawnRocketLauncher(pos, rot), new GPhysObject.Data { NickName = "RocketLauncher", ObjectType = "Weapons" }, (pos, rot) => SpawnRocketLauncher(pos, rot)));
            allPrefabs.Add(CreateGPhysObject(CumLauncherPrefab, (pos, rot) => SpawnRocketLauncher(pos, rot, RocketType.Mortar), new GPhysObject.Data { NickName = "MortarLauncher", ObjectType = "Weapons" }, (pos, rot) => SpawnRocketLauncher(pos, rot, RocketType.Mortar)));
            allPrefabs.Add(CreateGPhysObject(StasisCannonPrefab, (pos, rot) => SpawnStasisCannon(pos, rot), new GPhysObject.Data { NickName = "StasisCannon", ObjectType = "Weapons" }, (pos, rot) => SpawnStasisCannon(pos, rot)));
                        allPrefabs.Add(CreateGPhysObject(CrowbarPrefab, (pos, rot) => SpawnCrowbar(pos, rot), new GPhysObject.Data { NickName = "Crowbar", ObjectType = "Weapons" }, (pos, rot) => SpawnCrowbar(pos, rot)));
            allPrefabs.Add(CreateGPhysObject(TauCannonPrefab, (pos, rot) => SpawnTauCannon(pos, rot), new GPhysObject.Data { NickName = "Tau Cannon", ObjectType = "Weapons" }, (pos, rot) => SpawnTauCannon(pos, rot)));
            */
            allPrefabs.Add(CreateGPhysObject(LongJumpModel, (pos, rot) => SpawnHEVLongJumpModule(pos + new Vector3(0, 3, 5), rot), new GPhysObject.Data { NickName = "HEV Long Jump Module", ObjectType = "Weapons" }, (pos, rot) => SpawnHEVLongJumpModule(pos + new Vector3(0, 3, 5), rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Long%20Jump%20Module.png"));
            // allPrefabs.Add(CreateGPhysObject(displacerCannonObject, (pos, rot) => SpawnDisplacerCannon(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Displacer Cannon", ObjectType = "Weapons" }, (pos, rot) => SpawnDisplacerCannon(pos + new Vector3(0, 2, 0), rot)));
            //smg
            // allPrefabs.Add(CreateGPhysObject(SMGPrefab, (pos, rot) => SpawnSMG(pos, rot), new GPhysObject.Data { NickName = "SMG", ObjectType = "Weapons" }, (pos, rot) => SpawnSMG(pos, rot)));
            allPrefabs.Add(CreateGPhysObject(
                CombineBallPrefab,
                (pos, rot) => SpawnCombineBall(pos, rot, Vector3.zero),
                new GPhysObject.Data { NickName = "Combine Ball", ObjectType = "Weapons" },
                (pos, rot) => SpawnCombineBall(pos, rot, Vector3.zero).gameObject,
                null,
                "https://quantumleapstudios.org/gt_bundles/spawnable/Combine%20Ball.png"
            ));
            allPrefabs.Add(CreateGPhysObject(MagnetPrefab, (pos, rot) => SpawnMagnet(pos + new Vector3(0, 8.6f, 0), rot), new GPhysObject.Data { NickName = "Magnet", ObjectType = "Weapons" }, (pos, rot) => SpawnMagnet(pos + new Vector3(0, 8.6f, 0), rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Magnet.png"));
            // ar2
            /* allPrefabs.Add(CreateGPhysObject(
                 AR2Prefab,
                 (pos, rot) => SpawnAR2(pos, rot),
                 new GPhysObject.Data { NickName = "AR2", ObjectType = "Weapons" },
                 (pos, rot) => SpawnAR2(pos, rot)
             ));*/
            allPrefabs.Add(CreateGPhysObject(
                StriderBusterPrefab,
                (pos, rot) => SpawnStriderBuster(pos, rot),
                new GPhysObject.Data { NickName = "Strider Buster", ObjectType = "Weapons" },
                (pos, rot) => SpawnStriderBuster(pos, rot).gameObject,
                null,
                "https://quantumleapstudios.org/gt_bundles/spawnable/Strider%20Buster.png"
            ));


            // Entities
            allPrefabs.Add(CreateGPhysObject(HeadcrabPrefab, (pos, rot) => SpawnHeadcrab(pos, rot), new GPhysObject.Data { NickName = "Fast Headcrab", ObjectType = "Xen" }, (pos, rot) => SpawnHeadcrab(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Fast%20Headcrab.png"));
            allPrefabs.Add(CreateGPhysObject(HeadcrabSlowPrefab, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Normal), new GPhysObject.Data { NickName = "Headcrab", ObjectType = "Xen" }, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Normal).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Headcrab.png"));
            allPrefabs.Add(CreateGPhysObject(HeadcrabPoisionPrefab, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Poison), new GPhysObject.Data { NickName = "Poison Headcrab", ObjectType = "Xen" }, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Poison).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Poison%20Headcrab.png"));
            allPrefabs.Add(CreateGPhysObject(HeadcrabBabyPrefab, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Baby), new GPhysObject.Data { NickName = "Baby Headcrab", ObjectType = "Xen" }, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Baby).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Baby%20Headcrab.png"));
            allPrefabs.Add(CreateGPhysObject(HoundeyePrefab, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Normal), new GPhysObject.Data { NickName = "Houndeye", ObjectType = "Xen" }, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Normal).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Houndeye.png"));
            allPrefabs.Add(CreateGPhysObject(HotDogHoundeyePrefab, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Suicidal), new GPhysObject.Data { NickName = "Hoteye", ObjectType = "Xen" }, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Suicidal).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Hoteye.png"));
            allPrefabs.Add(CreateGPhysObject(KnockbackHoundeyePrefab, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Knockback), new GPhysObject.Data { NickName = "Knockback Houndeye", ObjectType = "Xen" }, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Knockback).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Knockback%20Houndeye.png"));
            allPrefabs.Add(CreateGPhysObject(StarvedHoundeyePrefab, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Starved), new GPhysObject.Data { NickName = "Starved Houndeye", ObjectType = "Xen" }, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Starved).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Starved%20Houndeye.png"));
            allPrefabs.Add(CreateGPhysObject(BullsquidPrefab, (pos, rot) => SpawnBullSquid(pos, rot), new GPhysObject.Data { NickName = "BullSquid", ObjectType = "Xen" }, (pos, rot) => SpawnBullSquid(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Bullsquid.png"));
            allPrefabs.Add(CreateGPhysObject(petRockPrefab, (pos, rot) => SpawnPetRock(pos, rot), new GPhysObject.Data { NickName = "PetRock", ObjectType = "Xen" }, (pos, rot) => SpawnPetRock(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Pet%20Rock.png"));
            allPrefabs.Add(CreateGPhysObject(BarnaclePrefab, (pos, rot) => SpawnBarnacle(pos, rot, BarnacleType.Default), new GPhysObject.Data { NickName = "Barnacle", ObjectType = "Xen" }, (pos, rot) => SpawnBarnacle(pos, rot, BarnacleType.Default).gameObject, (pos) => TrySpawnBarnacle(pos), "https://quantumleapstudios.org/gt_bundles/spawnable/Barnacle.png"));
            // allPrefabs.Add(CreateGPhysObject(SCP173Prefab, (pos, rot) => SpawnSCP173(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "SCP173", ObjectType = "Xen" }, (pos, rot) => SpawnSCP173(pos + new Vector3(0, 0, 3), rot)));
            // allPrefabs.Add(CreateGPhysObject(SCP096Prefab, (pos, rot) => SpawnSCP096(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "SCP096", ObjectType = "Xen" }, (pos, rot) => SpawnSCP096(pos + new Vector3(0, 0, 3), rot)));
            allPrefabs.Add(CreateGPhysObject(GunShipPrefab, (pos, rot) => SpawnGunship(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "GunShip", ObjectType = "Combine" }, (pos, rot) => SpawnGunship(pos + new Vector3(0, 12, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Gunship.png"));
            allPrefabs.Add(CreateGPhysObject(PlasmaGunShipPrefab, (pos, rot) => SpawnPlasmaGunship(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Plasma GunShip", ObjectType = "Combine" }, (pos, rot) => SpawnPlasmaGunship(pos + new Vector3(0, 12, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Plasma%20Gunship.png"));
            allPrefabs.Add(CreateGPhysObject(StriderPrefab, (pos, rot) => SpawnStrider(pos + new Vector3(0, 7, 0), rot), new GPhysObject.Data { NickName = "Strider", ObjectType = "Combine" }, (pos, rot) => SpawnStrider(pos + new Vector3(0, 7, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Strider.png"));
            allPrefabs.Add(CreateGPhysObject(StriderPrefab, (pos, rot) => SpawnStrider(pos + new Vector3(0, 7, 0), rot, true), new GPhysObject.Data { NickName = "Strider (Agressive)", ObjectType = "Combine" }, (pos, rot) => SpawnStrider(pos + new Vector3(0, 7, 0), rot, true).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Strider.png"));
            allPrefabs.Add(CreateGPhysObject(GonarchPrefab, (pos, rot) => SpawnGonarch(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "Gonarch", ObjectType = "Xen" }, (pos, rot) => SpawnGonarch(pos + new Vector3(0, 0, 3), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Gonarch.png"));
            allPrefabs.Add(CreateGPhysObject(NihilanthPrefab, (pos, rot) => SpawnNihilanth(pos + new Vector3(0, 34, 0), rot), new GPhysObject.Data { NickName = "Nihilanth", ObjectType = "Xen" }, (pos, rot) => SpawnNihilanth(pos + new Vector3(0, 34, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Nihalianth.png"));
            allPrefabs.Add(CreateGPhysObject(CityScannerPrefab, (pos, rot) => SpawnCityScanner(pos + new Vector3(0, 2, 0), rot, CityScanner.ScannerType.CityScanner), new GPhysObject.Data { NickName = "City Scanner", ObjectType = "Combine" }, (pos, rot) => SpawnCityScanner(pos + new Vector3(0, 2, 0), rot, CityScanner.ScannerType.CityScanner).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/City%20Scanner.png"));
            allPrefabs.Add(CreateGPhysObject(ShieldScannerPrefab, (pos, rot) => SpawnCityScanner(pos + new Vector3(0, 2, 0), rot, CityScanner.ScannerType.ShieldScanner), new GPhysObject.Data { NickName = "Shield Scanner", ObjectType = "Combine" }, (pos, rot) => SpawnCityScanner(pos + new Vector3(0, 2, 0), rot, CityScanner.ScannerType.ShieldScanner).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Shield%20Scanner.png"));
            allPrefabs.Add(CreateGPhysObject(ManHackPrefab, (pos, rot) => SpawnManHack(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "ManHack", ObjectType = "Combine" }, (pos, rot) => SpawnManHack(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Manhack.png"));
            allPrefabs.Add(CreateGPhysObject(AntlionPrefab, (pos, rot) => SpawnAntlion(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Antlion", ObjectType = "Alien" }, (pos, rot) => SpawnAntlion(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Antlion.png"));
            allPrefabs.Add(CreateGPhysObject(AntlionPrefab, (pos, rot) => SpawnAntlionWorker(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Antlion Worker", ObjectType = "Alien" }, (pos, rot) => SpawnAntlionWorker(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Antlion%20Worker.png"));
            allPrefabs.Add(CreateGPhysObject(AntlionGuardPrefab, (pos, rot) => SpawnAntlionGuard(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Antlion Guard", ObjectType = "Alien" }, (pos, rot) => SpawnAntlionGuard(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Antlion%20Guard.png"));
            allPrefabs.Add(CreateGPhysObject(TurretPrefab, (pos, rot) => SpawnTurret(pos, rot), new GPhysObject.Data { NickName = "Turret", ObjectType = "HECU" }, (pos, rot) => SpawnTurret(pos, rot).gameObject, (pos) => TrySpawnTurret(pos), "https://quantumleapstudios.org/gt_bundles/spawnable/Turret.png"));
            allPrefabs.Add(CreateGPhysObject(MiniTurretPrefab, (pos, rot) => SpawnMiniTurret(pos, rot), new GPhysObject.Data { NickName = "Mini Turret", ObjectType = "HECU" }, (pos, rot) => SpawnMiniTurret(pos, rot).gameObject, pos => TrySpawnTurret(pos, Turret.TurretKind.Mini), "https://quantumleapstudios.org/gt_bundles/spawnable/Mini%20Turret.png"));
            allPrefabs.Add(CreateGPhysObject(SentryPrefab, (pos, rot) => SpawnSentry(pos, rot), new GPhysObject.Data { NickName = "Sentry", ObjectType = "HECU" }, (pos, rot) => SpawnSentry(pos, rot).gameObject, textureURL: "https://quantumleapstudios.org/gt_bundles/spawnable/Sentry.png"));
            allPrefabs.Add(CreateGPhysObject(MantaPrefab, (pos, rot) => SpawnManta(pos + new Vector3(0, 10, 0), rot), new GPhysObject.Data { NickName = "Manta", ObjectType = "Xen" }, (pos, rot) => SpawnManta(pos + new Vector3(0, 10, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Manta.png"));
            allPrefabs.Add(CreateGPhysObject(XenTreePrefab, (pos, rot) => SpawnXenTree(pos, rot), new GPhysObject.Data { NickName = "Xen Tree", ObjectType = "Xen" }, (pos, rot) => SpawnXenTree(pos, rot).gameObject, (pos) => TrySpawnXenTree(pos), "https://quantumleapstudios.org/gt_bundles/spawnable/Xen%20Tree.png"));
            allPrefabs.Add(CreateGPhysObject(GargauntuaPrefab, (pos, rot) => SpawnGargauntua(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "Gargantua", ObjectType = "Xen" }, (pos, rot) => SpawnGargauntua(pos + new Vector3(0, 0, 3), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Gargantua.png"));
            allPrefabs.Add(CreateGPhysObject(RollerMinePrefab, (pos, rot) => SpawnRollerMine(pos, rot), new GPhysObject.Data { NickName = "RollerMine", ObjectType = "Combine" }, (pos, rot) => SpawnRollerMine(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Rollermine.png"));
            allPrefabs.Add(CreateGPhysObject(XenSporePrefab, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Large), new GPhysObject.Data { NickName = "Xen Spore (Large)", ObjectType = "Xen" }, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Large).gameObject, (pos) => TrySpawnXenSpore(pos, XenSpore.SporeSize.Large), "https://quantumleapstudios.org/gt_bundles/spawnable/Spores.png"));
            allPrefabs.Add(CreateGPhysObject(XenSporeMediumPrefab, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Medium), new GPhysObject.Data { NickName = "Xen Spore (Medium)", ObjectType = "Xen" }, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Medium).gameObject, (pos) => TrySpawnXenSpore(pos, XenSpore.SporeSize.Medium), "https://quantumleapstudios.org/gt_bundles/spawnable/Spores.png"));
            allPrefabs.Add(CreateGPhysObject(XenSporeSmallPrefab, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Small), new GPhysObject.Data { NickName = "Xen Spore (Small)", ObjectType = "Xen" }, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Small).gameObject, (pos) => TrySpawnXenSpore(pos, XenSpore.SporeSize.Small), "https://quantumleapstudios.org/gt_bundles/spawnable/Spores.png"));
            allPrefabs.Add(CreateGPhysObject(VortigauntPrefab, (pos, rot) => SpawnVortigaunt(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Vortigaunt", ObjectType = "Xen" }, (pos, rot) => SpawnVortigaunt(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Vortigaunt.png"));
            Vector3 gruntSpawnOffset = aGruntPrefab != null ? Vector3.zero : Vector3.up * 2f;
            allPrefabs.Add(CreateGPhysObject(aGruntPrefab != null ? aGruntPrefab : AlienGruntPrefab, (pos, rot) => SpawnAlienGrunt(pos + gruntSpawnOffset, rot), new GPhysObject.Data { NickName = "Alien Grunt", ObjectType = "Xen" }, (pos, rot) => SpawnAlienGrunt(pos + gruntSpawnOffset, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Alien%20Grunt.png"));
            allPrefabs.Add(CreateGPhysObject(HornetPrefab, (pos, rot) => SpawnHornet(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Hornet", ObjectType = "Xen" }, (pos, rot) => SpawnHornet(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Hornet.png"));
            allPrefabs.Add(CreateGPhysObject(controllerPrefab != null ? controllerPrefab : AlienControllerprefab, (pos, rot) => SpawnAlienController(pos + Vector3.up * 2f, rot), new GPhysObject.Data { NickName = "Alien Controller", ObjectType = "Xen" }, (pos, rot) => SpawnAlienController(pos + Vector3.up * 2f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Alien%20Controller.png"));
            allPrefabs.Add(CreateGPhysObject(ZombiePrefab, (pos, rot) => SpawnZombie(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Zombie", ObjectType = "Human" }, (pos, rot) => SpawnZombie(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Zombie.png"));
            allPrefabs.Add(CreateGPhysObject(ZombieHEVPrefab, (pos, rot) => SpawnZombie(pos + new Vector3(0, 2, 0), rot, ZombieType.HEV), new GPhysObject.Data { NickName = "HEV Zombie", ObjectType = "Human" }, (pos, rot) => SpawnZombie(pos + new Vector3(0, 2, 0), rot, ZombieType.HEV).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/HEV%20Zombie.png"));
            allPrefabs.Add(CreateGPhysObject(IchthyosaurPrefab, (pos, rot) => SpawnIchthyosaur(pos + new Vector3(0, 5, 0), rot), new GPhysObject.Data { NickName = "Ichthyosaur", ObjectType = "Xen" }, (pos, rot) => SpawnIchthyosaur(pos + new Vector3(0, 5, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Ichy.png"));
            allPrefabs.Add(CreateGPhysObject(LeechPrefab, (pos, rot) => SpawnLeech(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Leech", ObjectType = "Xen" }, (pos, rot) => SpawnLeech(pos + new Vector3(0, 2, 0), rot).gameObject));
            allPrefabs.Add(CreateGPhysObject(TentaclePrefab, (pos, rot) => SpawnTentacle(pos, rot), new GPhysObject.Data { NickName = "Tentacle", ObjectType = "Xen" }, (pos, rot) => SpawnTentacle(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Tentacle.png"));
            allPrefabs.Add(CreateGPhysObject(SnarkPrefab, (pos, rot) => SpawnSnark(pos + new Vector3(0, 2, 0), rot, null), new GPhysObject.Data { NickName = "Snark", ObjectType = "Xen" }, (pos, rot) => SpawnSnark(pos + new Vector3(0, 2, 0), rot, null).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Snark.png"));
            allPrefabs.Add(CreateGPhysObject(SnarkNestPrefab, (pos, rot) => SpawnSnarkNest(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "Snark Nest", ObjectType = "Xen" }, (pos, rot) => SpawnSnarkNest(pos + new Vector3(0, 0, 3), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Snark%20Nest.png"));
            allPrefabs.Add(CreateGPhysObject(hassasinPrefab, (pos, rot) => SpawnHassasin(pos, rot),
                new GPhysObject.Data { NickName = "Assassin", ObjectType = "Black Ops" },
                (pos, rot) => SpawnHassasin(pos, rot)?.gameObject, textureURL: "https://quantumleapstudios.org/gt_bundles/spawnable/Assasin.png"));
            allPrefabs.Add(CreateGPhysObject(hGruntPrefab != null ? hGruntPrefab : humanGruntPrefab,
                (pos, rot) => SpawnHumanGrunt(pos, rot),
                new GPhysObject.Data { NickName = "Human Grunt", ObjectType = "HECU" },
                (pos, rot) => SpawnHumanGrunt(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Human%20Grunt.png"));
            allPrefabs.Add(CreateGPhysObject(PitdronePrefab, (pos, rot) => SpawnPitdrone(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Pitdrone", ObjectType = "Race-X" }, (pos, rot) => SpawnPitdrone(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Pit%20Drone.png"));
            allPrefabs.Add(CreateGPhysObject(ShockRoachPrefab, (pos, rot) => SpawnShockRoach(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Shock Roach", ObjectType = "Race-X" }, (pos, rot) => SpawnShockRoach(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Shock%20Roach.png"));
            allPrefabs.Add(CreateGPhysObject(VortigorePrefab, (pos, rot) => SpawnVortigore(pos + new Vector3(0, 2, 0), rot, Vortigore.VortigoreType.Adult), new GPhysObject.Data { NickName = "Vortigore", ObjectType = "Race-X" }, (pos, rot) => SpawnVortigore(pos + new Vector3(0, 2, 0), rot, Vortigore.VortigoreType.Adult).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Vortigore.png"));
            allPrefabs.Add(CreateGPhysObject(BabyVortigorePrefab, (pos, rot) => SpawnVortigore(pos + new Vector3(0, 2, 0), rot, Vortigore.VortigoreType.Baby), new GPhysObject.Data { NickName = "Vortigore (Baby)", ObjectType = "Race-X" }, (pos, rot) => SpawnVortigore(pos + new Vector3(0, 2, 0), rot, Vortigore.VortigoreType.Baby).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Baby%20Vortigore.png"));
            allPrefabs.Add(CreateGPhysObject(ShockTrooperPrefab, (pos, rot) => SpawnShockTrooper(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Shock Trooper", ObjectType = "Race-X" }, (pos, rot) => SpawnShockTrooper(pos + new Vector3(0, 2, 0), rot).gameObject));
            allPrefabs.Add(CreateGPhysObject(SpritePrefab, (pos, rot) => SpawnSprite(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Sprite", ObjectType = "Race-X" }, (pos, rot) => SpawnSprite(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Sprite.png"));
            allPrefabs.Add(CreateGPhysObject(PitwormPrefab, (pos, rot) => SpawnPitworm(pos + new Vector3(0, -2, 5), rot), new GPhysObject.Data { NickName = "Pitworm", ObjectType = "Race-X" }, (pos, rot) => SpawnPitworm(pos + new Vector3(0, -2, 5), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Pitworm.png"));
            allPrefabs.Add(CreateGPhysObject(GenewormPrefab, (pos, rot) => SpawnGeneworm(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Geneworm", ObjectType = "Race-X" }, (pos, rot) => SpawnGeneworm(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Geneworm.png"));
            allPrefabs.Add(CreateGPhysObject(ControlSpherePrefab, (pos, rot) => SpawnControlSphere(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Control Sphere", ObjectType = "Race-X" }, (pos, rot) => SpawnControlSphere(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Control%20Sphere.png"));
            allPrefabs.Add(CreateGPhysObject(ArcherPrefab, (pos, rot) => SpawnArcher(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Archer", ObjectType = "Xen" }, (pos, rot) => SpawnArcher(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Archer.png"));
            // allPrefabs.Add(CreateGPhysObject(ApacheClassicPrefab, (pos, rot) => SpawnApache(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Apache", ObjectType = "Combine" }, (pos, rot) => SpawnApache(pos + new Vector3(0, 12, 0), rot).gameObject));
            //allPrefabs.Add(CreateGPhysObject(OspreyPrefab, (pos, rot) => SpawnOsprey(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Osprey", ObjectType = "Combine" }, (pos, rot) => SpawnOsprey(pos + new Vector3(0, 12, 0), rot).gameObject));
            allPrefabs.Add(CreateGPhysObject(AttackChopperPrefab, (pos, rot) => SpawnHunterChopper(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Hunter Chopper", ObjectType = "Combine" }, (pos, rot) => SpawnHunterChopper(pos + new Vector3(0, 12, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Hunter%20Chopper.png"));
            allPrefabs.Add(CreateGPhysObject(HunterPrefab, (pos, rot) => SpawnHunter(pos + new Vector3(0, 5, 0), rot), new GPhysObject.Data { NickName = "Hunter", ObjectType = "Combine" }, (pos, rot) => SpawnHunter(pos + new Vector3(0, 5, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Hunter.png"));
            allPrefabs.Add(CreateGPhysObject(MiniStriderPrefab, (pos, rot) => SpawnMiniStrider(pos + new Vector3(0, 5, 0), rot), new GPhysObject.Data { NickName = "Mini Strider", ObjectType = "Combine" }, (pos, rot) => SpawnMiniStrider(pos + new Vector3(0, 5, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Ministrider.png"));
            allPrefabs.Add(CreateGPhysObject(DropshipPrefab, (pos, rot) => SpawnDropship(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Dropship", ObjectType = "Combine" }, (pos, rot) => SpawnDropship(pos + new Vector3(0, 12, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Dropship.png"));
            allPrefabs.Add(CreateGPhysObject(OralDropshipPrefab, (pos, rot) => SpawnOralship(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Oral Dropship", ObjectType = "Combine" }, (pos, rot) => SpawnOralship(pos + new Vector3(0, 12, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Oral%20Dropship.png"));
            allPrefabs.Add(CreateGPhysObject(StalkerPrefab, (pos, rot) => SpawnStalker(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Stalker", ObjectType = "Combine" }, (pos, rot) => SpawnStalker(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Stalker.png"));
            // SpawnMetrocop
            // allPrefabs.Add(CreateGPhysObject(MetrocopPrefab, (pos, rot) => SpawnMetrocop(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Metrocop", ObjectType = "Combine" }, (pos, rot) => SpawnMetrocop(pos + new Vector3(0, 2, 0), rot).gameObject));
            allPrefabs.Add(CreateGPhysObject(Ka12Prefab, (pos, rot) => SpawnKa_12(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Ka-27", ObjectType = "Combine" }, (pos, rot) => SpawnKa_12(pos + new Vector3(0, 12, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Ka-27.png"));
            allPrefabs.Add(CreateGPhysObject(HopperMinePrefab, (pos, rot) => SpawnHopperMine(pos, rot), new GPhysObject.Data { NickName = "Hopper Mine", ObjectType = "Combine" }, (pos, rot) => SpawnHopperMine(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Hoppermine.png"));
            allPrefabs.Add(CreateGPhysObject(FloorTurretPrefab, (pos, rot) => SpawnFloorTurret(pos, rot), new GPhysObject.Data { NickName = "Combine Turret", ObjectType = "Combine" }, (pos, rot) => SpawnFloorTurret(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Combine%20Floor%20Turret.png"));
            allPrefabs.Add(CreateGPhysObject(MissileDefensePrefab, (pos, rot) => SpawnMissileDefense(pos, rot), new GPhysObject.Data { NickName = "Missile Defense", ObjectType = "Combine" }, (pos, rot) => SpawnMissileDefense(pos, rot).gameObject, (p) => TrySpawnMissileDefense(p, Quaternion.identity), "https://quantumleapstudios.org/gt_bundles/spawnable/Missile%20Defense.png"));
            allPrefabs.Add(CreateGPhysObject(CrabSynthPrefab, (pos, rot) => SpawnCrabSynth(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Crab Synth", ObjectType = "Combine" }, (pos, rot) => SpawnCrabSynth(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Crab%20Synth.png"));
            allPrefabs.Add(CreateGPhysObject(BigMamaPrefab, (pos, rot) => SpawnBigMama(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Big Mama", ObjectType = "Xen" }, (pos, rot) => SpawnBigMama(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Big%20Mama.png"));
            allPrefabs.Add(CreateGPhysObject(MortarSynthPrefab, (pos, rot) => SpawnMortarSynth(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Mortar Synth", ObjectType = "Combine" }, (pos, rot) => SpawnMortarSynth(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Mortar%20Synth.png"));            // Vehicles

            allPrefabs.Add(CreateGPhysObject(AirboatPrefab, (pos, rot) => SpawnAirboat(pos, rot), new GPhysObject.Data { NickName = "Airboat", ObjectType = "Vehicles" }, (pos, rot) => SpawnAirboat(pos, rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Airboat.png"));
            allPrefabs.Add(CreateGPhysObject(ScoutCarPrefab, (pos, rot) => SpawnScoutCar(pos, rot), new GPhysObject.Data { NickName = "ScoutCar", ObjectType = "Vehicles" }, (pos, rot) => SpawnScoutCar(pos, rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Scout%20Car.png"));
            allPrefabs.Add(CreateGPhysObject(JalopyPrefab, (pos, rot) => SpawnJalopy(pos, rot), new GPhysObject.Data { NickName = "Jalopy", ObjectType = "Vehicles" }, (pos, rot) => SpawnJalopy(pos, rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Jalopy.png"));
            allPrefabs.Add(CreateGPhysObject(PlanePrefab, (pos, rot) => SpawnPlane(pos + new Vector3(0, 10, 0), rot), new GPhysObject.Data { NickName = "Plane", ObjectType = "Vehicles" }, (pos, rot) => SpawnPlane(pos + new Vector3(0, 10, 0), rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Plane.png"));
            allPrefabs.Add(CreateGPhysObject(APCPrefab, (pos, rot) => SpawnAPC(pos, rot), new GPhysObject.Data { NickName = "APC", ObjectType = "Vehicles" }, (pos, rot) => SpawnAPC(pos, rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/APC.png"));
            allPrefabs.Add(CreateGPhysObject(ApachePrefab, (pos, rot) => SpawnApache(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Apache", ObjectType = "Vehicles" }, (pos, rot) => SpawnApache(pos + new Vector3(0, 12, 0), rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Apache.png"));

            // Allies
            allPrefabs.Add(CreateGPhysObject(ScientistPrefab, (pos, rot) => SpawnScientist(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Scientist", ObjectType = "Allies" }, (pos, rot) => SpawnScientist(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Scientist.png"));
            allPrefabs.Add(CreateGPhysObject(BarneyCalhounPrefab, (pos, rot) => SpawnBarney(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Barney", ObjectType = "Allies" }, (pos, rot) => SpawnBarney(pos + new Vector3(0, 2, 0), rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Barney%20Calhoun.png"));
            allPrefabs.Add(CreateGPhysObject(MantaPrefab, (pos, rot) => SpawnManta(pos + new Vector3(0, 10, 0), rot, true), new GPhysObject.Data { NickName = "Manta (Passive)", ObjectType = "Allies" }, (pos, rot) => SpawnManta(pos + new Vector3(0, 10, 0), rot, true).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Friendly%20Manta.png"));
            allPrefabs.Add(CreateGPhysObject(BoidPrefab, (pos, rot) => SpawnBoid(pos + new Vector3(0, 4, 0), rot), new GPhysObject.Data { NickName = "Boid", ObjectType = "Allies" }, (pos, rot) => SpawnBoid(pos + new Vector3(0, 4, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Boid.png"));
            allPrefabs.Add(CreateGPhysObject(XenPlantLightPrefab, (pos, rot) => SpawnXenPlantLight(pos, rot), new GPhysObject.Data { NickName = "Xen Plant Light", ObjectType = "Allies" }, (pos, rot) => SpawnXenPlantLight(pos, rot).gameObject, (pos) => TrySpawnXenPlantLight(pos), "https://quantumleapstudios.org/gt_bundles/spawnable/Xen%20Lights.png"));
            allPrefabs.Add(CreateGPhysObject(ProtozoanPrefab, (pos, rot) => SpawnProtozoan(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Protozoan", ObjectType = "Allies" }, (pos, rot) => SpawnProtozoan(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Protozoan.png"));
            allPrefabs.Add(CreateGPhysObject(ChumtoadPrefab, (pos, rot) => SpawnChumtoad(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Chumtoad", ObjectType = "Allies" }, (pos, rot) => SpawnChumtoad(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Chum%20Toad.png"));
            allPrefabs.Add(CreateGPhysObject(HairPrefab, (pos, rot) => SpawnHair(pos, rot), new GPhysObject.Data { NickName = "Hair", ObjectType = "Allies" }, (pos, rot) => SpawnHair(pos, rot).gameObject, (pos) => TrySpawnHair(pos), "https://quantumleapstudios.org/gt_bundles/spawnable/Hair.png"));
            allPrefabs.Add(CreateGPhysObject(BugPrefab, (pos, rot) => SpawnBug(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Bug", ObjectType = "Allies" }, (pos, rot) => SpawnBug(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Bug.png"));
            allPrefabs.Add(CreateGPhysObject(RoachPrefab, (pos, rot) => SpawnRoach(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Roach", ObjectType = "Allies" }, (pos, rot) => SpawnRoach(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Roach.png"));
            allPrefabs.Add(CreateGPhysObject(FriendlyAttackChopperPrefab, (pos, rot) => SpawnLambdaChopper(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Lambda Chopper (Friendly)", ObjectType = "Allies" }, (pos, rot) => SpawnLambdaChopper(pos + new Vector3(0, 12, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Lambda%20Chopper.png"));
            allPrefabs.Add(CreateGPhysObject(DogPrefab, (pos, rot) => SpawnDog(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Dog", ObjectType = "Allies" }, (pos, rot) => SpawnDog(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Dog.png"));
            //allPrefabs.Add(CreateGPhysObject(HeadcrabSlowPrefab, (pos, rot) => SpawnNavigationDebugNPC(pos), new GPhysObject.Data { NickName = "Navigation Debug NPC", ObjectType = "Allies" }, (pos, rot) => SpawnNavigationDebugNPC(pos).gameObject));
            // Nextbots
            // first is an example, but then the rest can be created by making a folder called "Nextbots", or if it already exists check the folder for these:
            /* texture.png / texture.jpg / etc
             * loop.mp3 / loop.wav / etc
             * kill.mp3 / kill.wav / etc
             */
            // example
            allPrefabs.Add(
                CreateGPhysObject(
                    PrecacheAsset<GameObject>("NextBot_P"),
                    (pos, rot) => SpawnNextbot(
                        pos + new Vector3(0, 2, 0),
                        PrecacheAsset<Texture2D>("illuminatitexture"),
                        LoadAsset<AudioClip>("illuminati"),
                        LoadAsset<AudioClip>("GET NOSCOPED")
                    ),
                    new GPhysObject.Data
                    {
                        NickName = "Illuminati Nextbot",
                        ObjectType = "Nextbots"
                    },
                    (pos, rot) => SpawnNextbot(
                        pos + new Vector3(0, 2, 0),
                        PrecacheAsset<Texture2D>("illuminatitexture"),
                        LoadAsset<AudioClip>("illuminati"),
                        LoadAsset<AudioClip>("GET NOSCOPED")
                    ).gameObject
                )
            );

            {
                string root = System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "GPhys", "Nextbots");
                System.IO.Directory.CreateDirectory(root);

                string[] texExt = { ".png", ".jpg", ".jpeg", ".bmp", ".tga", ".gif", ".webp", ".psd", ".tiff", ".exr", ".dds" };
                string[] sndExt = { ".wav", ".mp3", ".ogg", ".aiff", ".flac", ".aac", ".m4a", ".wma", ".mod", ".it", ".xm", ".s3m" };

                foreach (string botDir in System.IO.Directory.GetDirectories(root))
                {
                    string botName = System.IO.Path.GetFileName(botDir);
                    string texturePath = null;
                    string loopPath = null;
                    string killPath = null;

                    string[] files = null;
                    try { files = System.IO.Directory.GetFiles(botDir); } catch (Exception e) { Debug.LogError($"[Nextbot] Failed to get files in directory '{botDir}': {e}"); continue; }
                    if (files == null || files.Length == 0)
                    {
                        Debug.LogError($"[Nextbot] No files found in directory '{botDir}'.");
                        continue;
                    }

                    foreach (string f in files)
                    {
                        string ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
                        string stem = System.IO.Path.GetFileNameWithoutExtension(f).ToLowerInvariant();

                        if (texturePath == null && System.Array.IndexOf(texExt, ext) >= 0)
                            texturePath = f;

                        if (System.Array.IndexOf(sndExt, ext) >= 0)
                        {
                            if (stem == "loop") loopPath = f;
                            if (stem == "kill") killPath = f;
                        }
                    }
                    if (loopPath == null || killPath == null)
                    {
                        foreach (string f in files)
                        {
                            string ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
                            if (System.Array.IndexOf(sndExt, ext) < 0) continue;

                            if (loopPath == null) loopPath = f;
                            else if (killPath == null && !string.Equals(f, loopPath, System.StringComparison.OrdinalIgnoreCase))
                                killPath = f;
                        }
                    }

                    if (texturePath == null || loopPath == null || killPath == null)
                    {
                        Debug.LogError($"[Nextbot] Missing required files for bot '{botName}' in '{botDir}': texture={texturePath}, loop={loopPath}, kill={killPath}");
                        continue;
                    }

                    Texture2D tex = null;
                    for (int attempt = 0; attempt < 3 && tex == null; attempt++)
                    {
                        try
                        {
                            byte[] texBytes = null;
                            for (int t = 0; t < 3 && texBytes == null; t++)
                            {
                                try { texBytes = System.IO.File.ReadAllBytes(texturePath); } catch { System.Threading.Thread.Sleep(50); }
                            }
                            if (texBytes == null)
                            {
                                Debug.LogError($"[Nextbot] Failed to read texture bytes for '{texturePath}' (bot '{botName}').");
                                continue;
                            }
                            tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                            tex.name = botName + "_texture";
                            if (!tex.LoadImage(texBytes))
                            {
                                Debug.LogError($"[Nextbot] Texture.LoadImage failed for '{texturePath}' (bot '{botName}').");
                                tex = null;
                            }
                        }
                        catch (Exception e) { Debug.LogError($"[Nextbot] Exception loading texture '{texturePath}' for bot '{botName}': {e}"); tex = null; System.Threading.Thread.Sleep(100); }
                    }
                    if (tex == null)
                    {
                        Debug.LogError($"[Nextbot] Could not load texture for bot '{botName}'.");
                        continue;
                    }
                    AudioClip loopClip = LoadAudio(loopPath, botName, "loop");
                    AudioClip killClip = LoadAudio(killPath, botName, "kill");
                    if (loopClip == null || killClip == null)
                    {
                        Debug.LogError(
                            $"[Nextbot] Failed to load audio for bot '{botName}'. " +
                            $"loop='{loopPath}', kill='{killPath}'"
                        );
                        continue;
                    }

                    GameObject prefab = null;
                    for (int attempt = 0; attempt < 3 && prefab == null; attempt++)
                    {
                        try { prefab = PrecacheAsset<GameObject>("NextBot_P"); } catch (Exception e) { Debug.LogError($"[Nextbot] Exception loading prefab for bot '{botName}': {e}"); System.Threading.Thread.Sleep(50); }
                    }
                    if (prefab == null)
                    {
                        Debug.LogError($"[Nextbot] Could not load NextBot_P prefab for bot '{botName}'.");
                        continue;
                    }

                    allPrefabs.Add(
                        CreateGPhysObject(
                            prefab,
                            (pos, rot) =>
                            {
                                try { SpawnNextbot(pos + new Vector3(0, 2, 0), tex, loopClip, killClip); }
                                catch (Exception e) { Debug.LogError($"[Nextbot] Exception spawning nextbot '{botName}': {e}"); }
                            },
                            new GPhysObject.Data
                            {
                                NickName = botName + " Nextbot",
                                ObjectType = "Nextbots"
                            },
                            (pos, rot) =>
                            {
                                try { return SpawnNextbot(pos + new Vector3(0, 2, 0), tex, loopClip, killClip)?.gameObject; }
                                catch (Exception e) { Debug.LogError($"[Nextbot] Exception spawning nextbot (return) '{botName}': {e}"); return null; }
                            }
                        )
                    );
                }
            }
            PooledNPCSpawns.Instance.RegisterGNPC("Antlion", (pos, rot, n) => SpawnAntlion(pos, rot, true).GetComponent<GNPC>());
            PooledNPCSpawns.Instance.AddSpawn(
                "AntlionSand",
                new List<List<string>>
                {
                    new List<string> { "Antlion", "Antlion", "Antlion" },
                    new List<string> { "Antlion", "Antlion" },
                    new List<string> { "Antlion", "Antlion", "Antlion", "Antlion" },
                }
            );
        }
        private static AudioType GetAudioTypeFromPath(string path)
        {
            string ext = Path.GetExtension(path)?.ToLowerInvariant();
            switch (ext)
            {
                case ".wav": return AudioType.WAV;
                case ".mp3": return AudioType.MPEG;
                case ".ogg": return AudioType.OGGVORBIS;
                case ".aiff": return AudioType.AIFF;
                case ".mod": return AudioType.MOD;
                case ".it": return AudioType.IT;
                case ".xm": return AudioType.XM;
                case ".s3m": return AudioType.S3M;
                default: return AudioType.UNKNOWN;
            }
        }
        private static AudioClip LoadAudio(string path, string botName, string tag)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                Debug.LogError($"[Nextbot] Missing audio file ({tag}) for bot '{botName}': '{path}'");
                return null;
            }

            AudioType audioType = GetAudioTypeFromPath(path);

            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    string uri = ToFileUri(path);
                    using (UnityWebRequest uwr = UnityWebRequestMultimedia.GetAudioClip(uri, audioType))
                    {
                        var dh = (DownloadHandlerAudioClip)uwr.downloadHandler;
                        dh.streamAudio = false;
                        dh.compressed = false;

                        var op = uwr.SendWebRequest();
                        float timeoutSec = 10f;
                        float elapsed = 0f;

                        while (!op.isDone && elapsed < timeoutSec)
                        {
                            Thread.Sleep(20);
                            elapsed += 0.02f;
                        }

                        if (!op.isDone)
                        {
                            uwr.Abort();
                            Debug.LogError($"[Nextbot] Timeout loading '{path}' ({tag}) for bot '{botName}'.");
                            Thread.Sleep(100);
                            continue;
                        }

#if UNITY_2020_1_OR_NEWER
                if (uwr.result != UnityWebRequest.Result.Success)
#else
                        if (uwr.isNetworkError || uwr.isHttpError)
#endif
                        {
                            Debug.LogError($"[Nextbot] UnityWebRequest failed '{path}' ({tag}) type={audioType}: {uwr.error}");
                            Thread.Sleep(100);
                            continue;
                        }

                        AudioClip clip = DownloadHandlerAudioClip.GetContent(uwr);
                        if (clip == null)
                        {
                            Debug.LogError($"[Nextbot] GetContent returned null '{path}' ({tag}) type={audioType}");
                            Thread.Sleep(100);
                            continue;
                        }

                        if (clip.samples <= 0 || clip.channels <= 0 || clip.frequency <= 0)
                        {
                            Debug.LogError(
                                $"[Nextbot] Invalid clip data '{path}' ({tag}) " +
                                $"samples={clip.samples} channels={clip.channels} freq={clip.frequency}"
                            );
                            UnityEngine.Object.Destroy(clip);
                            Thread.Sleep(100);
                            continue;
                        }

                        clip.name = $"{botName}_{tag}";
                        return clip;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"[Nextbot] Exception loading '{path}' ({tag}) for bot '{botName}': {e}");
                    Thread.Sleep(100);
                }
            }

            return null;
        }
        private static string ToFileUri(string path)
        {
            return new Uri(path).AbsoluteUri;
        }
        public void LoadAudioClips()
        {
            try
            {
                LoadImpactSounds(ImpactSoundManager.Instance);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to load impact sounds: {e}");
            }
            HitSFX[0] = LoadAsset<AudioClip>(
                "Hollywoodedge,_Bullet_Hits_Glass_Med_FS026201"
            );
            HitSFX[1] = LoadAsset<AudioClip>(
                "Hollywoodedge,_Bullet_Hits_Glass_Med_FS026202"
            );
            HitSFX[2] = LoadAsset<AudioClip>(
                "Hollywoodedge,_Bullet_Hits_Glass_Med_FS026203"
            );
            HitSFX[3] = LoadAsset<AudioClip>(
                "Hollywoodedge,_Bullet_Hits_Glass_Med_FS026204"
            );
            AirBoatshootLoop = LoadAsset<AudioClip>("airboat_gun_loop2");
            AirBoatlastShoot = new AudioClip[] {
                LoadAsset<AudioClip>("airboat_gun_lastshot1"),
                LoadAsset<AudioClip>("airboat_gun_lastshot2")
            };
            TeleportSound = LoadAsset<AudioClip>("beamstart14");
            PhysGunSFX[0] = LoadAsset<AudioClip>("hold_loop");
            PhysGunSFX[1] = LoadAsset<AudioClip>("physcannon_charge");
            PhysGunSFX[2] = LoadAsset<AudioClip>("physcannon_claws_close");
            PhysGunSFX[3] = LoadAsset<AudioClip>("physcannon_claws_open");
            PhysGunSFX[4] = LoadAsset<AudioClip>("physcannon_drop");
            PhysGunSFX[5] = LoadAsset<AudioClip>("physcannon_dryfire");
            PhysGunSFX[6] = LoadAsset<AudioClip>("physcannon_pickup");
            PhysGunSFX[7] = LoadAsset<AudioClip>("physcannon_tooheavy");
            PhysGunSFX[8] = LoadAsset<AudioClip>("superphys_hold_loop");
            PhysGunSFX[9] = LoadAsset<AudioClip>("superphys_launch1");
            PhysGunSFX[10] = LoadAsset<AudioClip>("superphys_launch2");
            PhysGunSFX[11] = LoadAsset<AudioClip>("superphys_launch3");
            PhysGunSFX[12] = LoadAsset<AudioClip>("superphys_launch4");
            PhysGunSFX[13] = LoadAsset<AudioClip>("superphys_small_zap1");
            PhysGunSFX[14] = LoadAsset<AudioClip>("superphys_small_zap2");
            PhysGunSFX[15] = LoadAsset<AudioClip>("superphys_small_zap3");
            PhysGunSFX[16] = LoadAsset<AudioClip>("superphys_small_zap4");
            gonarchIntro = LoadAsset<AudioClip>("gon_introduction");
            smgShotSound = LoadAsset<AudioClip>("smg1_fire1");
            smgGrenadeShotSound = LoadAsset<AudioClip>("grenade_launcher1");
            smgReloadSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("smg1_reload"),
            };
            smgEmptyClickSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("switch_single"),
            };
            HeadcrabidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("hc_idle1"),
                    LoadAsset<AudioClip>("hc_idle2"),
                    LoadAsset<AudioClip>("hc_idle3"),
                    LoadAsset<AudioClip>("hc_idle4"),
                    LoadAsset<AudioClip>("hc_idle5"),
            };
            HeadcrabattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("hc_headbite"),
                    LoadAsset<AudioClip>("hc_attack2"),
                    LoadAsset<AudioClip>("hc_attack3"),
            };
            HeadcrabdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("hc_die1"),
                    LoadAsset<AudioClip>("hc_die2"),
            };
            HeadcrabSlowidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("idle_chirp_01"),
                    LoadAsset<AudioClip>("idle_chirp_02"),
                    LoadAsset<AudioClip>("idle_chirp_03"),
                    LoadAsset<AudioClip>("idle_chirp_04"),
                    LoadAsset<AudioClip>("idle_chirp_05"),
                    LoadAsset<AudioClip>("idle_chirp_06"),
                    LoadAsset<AudioClip>("idle_chirp_07"),
                    LoadAsset<AudioClip>("idle_chirp_08"),
                    LoadAsset<AudioClip>("idle_chirp_09"),
                    LoadAsset<AudioClip>("idle_chirp_10"),
                    LoadAsset<AudioClip>("idle_chirp_11"),
                    LoadAsset<AudioClip>("idle_chirp_12"),
                    LoadAsset<AudioClip>("idle_chirp_13"),
                    LoadAsset<AudioClip>("idle_chirp_14"),
                    LoadAsset<AudioClip>("idle_chirp_15"),
                    LoadAsset<AudioClip>("attack_warning_growl_01"),
                    LoadAsset<AudioClip>("attack_warning_growl_02"),
                    LoadAsset<AudioClip>("attack_warning_growl_03"),
                    LoadAsset<AudioClip>("burrow_in_grunt"),
            };
            HeadcrabSlowattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("bold_hiss_01"),
                    LoadAsset<AudioClip>("bold_hiss_02"),
                    LoadAsset<AudioClip>("alerted_01"),
                    LoadAsset<AudioClip>("alerted_02"),
                    LoadAsset<AudioClip>("attack_grunt_01"),
            };
            HeadcrabSlowdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("elevator_drown_gargle"),
            };
            HeadcrabPoisonidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("ph_idle1"),
                    LoadAsset<AudioClip>("ph_idle2"),
                    LoadAsset<AudioClip>("ph_idle3"),
                    LoadAsset<AudioClip>("ph_talk1"),
                    LoadAsset<AudioClip>("ph_talk2"),
                    LoadAsset<AudioClip>("ph_talk3"),
                    LoadAsset<AudioClip>("ph_warning1"),
                    LoadAsset<AudioClip>("ph_warning2"),
                    LoadAsset<AudioClip>("ph_warning3"),
            };
            HeadcrabPoisonattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("ph_poisonbite1"),
                    LoadAsset<AudioClip>("ph_poisonbite2"),
                    LoadAsset<AudioClip>("ph_poisonbite3"),
            };
            PoisionScreams = new AudioClip[]
            {
                    LoadAsset<AudioClip>("ph_scream1"),
                    LoadAsset<AudioClip>("ph_scream2"),
                    LoadAsset<AudioClip>("ph_scream3"),
            };
            poisionJunmps = new AudioClip[]
            {
                    LoadAsset<AudioClip>("ph_jump1"),
                    LoadAsset<AudioClip>("ph_jump2"),
                    LoadAsset<AudioClip>("ph_jump3"),
            };
            HeadcrabPoisondeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("ph_pain1"),
                    LoadAsset<AudioClip>("ph_pain2"),
                    LoadAsset<AudioClip>("ph_pain3"),
            };
            HoundeyeidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("he_idle1"),
                    LoadAsset<AudioClip>("he_idle2"),
                    LoadAsset<AudioClip>("he_idle3"),
                    LoadAsset<AudioClip>("he_idle4"),
                    LoadAsset<AudioClip>("he_pain1"),
                    LoadAsset<AudioClip>("he_pain2"),
                    LoadAsset<AudioClip>("he_pain3"),
                    LoadAsset<AudioClip>("he_hunt4"),
            };
            HoundeyeattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("he_attack3"),
                    LoadAsset<AudioClip>("he_attack2"),
                    LoadAsset<AudioClip>("he_attack1"),
            };
            HoundeyedeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("he_die1"),
                    LoadAsset<AudioClip>("he_die2"),
            };
            HoundeyechargeSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("he_attack3"),
                    LoadAsset<AudioClip>("he_attack2"),
                    LoadAsset<AudioClip>("he_attack1"),
            };
            HoundeyeboomSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("he_blast1"),
                    LoadAsset<AudioClip>("he_blast2"),
                    LoadAsset<AudioClip>("he_blast3"),
            };

            HoundeyeAltidleSounds = new AudioClip[]
            {
                                                                                                        // 10 idles
                    LoadAsset<AudioClip>("heyealt_he_idle1"),
                    LoadAsset<AudioClip>("heyealt_he_idle2"),
                    LoadAsset<AudioClip>("heyealt_he_idle3"),
                    LoadAsset<AudioClip>("heyealt_he_idle4"),

                    LoadAsset<AudioClip>("heyealt_he_idle5"),
                    LoadAsset<AudioClip>("heyealt_he_idle6"),
                    LoadAsset<AudioClip>("heyealt_he_idle7"),
                    LoadAsset<AudioClip>("heyealt_he_idle8"),
                    LoadAsset<AudioClip>("heyealt_he_idle9"),
                    LoadAsset<AudioClip>("heyealt_he_idle10"),
                    LoadAsset<AudioClip>("heyealt_he_alert1"),
                    LoadAsset<AudioClip>("heyealt_he_alert2"),
                    LoadAsset<AudioClip>("heyealt_he_alert3"),
            };
            HoundeyeAltattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("heyealt_charge1"),
                    LoadAsset<AudioClip>("heyealt_charge2"),
                    LoadAsset<AudioClip>("heyealt_charge3"),
            };
            HoundeyeAltdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("heyealt_die1"),
            };
            HoundeyeAltchargeSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("heyealt_charge1"),
                    LoadAsset<AudioClip>("heyealt_charge2"),
                    LoadAsset<AudioClip>("heyealt_charge3"),
            };
            HoundeyeAltboomSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("heyealt_blast1"),
            };

            /*
             *          public AudioClip[] cbslip;
                        public AudioClip[] cbhit;
                        public AudioClip[] cbkill; 
             */
            cbslip = new AudioClip[]
            {
                LoadAsset<AudioClip>("energy_sing_flyby1"),
                LoadAsset<AudioClip>("energy_sing_flyby2"),
            };
            cbhit = new AudioClip[]
            {
                LoadAsset<AudioClip>("energy_bounce1"),
                LoadAsset<AudioClip>("energy_bounce2"),
            };
            cbkill = new AudioClip[]
            {
                LoadAsset<AudioClip>("energy_disintegrate4"),
                LoadAsset<AudioClip>("energy_disintegrate5"),
            };

            /*         public AudioClip FloorTurretdeploySound;
        public AudioClip FloorTurretretractSound;
        public AudioClip FloorTurretalertSound;
        public AudioClip FloorTurretactiveSound; // before starts shooting
        public AudioClip[] FloorTurretshootSounds;
            */
            FloorTurretdeploySound = LoadAsset<AudioClip>("turr_deploy");
            FloorTurretretractSound = LoadAsset<AudioClip>("turr_retract");
            FloorTurretalertSound = LoadAsset<AudioClip>("turr_alert");
            FloorTurretactiveSound = LoadAsset<AudioClip>("turr_active");
            FloorTurretpingSound = LoadAsset<AudioClip>("turr_ping");
            FloorTurretshootSounds = new AudioClip[]
            {
                LoadAsset<AudioClip>("turr_shoot1"),
                LoadAsset<AudioClip>("turr_shoot2"),
                LoadAsset<AudioClip>("turr_shoot3"),
            };
            hoverAudioClip = AssetBundle.LoadAsset<AudioClip>("ui_hover");
            clickAudioClip = AssetBundle.LoadAsset<AudioClip>("ui_click");
            /*         public AudioClip ar2ShotSound;
        public AudioClip ar2AltFireSound;*/
            ar2ShotSound = LoadAsset<AudioClip>("ar_2fire1");
            ar2AltFireSound = LoadAsset<AudioClip>("ar2secondar");
            ar2ReloadFirst = LoadAsset<AudioClip>("ar2_reload");
            ar2ReloadLast = LoadAsset<AudioClip>("ar2_reload_push");
            ar2Charge = LoadAsset<AudioClip>("ar2_charging");

            ArcheridleSounds = new AudioClip[]
{
    LoadAsset<AudioClip>("arch_idle1"),
    LoadAsset<AudioClip>("arch_idle2"),
    LoadAsset<AudioClip>("arch_idle3"),
};

            ArcheralertSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("arch_alert1"),
    LoadAsset<AudioClip>("arch_alert2"),
            };

            ArcherattackSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("arch_attack1"),
    LoadAsset<AudioClip>("arch_attack2"),
            };

            ArcherbiteSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("arch_bite1"),
    LoadAsset<AudioClip>("arch_bite2"),
            };

            ArcherpainSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("arch_pain1"),
    LoadAsset<AudioClip>("arch_pain2"),
    LoadAsset<AudioClip>("arch_pain3"),
    LoadAsset<AudioClip>("arch_pain4"),
            };

            ArcherdeathSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("arch_die1"),
    LoadAsset<AudioClip>("arch_die2"),
    LoadAsset<AudioClip>("arch_die3"),
            };

            ArcherspitSound = LoadAsset<AudioClip>("arch_attack2");

            ApacherotorSounds = new AudioClip[]
{
    LoadAsset<AudioClip>("apache_hover"),
};

            ApachechainGunSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("apache_single1"),
    LoadAsset<AudioClip>("apache_single1_looped"),
            };

            ApacherocketSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("apatche_firerockets"),
            };

            ApachealertSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("apache_warn"),
    LoadAsset<AudioClip>("apache_damage_alarm"),
            };

            ApachedeathSounds = ApachealertSounds.Clone() as AudioClip[];

            AttackChopperchargeUp = LoadAsset<AudioClip>("aheli_charge_up");
            AttackChoppergunSound = LoadAsset<AudioClip>("aheli_weapon_fire_loop3");

            Ka12Charge = LoadAsset<AudioClip>("attackchoppicharge");
            Ka12GunSound = LoadAsset<AudioClip>("aheli_weapon_fire_loop4");

            Ka12AlertAndDeath = new AudioClip[]
            {
                LoadAsset<AudioClip>("apc_alarm_pass1"),
            };

            AttackChopperbombSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("aheli_mine_drop1"),
            LoadAsset<AudioClip>("aheli_megabomb_siren1")
            };

            AttackChopperalertSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("aheli_crash_alert2"),
            LoadAsset<AudioClip>("aheli_damaged_alarm1")
            };

            AttackChopperdeathSounds = new AudioClip[] { AttackChopperalertSounds[1] };

            // Melee attack sounds
            STattackSounds = new AudioClip[] {
    LoadAsset<AudioClip>("shock_trooper_attack")
                                                                                                        // add more melee clips if available
};

            // Ranged attack sounds
            STfireSounds = new AudioClip[] {
    LoadAsset<AudioClip>("shock_trooper_attack"),
    LoadAsset<AudioClip>("shock_fire")
};

            // Grenade throw sounds
            STfireSounds = new AudioClip[] {
    LoadAsset<AudioClip>("shock_fire")
};

            // Pain sounds
            STpainSounds = new AudioClip[] {
    LoadAsset<AudioClip>("shock_trooper_pain1"),
    LoadAsset<AudioClip>("shock_trooper_pain2"),
    LoadAsset<AudioClip>("shock_trooper_pain3"),
    LoadAsset<AudioClip>("shock_trooper_pain4"),
    LoadAsset<AudioClip>("shock_trooper_pain5")
};

            // Death sounds
            STdeathSounds = new AudioClip[] {
    LoadAsset<AudioClip>("shock_trooper_die1"),
    LoadAsset<AudioClip>("shock_trooper_die2"),
    LoadAsset<AudioClip>("shock_trooper_die3"),
    LoadAsset<AudioClip>("shock_trooper_die4")
};

            // IDLE
            ShockRoachidleSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("shock_idle1"),
    LoadAsset<AudioClip>("shock_idle2"),
    LoadAsset<AudioClip>("shock_idle3"),
            };

            // ALERT / ANGRY
            ShockRoachalertSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("shock_angry"),
            };

            // JUMP
            ShockRoachjumpSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("shock_jump1"),
    LoadAsset<AudioClip>("shock_jump2"),
            };

            // ATTACK / BITE
            ShockRoachattackSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("shock_bite"),
            };

            // PAIN / FLINCH
            ShockRoachpainSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("shock_flinch"),
            };

            // DEATH
            ShockRoachdeathSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("shock_die"),
            };

            // FOOTSTEP / WALK
            ShockRoachfootstepSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("shock_walk"),
            };

            BullSquidgrowlSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("bc_idle1"),
                    LoadAsset<AudioClip>("bc_idle2"),
                    LoadAsset<AudioClip>("bc_idle3"),
            };

            BullSquidmovementSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("bc_idle4"),
                    LoadAsset<AudioClip>("bc_idle5"),
                    LoadAsset<AudioClip>("bc_idle4"),
            };

            BullSquidroarSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("bc_attackgrowl"),
                    LoadAsset<AudioClip>("bc_attackgrowl2"),
                    LoadAsset<AudioClip>("bc_attackgrowl3"),
            };

            BullSquidDeathsounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("bc_die1"),
                    LoadAsset<AudioClip>("bc_die2"),
            };

            BullSquidPainSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("bc_pain1"),
                    LoadAsset<AudioClip>("bc_pain2"),
                    LoadAsset<AudioClip>("bc_pain3"),
            };

            BullSquidspitSound = LoadAsset<AudioClip>("bc_attack3");
            BullSquidbiteSound = LoadAsset<AudioClip>("bc_attackgrowl3");
            MusicClips = new AudioClip[]
            {
                LoadAsset<AudioClip>("hl1_song11"), // 0
                LoadAsset<AudioClip>("CP Violation"), // 1
                LoadAsset<AudioClip>("Jungle Drums"), // 2
                LoadAsset<AudioClip>("Vortal Combat"), // 3
                LoadAsset<AudioClip>("Internal Conflict"), // 4
                LoadAsset<AudioClip>("Blast Pit 3"), // 5
                LoadAsset<AudioClip>("Transcendent"), // 6
                LoadAsset<AudioClip>("Credits Closing Theme"), // 7
                LoadAsset<AudioClip>("Cauterizer"), // 8
                LoadAsset<AudioClip>("Alien"), // 9
                LoadAsset<AudioClip>("Resonance"), // 10
                LoadAsset<AudioClip>("Forget About Freeman"), // 11
                LoadAsset<AudioClip>("Ascension"), // 12
                LoadAsset<AudioClip>("We've Got Hostiles"), // 13
                LoadAsset<AudioClip>("Anomalous Materials"), // 14
                LoadAsset<AudioClip>("ShorterValve"), // 15
                LoadAsset<AudioClip>("Black Mesa Inbound"), // 16
                LoadAsset<AudioClip>("Diabolical Adrenaline Guitar"), // 17
                LoadAsset<AudioClip>("Entangled"), // 18
                LoadAsset<AudioClip>("fear_song"), // 19
                LoadAsset<AudioClip>("FM1 - Track 12"), // 20
                LoadAsset<AudioClip>("Mandeville"), // 21
                LoadAsset<AudioClip>("Metal Conflict"), // 22
                LoadAsset<AudioClip>("Military Precision"), // 23
                LoadAsset<AudioClip>("Nuclear Mission Jam"), // 24
                LoadAsset<AudioClip>("Office Complex"), // 25
                LoadAsset<AudioClip>("Power Up"), // 26
                LoadAsset<AudioClip>("Questionable Ethics"), // 27
                LoadAsset<AudioClip>("radio_channel13"), // 28
                LoadAsset<AudioClip>("ThePenisEek"), // 29
                LoadAsset<AudioClip>("Triage At Dawn"), // 30

                // remaining tracks
                LoadAsset<AudioClip>("Apprehension"), // 31
                LoadAsset<AudioClip>("Apprehension (Mesa Remix)"), // 32
                LoadAsset<AudioClip>("Ascension Reprise"), // 33
                LoadAsset<AudioClip>("Black Mesa Theme"), // 34
                LoadAsset<AudioClip>("Black Mesa Theme (Mesa Remix)"), // 35
                LoadAsset<AudioClip>("Blast Pit 1"), // 36
                LoadAsset<AudioClip>("Blast Pit 2"), // 37
                LoadAsset<AudioClip>("Blast Pit 2 (Mesa Remix)"), // 38
                LoadAsset<AudioClip>("Border Worlds"), // 39
                LoadAsset<AudioClip>("Catalyst"), // 40
                LoadAsset<AudioClip>("Convergence"), // 41
                LoadAsset<AudioClip>("Critical Mass"), // 42
                LoadAsset<AudioClip>("End Credits Part 1"), // 43
                LoadAsset<AudioClip>("End Credits Part 2"), // 44
                LoadAsset<AudioClip>("Event Horizon"), // 45
                LoadAsset<AudioClip>("Harbinger"), // 46
                LoadAsset<AudioClip>("Inbound Part 1"), // 47
                LoadAsset<AudioClip>("Inbound Part 2"), // 48
                LoadAsset<AudioClip>("Inbound Part 3"), // 49
                LoadAsset<AudioClip>("Interloper"), // 50
                LoadAsset<AudioClip>("Lair"), // 51
                LoadAsset<AudioClip>("Lambda Core"), // 52
                LoadAsset<AudioClip>("Limitless Potential"), // 53
                LoadAsset<AudioClip>("Mind Games"), // 54
                LoadAsset<AudioClip>("Nihilist"), // 55
                LoadAsset<AudioClip>("Office Complex (Mesa Remix)"), // 56
                LoadAsset<AudioClip>("On a Rail 1"), // 57
                LoadAsset<AudioClip>("On a Rail 2"), // 58
                LoadAsset<AudioClip>("Questionable Ethics 2"), // 59
                LoadAsset<AudioClip>("Residue Processing"), // 60
                LoadAsset<AudioClip>("Respite"), // 61
                LoadAsset<AudioClip>("Shadows Of Death"), // 62
                LoadAsset<AudioClip>("Surface Tension 1"), // 63
                LoadAsset<AudioClip>("Surface Tension 2"), // 64
                LoadAsset<AudioClip>("Surface Tension 3"), // 65
                LoadAsset<AudioClip>("Surface Tension 4"), // 66
                LoadAsset<AudioClip>("The Hunting"), // 67
                LoadAsset<AudioClip>("Unforeseen Consequences"), // 68
                LoadAsset<AudioClip>("Vortibrase"), // 69

                // sub folder
                LoadAsset<AudioClip>("096chase"), // 70
                LoadAsset<AudioClip>("096scream"), // 71
                LoadAsset<AudioClip>("106_theme"), // 72
                LoadAsset<AudioClip>("flat-8-bit-gaming-music-instrumental-211547"), // 73
                LoadAsset<AudioClip>("pixel-dreams-259187"), // 74

                // newly added tracks
                LoadAsset<AudioClip>("Adrenaline Horror"), // 75
                LoadAsset<AudioClip>("Alien Shock"), // 76
                LoadAsset<AudioClip>("Apprehension and Evasion"), // 77
                LoadAsset<AudioClip>("Apprehensive"), // 78
                LoadAsset<AudioClip>("Bass String"), // 79
                LoadAsset<AudioClip>("Biozeminade Fragment"), // 80
                LoadAsset<AudioClip>("Brane Scan"), // 81
                LoadAsset<AudioClip>("Broken Symmetry"), // 82
                LoadAsset<AudioClip>("Calabi-Yau Model"), // 83
                LoadAsset<AudioClip>("Cavern Ambience"), // 84
                LoadAsset<AudioClip>("Combine Harvester"), // 85
                LoadAsset<AudioClip>("Dark Energy"), // 86
                LoadAsset<AudioClip>("Dark Piano Short"), // 87
                LoadAsset<AudioClip>("Dimensionless Deepness"), // 88
                LoadAsset<AudioClip>("Dirac Shore"), // 89
                LoadAsset<AudioClip>("Drums & Riffs"), // 90
                LoadAsset<AudioClip>("Echoes of a Resonance Cascade"), // 91
                LoadAsset<AudioClip>("Electric Guitar Ambience"), // 92
                LoadAsset<AudioClip>("Escape Array"), // 93
                LoadAsset<AudioClip>("Hard Fought"), // 94
                LoadAsset<AudioClip>("Hard Technology Rock"), // 95
                LoadAsset<AudioClip>("Hazardous Environments"), // 96
                LoadAsset<AudioClip>("Headhumper"), // 97
                LoadAsset<AudioClip>("Hunter Down"), // 98
                LoadAsset<AudioClip>("Hurricane Strings"), // 99
                LoadAsset<AudioClip>("Kaon"), // 100
                LoadAsset<AudioClip>("Klaxon Beat"), // 101
                LoadAsset<AudioClip>("Lab Practicum"), // 102
                LoadAsset<AudioClip>("LG Orbifold"), // 103
                LoadAsset<AudioClip>("Miscount Detected"), // 104
                LoadAsset<AudioClip>("Negative Pressure"), // 105
                LoadAsset<AudioClip>("Nepal Monastery"), // 106
                LoadAsset<AudioClip>("Neutrino Trap"), // 107
                LoadAsset<AudioClip>("Nova Prospekt"), // 108
                LoadAsset<AudioClip>("Our Resurrected Teleport"), // 109
                LoadAsset<AudioClip>("Particle Ghost"), // 110
                LoadAsset<AudioClip>("Probably Not A Problem"), // 111
                LoadAsset<AudioClip>("Pulse Phase"), // 112
                LoadAsset<AudioClip>("Ravenholm Reprise"), // 113
                LoadAsset<AudioClip>("Requiem for Ravenholm"), // 114
                LoadAsset<AudioClip>("Scared Confused Short"), // 115
                LoadAsset<AudioClip>("Shadows Fore and Aft"), // 116
                LoadAsset<AudioClip>("Sharp Fear Short"), // 117
                LoadAsset<AudioClip>("Singularity"), // 118
                LoadAsset<AudioClip>("Sirens In The Distance"), // 119
                LoadAsset<AudioClip>("Slow Light"), // 120
                LoadAsset<AudioClip>("Something Secret Steers Us"), // 121
                LoadAsset<AudioClip>("Space Ocean"), // 122
                LoadAsset<AudioClip>("Steam In The Pipes"), // 123
                LoadAsset<AudioClip>("Suppression Field"), // 124
                LoadAsset<AudioClip>("Tau-"), // 125
                LoadAsset<AudioClip>("The Innsbruck Experiment"), // 126
                LoadAsset<AudioClip>("Threatening Short"), // 127
                LoadAsset<AudioClip>("Tracking Device"), // 128
                LoadAsset<AudioClip>("Traveling Through Limbo"), // 129
                LoadAsset<AudioClip>("Triple Entanglement"), // 130
                LoadAsset<AudioClip>("Vague Voices"), // 131
                LoadAsset<AudioClip>("Valve Theme [Extended]"), // 132
                LoadAsset<AudioClip>("Xen Relay"), // 133
                LoadAsset<AudioClip>("You're Not Supposed to Be Here"), // 134
                LoadAsset<AudioClip>("Zero Point Energy Field"), // 135
                LoadAsset<AudioClip>("420j-weed"), // 136
                LoadAsset<AudioClip>("Triumph"), // 137
                LoadAsset<AudioClip>("Gravity Grenade Conflict"), // 138
                LoadAsset<AudioClip>("Gravity Perforation Detail"), // 139
                LoadAsset<AudioClip>("Abandoned In Place"), // 140
                LoadAsset<AudioClip>("Combine Advisory"), // 141
                LoadAsset<AudioClip>("Dark Interval"), // 142
                LoadAsset<AudioClip>("Darkness at Noon"), // 143
                LoadAsset<AudioClip>("Decay Mode"), // 144
                LoadAsset<AudioClip>("Disrupted Original"), // 145
                LoadAsset<AudioClip>("Eine Kleiner Elevatormuzik"), // 146
                LoadAsset<AudioClip>("Eon Trap"), // 147
                LoadAsset<AudioClip>("Extinction Event Horizon"), // 148
                LoadAsset<AudioClip>("Guard Down"), // 149
                LoadAsset<AudioClip>("Hunting Party"), // 150
                LoadAsset<AudioClip>("Infraradiant"), // 151
                LoadAsset<AudioClip>("Inhuman Frequency"), // 152
                LoadAsset<AudioClip>("Landmass"),// 153
                LoadAsset<AudioClip>("Last Legs"), // 154
LoadAsset<AudioClip>("Melition"), // 155
LoadAsset<AudioClip>("Nectarium"), // 156
LoadAsset<AudioClip>("No One Rides For Free"), // 157
LoadAsset<AudioClip>("Penultimatum"), // 158
LoadAsset<AudioClip>("Sector Sweep"), // 159
LoadAsset<AudioClip>("Self Destruction"), // 160
LoadAsset<AudioClip>("Shuulathoi"), // 161
LoadAsset<AudioClip>("What Kind Of Hospital Is This"), // 162
LoadAsset<AudioClip>("Broken Stones"), // 163
LoadAsset<AudioClip>("Combat Knife"), // 164
LoadAsset<AudioClip>("Danger Rises"), // 165
LoadAsset<AudioClip>("Fee Figh Foe Fum"), // 166
LoadAsset<AudioClip>("Maze"), // 167
LoadAsset<AudioClip>("Monoterian Suspense"), // 168
LoadAsset<AudioClip>("Open The Valve"), // 169
LoadAsset<AudioClip>("Planet"), // 170
LoadAsset<AudioClip>("Prospero01"), // 171
LoadAsset<AudioClip>("Prospero02"), // 172
LoadAsset<AudioClip>("Race From Doom"), // 173
LoadAsset<AudioClip>("Scientific Proof"), // 174
LoadAsset<AudioClip>("Spooky Monastery"), // 175
LoadAsset<AudioClip>("The Geneworm"), // 176
LoadAsset<AudioClip>("The Pitdrone"), // 177
LoadAsset<AudioClip>("Ticking TimeBomb"), // 178
LoadAsset<AudioClip>("Traveling To Limbo"), // 179
LoadAsset<AudioClip>("Wastes Of Limbo"), // 180
LoadAsset<AudioClip>("Welcome To City 17"), // 181
LoadAsset<AudioClip>("Striderization") // 182
            };


            SuspenceClips = new AudioClip[]
            {
                    LoadAsset<AudioClip>("Suspense01"),
                    LoadAsset<AudioClip>("Suspense02"),
                    LoadAsset<AudioClip>("Suspense03"),
                    LoadAsset<AudioClip>("Suspense05"),
                    LoadAsset<AudioClip>("Suspense07"),
            };

            XenPlantLightactivationSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("xpl_activation1"),
                    LoadAsset<AudioClip>("xpl_activation2"),
                    LoadAsset<AudioClip>("xpl_activation3"),
            };
            XenPlantLightambientSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("xpl_ambient1"),
                    LoadAsset<AudioClip>("xpl_ambient2"),
                    LoadAsset<AudioClip>("xpl_ambient3"),
            };

            AlienControlleralertSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("controller_con_alert1"),
                    LoadAsset<AudioClip>("controller_con_alert2"),
                    LoadAsset<AudioClip>("controller_con_alert3"),
            };

            AlienControllerdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("controller_con_die1"),
            };

            AlienControlleridleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("controller_con_idle1"),
                    LoadAsset<AudioClip>("controller_con_idle2"),
            };

            AlienControllerattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("controller_con_lift1"),
                    LoadAsset<AudioClip>("controller_con_lift2"),
                    LoadAsset<AudioClip>("controller_con_throw1"),
                    LoadAsset<AudioClip>("controller_energyorb_exp"),
                    LoadAsset<AudioClip>("controller_energyorb_exp2"),
                    LoadAsset<AudioClip>("controller_energyorb_exp3"),
                    LoadAsset<AudioClip>("controller_energyorb_loop"),
            };

            AlienControllerpainSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("controller_con_pain1"),
                    LoadAsset<AudioClip>("controller_con_pain2"),
                    LoadAsset<AudioClip>("controller_con_pain3"),
            };

            // HUNT SOUNDS
            SnarkhuntSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("snark_hunt1"),
                    LoadAsset<AudioClip>("snark_hunt2"),
                    LoadAsset<AudioClip>("snark_hunt3"),
                    LoadAsset<AudioClip>("snark_hunt4"),
            };

            // BOUNCE / BITE SOUNDS
            SnarkbounceSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("snark_bite01"),
                    LoadAsset<AudioClip>("snark_bite02"),
                    LoadAsset<AudioClip>("snark_bite03"),
                    LoadAsset<AudioClip>("snark_bite04"),
                    LoadAsset<AudioClip>("snark_bite05"),
            };

            // DEPLOY SOUND
            SnarkdeploySound = LoadAsset<AudioClip>("snark_deploy1");

            // DEATH SOUND
            SnarkdeathSound = LoadAsset<AudioClip>("snark_die1");

            // EXPLOSION SOUND
            SnarkexplosionSound = LoadAsset<AudioClip>("snark_blast1");

            // IDLE / BREAK SOUNDS
            SNidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("sn_hunt1"),
                    LoadAsset<AudioClip>("sn_hunt2"),
                    LoadAsset<AudioClip>("sn_hunt3"),
                    LoadAsset<AudioClip>("sn_hunt4"),
            };

            // DEATH / HUNT SOUNDS
            SNdeathSound = new AudioClip[]
            {
                    LoadAsset<AudioClip>("sn_break01"),
                    LoadAsset<AudioClip>("sn_break02"),
            };

            ControlSphereidleSounds = new AudioClip[]
{
    LoadAsset<AudioClip>("sph_idle1"),
    LoadAsset<AudioClip>("sph_idle2"),
};

            ControlSpherealertSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("sph_alert1"),
            };

            ControlSphereattackSounds = new AudioClip[]
            {
                // none listed — leave empty unless you add attack clips
            };

            ControlSpherepainSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("sph_pain1"),
            };

            ControlSpheredeathSounds = new AudioClip[]
            {
                // none listed — leave empty unless you add death clips
            };

            ControlSpheremotorSound = LoadAsset<AudioClip>("sph_motor1");

            // IDLE
            PitdroneidleSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("pit_drone_idle1"),
    LoadAsset<AudioClip>("pit_drone_idle2"),
    LoadAsset<AudioClip>("pit_drone_idle3"),
            };

            // COMBAT IDLE (COMMUNICATION)
            PitdronecombatIdleSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("pit_drone_communicate1"),
    LoadAsset<AudioClip>("pit_drone_communicate2"),
    LoadAsset<AudioClip>("pit_drone_communicate3"),
    LoadAsset<AudioClip>("pit_drone_communicate4"),
            };

            // ALERT
            PitdronealertSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("pit_drone_alert1"),
    LoadAsset<AudioClip>("pit_drone_alert2"),
    LoadAsset<AudioClip>("pit_drone_alert3"),
            };

            // MELEE ATTACK
            PitdronemeleeAttackSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("pit_drone_melee_attack1"),
    LoadAsset<AudioClip>("pit_drone_melee_attack2"),
            };

            // RANGED ATTACK (SPIKE)
            PitdronerangedAttackSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("pit_drone_attack_spike1"),
    LoadAsset<AudioClip>("pit_drone_attack_spike2"),
            };

            // PAIN
            PitdronepainSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("pit_drone_pain1"),
    LoadAsset<AudioClip>("pit_drone_pain2"),
    LoadAsset<AudioClip>("pit_drone_pain3"),
    LoadAsset<AudioClip>("pit_drone_pain4"),
            };

            // DEATH
            PitdronedeathSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("pit_drone_die1"),
    LoadAsset<AudioClip>("pit_drone_die2"),
    LoadAsset<AudioClip>("pit_drone_die3"),
            };

            // HUNT / TRACKING
            PitdronefootstepSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("pit_drone_hunt1"),
    LoadAsset<AudioClip>("pit_drone_hunt2"),
    LoadAsset<AudioClip>("pit_drone_hunt3"),
            };

            // EAT
            PitdroneeatSound = LoadAsset<AudioClip>("pit_drone_eat");

            drip3 = LoadAsset<AudioClip>("drip3");

            AttackChopperCommentary = LoadAsset<AudioClip>("AttackChopperCommentary");
            DropshipCommentary = LoadAsset<AudioClip>("DropshipCommentry");
            GunshipCommentary = LoadAsset<AudioClip>("GunshipCommentary");
            HeadcrabCommentary = LoadAsset<AudioClip>("HeadcrabCommentary");
            HeadcrabCanisterCommentary = LoadAsset<AudioClip>("HeadcrabCanister");
            HoundeyeCommentary = LoadAsset<AudioClip>("HoundeyeCommentary");

            TentaclealertSounds = new AudioClip[]
            {
                                                                                                        // there are 10 of these
                    LoadAsset<AudioClip>("tent_sing_close1"),
                    LoadAsset<AudioClip>("tent_sing_close2"),
                    LoadAsset<AudioClip>("tent_sing_close3"),
                    LoadAsset<AudioClip>("tent_sing_close4"),
                    LoadAsset<AudioClip>("tent_sing_close5"),
                    LoadAsset<AudioClip>("tent_sing_close6"),
                    LoadAsset<AudioClip>("tent_sing_close7"),
                    LoadAsset<AudioClip>("tent_sing_close8"),
                    LoadAsset<AudioClip>("tent_sing_close9"),
                    LoadAsset<AudioClip>("tent_sing_close10"),
            };

            TentaclestrikeSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("tent_strike1e"),
                    LoadAsset<AudioClip>("tent_strike1g"),
                    LoadAsset<AudioClip>("tent_strike2"),
                    LoadAsset<AudioClip>("tent_strike3"),
                    LoadAsset<AudioClip>("tent_strike4"),
                    LoadAsset<AudioClip>("tent_strike5"),
            };

            TentacletapSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("tent_strike_far1"),
                    LoadAsset<AudioClip>("tent_strike_far2"),
                    LoadAsset<AudioClip>("tent_strike_far3"),
            };
            TentacleroarSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("tent_sing3"),
                    LoadAsset<AudioClip>("tent_sing2"),
            };

            TentaclesearchSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("tent_search4"),
                    LoadAsset<AudioClip>("tent_search5"),
            };

            TentaclemoveSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("tent_move1"),
                    LoadAsset<AudioClip>("tent_move2"),
                    LoadAsset<AudioClip>("tent_move3"),
            };

            TentacleambientSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("tent_swoosh1"),
                    LoadAsset<AudioClip>("tent_swoosh2"),
                    LoadAsset<AudioClip>("tent_swoosh3"),
                    LoadAsset<AudioClip>("tent_sing1"),
                    LoadAsset<AudioClip>("tent_moveloop1"),
                    LoadAsset<AudioClip>("tent_move4"),
            };

            ChumtoadidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("toad_deploy1"),
                    LoadAsset<AudioClip>("toad_hunt1"),
                    LoadAsset<AudioClip>("toad_hunt2wav"),
            };

            ChumtoadalertSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("toad_idle1"),
            };

            ChumtoaddeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("toad_die1"),
            };

            PistolshootSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("pistol_fire2"),
            };
            PistolreloadSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("pistol_reload1"),
            };
            PistolemptyClickSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("pistol_empty"),
            };

            humanGruntidleQuestions = new AudioClip[]
{
            LoadAsset<AudioClip>("hg_question01"),
            LoadAsset<AudioClip>("hg_question02"),
            LoadAsset<AudioClip>("hg_question03"),
            LoadAsset<AudioClip>("hg_question04"),
            LoadAsset<AudioClip>("hg_question05")
};

            humanGruntidleAnswers = new AudioClip[]
            {
            LoadAsset<AudioClip>("hg_answer01"),
            LoadAsset<AudioClip>("hg_answer02"),
            LoadAsset<AudioClip>("hg_answer03"),
            LoadAsset<AudioClip>("hg_answer04"),
            LoadAsset<AudioClip>("hg_answer05_var01")
            };

            humanGruntcheckInSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("hg_check01"),
            LoadAsset<AudioClip>("hg_check02"),
            LoadAsset<AudioClip>("hg_check03"),
            LoadAsset<AudioClip>("hg_check04")
            };

            humanGruntclearSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("hg_clear01"),
            LoadAsset<AudioClip>("hg_clear02"),
            LoadAsset<AudioClip>("hg_clear07"),
            LoadAsset<AudioClip>("hg_clear08")
            };

            humanGruntplayerSpottedSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("hg_alert01"),
            LoadAsset<AudioClip>("hg_alert02"),
            LoadAsset<AudioClip>("hg_alert03"),
            LoadAsset<AudioClip>("hg_alert04")
            };

            humanGruntalienSpottedSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("hg_monst01"),
            LoadAsset<AudioClip>("hg_monst02"),
            LoadAsset<AudioClip>("hg_monst03"),
            LoadAsset<AudioClip>("hg_monst04")
            };

            humanGruntchargingSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("hg_charge01"),
            LoadAsset<AudioClip>("hg_charge02"),
            LoadAsset<AudioClip>("hg_charge03"),
            LoadAsset<AudioClip>("hg_charge04"),
            LoadAsset<AudioClip>("hg_charge05")
            };

            humanGrunttauntSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("hg_taunt01"),
            LoadAsset<AudioClip>("hg_taunt03"),
            LoadAsset<AudioClip>("hg_taunt04"),
            LoadAsset<AudioClip>("hg_taunt05"),
            LoadAsset<AudioClip>("hg_taunt06"),
            LoadAsset<AudioClip>("hg_taunt07")
            };

            humanGruntcoverSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("hg_cover01"),
            LoadAsset<AudioClip>("hg_cover02"),
            LoadAsset<AudioClip>("hg_cover03"),
            LoadAsset<AudioClip>("hg_cover04"),
            LoadAsset<AudioClip>("hg_cover05")
            };

            humanGruntgrenadeThrowSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("hg_throw01"),
            LoadAsset<AudioClip>("hg_throw02"),
            LoadAsset<AudioClip>("hg_throw03"),
            LoadAsset<AudioClip>("hg_throw04"),
            LoadAsset<AudioClip>("hg_throw05"),
            LoadAsset<AudioClip>("hg_throw06")
            };

            humanGruntgrenadeWarningSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("hg_gren01"),
            LoadAsset<AudioClip>("hg_gren02"),
            LoadAsset<AudioClip>("hg_gren03"),
            LoadAsset<AudioClip>("hg_gren04"),
            LoadAsset<AudioClip>("hg_gren05")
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
            LoadAsset<AudioClip>("hg_pain01"),
            LoadAsset<AudioClip>("hg_pain02"),
            LoadAsset<AudioClip>("hg_pain03"),
            LoadAsset<AudioClip>("hg_pain04"),
            LoadAsset<AudioClip>("hg_pain05"),
            LoadAsset<AudioClip>("hg_pain06"),
            LoadAsset<AudioClip>("hg_pain07")
            };

            humanGruntdeathSounds = new AudioClip[]
            {
            LoadAsset<AudioClip>("hg_gibdeath01"),
            LoadAsset<AudioClip>("hg_gibdeath02"),
            LoadAsset<AudioClip>("hg_gibdeath03"),
            LoadAsset<AudioClip>("hg_gibdeath04"),
            LoadAsset<AudioClip>("hg_gibdeath05"),
            LoadAsset<AudioClip>("hg_gibdeath06"),
            LoadAsset<AudioClip>("hg_gibdeath07"),
            LoadAsset<AudioClip>("hg_gibdeath08")
            };

            humanGruntfootstepSounds = new AudioClip[]
            {
                // TODO: no hg_footstep## clips exist
            };

            GSalertSounds = new AudioClip[]
            {
                LoadAsset<AudioClip>("see_enemy"),
            };

            gunship_belly_chargeUp = LoadAsset<AudioClip>("gs_charging");
            gunship_belly_attack = LoadAsset<AudioClip>("gs_fire");

            GSengineSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("dropship_dropping_pod_loop1"),
                    LoadAsset<AudioClip>("dropship_engine_distant_loop1"),
                    LoadAsset<AudioClip>("dropship_onground_loop1"),
            };

            GSmachineGunSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("attack_start2"),
                    LoadAsset<AudioClip>("attack_stop2"),
            };

            GenewormidleSounds = new AudioClip[]
{
    LoadAsset<AudioClip>("geneworm_idle1"),
    LoadAsset<AudioClip>("geneworm_idle2"),
    LoadAsset<AudioClip>("geneworm_idle3"),
    LoadAsset<AudioClip>("geneworm_idle4"),
};

            GenewormalertSounds = new AudioClip[]
            {
                // No separate alert files listed, could reuse idle or leave empty
            };

            GenewormattackSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("geneworm_attack_mounted_gun"),
    LoadAsset<AudioClip>("geneworm_attack_mounted_rocket"),
    LoadAsset<AudioClip>("geneworm_beam_attack"),
    LoadAsset<AudioClip>("geneworm_big_attack_forward"),
            };

            GenewormpainSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("geneworm_shot_in_eye"),
            };

            GenewormdeathSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("geneworm_death"),
            };

            GenewormentrySound = LoadAsset<AudioClip>("geneworm_entry");

            GenewormeyePainSound = LoadAsset<AudioClip>("geneworm_shot_in_eye");

            GenewormfinalPainSound = LoadAsset<AudioClip>("geneworm_final_pain1");

            GenewormfinalPainLoopSound = LoadAsset<AudioClip>("geneworm_final_pain2");

            GenewormfinalPainDestroySound = LoadAsset<AudioClip>("geneworm_final_pain3");

            GargauntuaidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gar_idle1"),
                    LoadAsset<AudioClip>("gar_idle2"),
                    LoadAsset<AudioClip>("gar_idle3"),
                    LoadAsset<AudioClip>("gar_idle4"),
                    LoadAsset<AudioClip>("gar_idle5"),
            };
            GargauntuaalertSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gar_alert1"),
                    LoadAsset<AudioClip>("gar_alert2"),
                    LoadAsset<AudioClip>("gar_alert3"),
            };
            GargauntuaattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gar_attack1"),
                    LoadAsset<AudioClip>("gar_attack2"),
                    LoadAsset<AudioClip>("gar_attack3"),
            };
            GargauntuapainSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gar_pain1"),
                    LoadAsset<AudioClip>("gar_pain2"),
                    LoadAsset<AudioClip>("gar_pain3"),
            };
            GargauntuaflameSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gar_flameon1"),
                    LoadAsset<AudioClip>("gar_flamerun1"),
                    LoadAsset<AudioClip>("gar_flameoff1"),
            };
            GargauntuafootstepSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gar_step1"),
                    LoadAsset<AudioClip>("gar_step2"),
            };
            GargauntuastompSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gar_stomp1"),
            };
            GargauntuadeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gar_die1"),
                    LoadAsset<AudioClip>("gar_die2"),
            };

            XenSporeambientSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("xenspore_ambient1"),
                    LoadAsset<AudioClip>("xenspore_ambient2"),
            };
            XenSporedamageSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("xenspore_damaged"),
            };
            XenSporereleaseSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("xenspore_release"),
            };

            scp096Sounds[0] = LoadAsset<AudioClip>("SCP-096 Ambience");
            scp096Sounds[1] = LoadAsset<AudioClip>("SCP-096 096_2 Edit");
            scp096Sounds[2] = LoadAsset<AudioClip>("096chase");

            scp173Sounds[0] = LoadAsset<AudioClip>("NeckSnap1");
            scp173Sounds[1] = LoadAsset<AudioClip>("NeckSnap2");
            scp173Sounds[2] = LoadAsset<AudioClip>("NeckSnap3");
            scp173Sounds[3] = LoadAsset<AudioClip>("NeckSnap4");
            scp173Sounds[4] = LoadAsset<AudioClip>("NeckSnap5");

            horrorSFX[0] = LoadAsset<AudioClip>("Horror0");
            horrorSFX[1] = LoadAsset<AudioClip>("Horror1");
            horrorSFX[2] = LoadAsset<AudioClip>("Horror2");
            horrorSFX[3] = LoadAsset<AudioClip>("Horror3");
            horrorSFX[4] = LoadAsset<AudioClip>("Horror4");
            horrorSFX[5] = LoadAsset<AudioClip>("Horror5");
            horrorSFX[6] = LoadAsset<AudioClip>("Horror6");
            horrorSFX[7] = LoadAsset<AudioClip>("Horror7");
            horrorSFX[8] = LoadAsset<AudioClip>("Horror8");
            horrorSFX[9] = LoadAsset<AudioClip>("Horror9");
            horrorSFX[10] = LoadAsset<AudioClip>("Horror10");
            horrorSFX[11] = LoadAsset<AudioClip>("Horror11");
            horrorSFX[12] = LoadAsset<AudioClip>("Horror12");
            horrorSFX[13] = LoadAsset<AudioClip>("Horror13");
            horrorSFX[14] = LoadAsset<AudioClip>("Horror14");
            horrorSFX[15] = LoadAsset<AudioClip>("Horror15");
            horrorSFX[16] = LoadAsset<AudioClip>("Horror16");
            horrorSFX[17] = LoadAsset<AudioClip>("Horror17");
            horrorSFX[18] = LoadAsset<AudioClip>("horror18");
            horrorSFX[19] = LoadAsset<AudioClip>("horror19");
            horrorSFX[20] = LoadAsset<AudioClip>("horror20");

            RollerMineidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("rm_rmine_seek_loop2"),
                    LoadAsset<AudioClip>("rm_rmine_blip1"),
                    LoadAsset<AudioClip>("rm_rmine_blip3"),
            };
            RollerMinetauntSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("rm_rmine_taunt1"),
                    LoadAsset<AudioClip>("rm_rmine_taunt2"),
            };
            RollerMineshockSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("rm_rmine_explode_shock1"),
            };
            RollerMinewarnSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("rm_rmine_predetonate"),
            };
            RollerMinehurtSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("rm_rmine_tossed1"),
            };
            RollerMineexplosionSounds = new AudioClip[] { RollerMineshockSounds[0] };
            RollerMinerollSound = LoadAsset<AudioClip>("rm_rmine_moveslow_loop1");
            RollerMinerollWithSpikesSound = LoadAsset<AudioClip>(
                "rm_rmine_movefast_loop1"
            );
            RollerMinepingSound = LoadAsset<AudioClip>("rm_rmine_chirp_quest1");
            RollerMineheldSound = RollerMinehurtSounds[0];

            ClassicCityScanneralertSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("scanner_siren1"),
                    LoadAsset<AudioClip>("scanner_siren2"),
                    LoadAsset<AudioClip>("scanner_alert1"),
                    LoadAsset<AudioClip>("cbot_servoscared"),
            };
            ClassicCityScannerflashSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("scanner_photo1"),
            };
            ClassicCityScanneridleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("scanner_blip1"),
                    LoadAsset<AudioClip>("combat_scan1"),
                    LoadAsset<AudioClip>("combat_scan2"),
                    LoadAsset<AudioClip>("combat_scan3"),
                    LoadAsset<AudioClip>("combat_scan4"),
                    LoadAsset<AudioClip>("scanner_talk1"),
                    LoadAsset<AudioClip>("scanner_talk2"),
            };
            ClassicCityScannerdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("cbot_discharge1"),
                    LoadAsset<AudioClip>("cbot_energyexplosion1"),
            };

            // you know whats next, im adding the city scanner so i gotta add the manhack too
            // gotta fucking love the manhack

            ManHackalertSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("mh_blade_snick1"),
            };

            ManHackattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("grind_flesh1"),
                    LoadAsset<AudioClip>("grind_flesh2"),
                    LoadAsset<AudioClip>("grind_flesh3"),
            };

            ManHackdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("bat_away"),
                    LoadAsset<AudioClip>("gib"),
            };

            ManHackidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("mh_engine_loop2"),
            };

            LeechalertSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("leech_alert"),
            };
            LeechattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("leech_bite1"),
                    LoadAsset<AudioClip>("leech_bite2"),
            };

            // alien grunt
            // Idle Sounds
            AlienGruntidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("agrunt_idle_1"),
                    LoadAsset<AudioClip>("agrunt_idle_2"),
                    LoadAsset<AudioClip>("agrunt_idle_3"),
                    LoadAsset<AudioClip>("agrunt_idle_4"),
                    LoadAsset<AudioClip>("agrunt_idle_5"),
                    LoadAsset<AudioClip>("agrunt_idle_6"),
                    LoadAsset<AudioClip>("agrunt_idle_7"),
                    LoadAsset<AudioClip>("agrunt_idle_8"),
                    LoadAsset<AudioClip>("agrunt_idle_9"),
            };

            // Alert / Angry Idle Sounds
            AlienGruntalertSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("agrunt_idle_angry_1"),
                    LoadAsset<AudioClip>("agrunt_idle_angry_2"),
                    LoadAsset<AudioClip>("agrunt_idle_angry_3"),
                    LoadAsset<AudioClip>("agrunt_idle_angry_4"),
            };

            // Melee Attack Sounds
            AlienGruntattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("agrunt_melee_attack_high_1"),
                    LoadAsset<AudioClip>("agrunt_melee_attack_high_2"),
                    LoadAsset<AudioClip>("agrunt_melee_attack_high_3"),
                    LoadAsset<AudioClip>("agrunt_melee_attack_low_1"),
                    LoadAsset<AudioClip>("agrunt_melee_attack_low_2"),
                    LoadAsset<AudioClip>("agrunt_melee_attack_low_3"),
                    LoadAsset<AudioClip>("agrunt_melee_attack_low_4"),
            };

            // Pain Sounds
            AlienGruntpainSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("agrunt_pain_1"),
                    LoadAsset<AudioClip>("agrunt_pain_2"),
                    LoadAsset<AudioClip>("agrunt_pain_3"),
                    LoadAsset<AudioClip>("agrunt_pain_4"),
            };

            // Death Sounds
            AlienGruntdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("agrunt_die_1"),
                    LoadAsset<AudioClip>("agrunt_die_2"),
                    LoadAsset<AudioClip>("agrunt_die_3"),
            };

            // Hornet Fire / Projectile Attack Sounds
            AlienGrunthornetFireSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("hh_single"),
            };

            // Footstep Sounds
            AlienGruntfootstepSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("agrunt_step_1"),
                    LoadAsset<AudioClip>("agrunt_step_2"),
                    LoadAsset<AudioClip>("agrunt_step_3"),
                    LoadAsset<AudioClip>("agrunt_step_4"),
                    LoadAsset<AudioClip>("agrunt_step_5"),
                    LoadAsset<AudioClip>("agrunt_step_6_new"),
                    LoadAsset<AudioClip>("agrunt_step_7_new"),
                    LoadAsset<AudioClip>("agrunt_step_8_new"),
                    LoadAsset<AudioClip>("agrunt_step_9_new"),
                    LoadAsset<AudioClip>("agrunt_step_10_new"),
            };

            // Charge Sounds
            AlienGruntattackHitSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("agrunt_charge_smack_1"),
                    LoadAsset<AudioClip>("agrunt_charge_smack_2"),
                    LoadAsset<AudioClip>("agrunt_charge_smack_3"),
            };

            AlienGruntattackMissSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("agrunt_charge_crash_1"),
            };

            // ALERT SOUNDS
            ZombiealertSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("zombie_alert1"),
                    LoadAsset<AudioClip>("zombie_alert2"),
                    LoadAsset<AudioClip>("zombie_alert05"),
                    LoadAsset<AudioClip>("zombie_alert06"),
                    LoadAsset<AudioClip>("zombie_alert07"),
                    LoadAsset<AudioClip>("zombie_alert08"),
            };

            // ATTACK SOUNDS
            ZombieattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("zombie_attack1"),
                    LoadAsset<AudioClip>("zombie_attack02"),
                    LoadAsset<AudioClip>("zombie_attack03"),
                    LoadAsset<AudioClip>("zombie_attack04"),
                    LoadAsset<AudioClip>("zombie_attack05"),
                    LoadAsset<AudioClip>("zombie_attack06"),
            };

            // ATTACK HIT SOUNDS
            ZombieattackHitSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("zombie_claw_strike1"),
                    LoadAsset<AudioClip>("zombie_claw_strike2"),
                    LoadAsset<AudioClip>("zombie_claw_strike3"),
            };

            // ATTACK MISS SOUNDS
            ZombieattackMissSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("zombie_claw_miss1"),
                    LoadAsset<AudioClip>("zombie_claw_miss2"),
            };

            // IDLE SOUNDS
            ZombieidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("zombie_idle1"),
                    LoadAsset<AudioClip>("zombie_idle2"),
                    LoadAsset<AudioClip>("zombie_idle3"),
                    LoadAsset<AudioClip>("zombie_idle4"),
                    LoadAsset<AudioClip>("zombie_idle5"),
                    LoadAsset<AudioClip>("zombie_idle6"),
            };

            // PAIN SOUNDS
            ZombiepainSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("zombie_pain1"),
                    LoadAsset<AudioClip>("zombie_pain2"),
                    LoadAsset<AudioClip>("zombie_pain3"),
                    LoadAsset<AudioClip>("zombie_pain4"),
                    LoadAsset<AudioClip>("zombie_pain5"),
                    LoadAsset<AudioClip>("zombie_pain6"),
                    LoadAsset<AudioClip>("zombie_pain07"),
                    LoadAsset<AudioClip>("zombie_pain08"),
                    LoadAsset<AudioClip>("zombie_pain09"),
                    LoadAsset<AudioClip>("zombie_pain10"),
            };
            // ALERT SOUNDS
            IchthyosauralertSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("ichy_alert1"),
                    LoadAsset<AudioClip>("ichy_alert2"),
                    LoadAsset<AudioClip>("ichy_alert3"),
            };

            // ATTACK SOUNDS
            IchthyosaurattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("ichy_attack1"),
                    LoadAsset<AudioClip>("ichy_attack2"),
            };

            // BITE SOUNDS
            IchthyosaurbiteSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("ichy_bite1"),
                    LoadAsset<AudioClip>("ichy_bite2"),
            };

            // IDLE SOUNDS
            IchthyosauridleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("ichy_idle1"),
                    LoadAsset<AudioClip>("ichy_idle2"),
                    LoadAsset<AudioClip>("ichy_idle3"),
                    LoadAsset<AudioClip>("ichy_idle4"),
            };

            // PAIN SOUNDS
            IchthyosaurpainSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("ichy_pain1"),
                    LoadAsset<AudioClip>("ichy_pain2"),
                    LoadAsset<AudioClip>("ichy_pain3"),
                    LoadAsset<AudioClip>("ichy_pain5"),
            };

            // DEATH SOUNDS
            IchthyosaurdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("ichy_die1"),
                    LoadAsset<AudioClip>("ichy_die2"),
                    LoadAsset<AudioClip>("ichy_die3"),
                    LoadAsset<AudioClip>("ichy_die4"),
            };

            striderFootstepSound = new[]
            {
                LoadAsset<AudioClip>("strider_step1"),
                LoadAsset<AudioClip>("strider_step2"),
                LoadAsset<AudioClip>("strider_step3"),
                LoadAsset<AudioClip>("strider_step4"),
                LoadAsset<AudioClip>("strider_step5"),
                LoadAsset<AudioClip>("strider_step6"),
            };
            striderMinigun = new[]
            {
                LoadAsset<AudioClip>("strider_minigun"),
                LoadAsset<AudioClip>("strider_minigun2"),
            };
            striderSkewerSound = new[]
            {
                LoadAsset<AudioClip>("strider_skewer1"),
            };
            striderAlert = new[]
            {
                LoadAsset<AudioClip>("striderx_alert2"),
                LoadAsset<AudioClip>("striderx_alert4"),
                LoadAsset<AudioClip>("striderx_alert5"),
                LoadAsset<AudioClip>("striderx_alert6"),
            };
            striderDeath = LoadAsset<AudioClip>("striderx_die1");
            striderPain = new[]
            {
                LoadAsset<AudioClip>("striderx_pain2"),
                LoadAsset<AudioClip>("striderx_pain5"),
                LoadAsset<AudioClip>("striderx_pain7"),
                LoadAsset<AudioClip>("striderx_pain8"),
            };

            Classic_StrideralertSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("vox_warning"),
                    LoadAsset<AudioClip>("vox_shoot_warning"),
                    LoadAsset<AudioClip>("vox_grunt"),
            };

            Classic_StriderwalkSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("combat_step_01"),
                    LoadAsset<AudioClip>("combat_step_02"),
                    LoadAsset<AudioClip>("combat_step_03"),
                    LoadAsset<AudioClip>("combat_step_04"),
                    LoadAsset<AudioClip>("combat_step_05"),
            };

            Classic_StridercannonSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("shoot_mech"),
                    LoadAsset<AudioClip>("shoot_mech_2"),
            };

            Classic_StriderShootWarningLayerSounds = new AudioClip[]
{
    LoadAsset<AudioClip>("shoot_warning_layer_01"),
    LoadAsset<AudioClip>("shoot_warning_layer_02"),
    LoadAsset<AudioClip>("shoot_warning_layer_03"),
}; // Strider shoot warning layers

            Classic_StriderBodyLoopSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("body_loop_a"),
    LoadAsset<AudioClip>("body_loop_b"),
            }; // Strider body loop

            Classic_StriderPingSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("ping_dry"),
    LoadAsset<AudioClip>("ping_wet"),
            }; // Strider ping

            Classic_StriderTargetAcquiredSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("target_acquired"),
    LoadAsset<AudioClip>("target_acquired_wet"),
            }; // Strider target acquired

            Classic_StriderMovementGruntSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("dry_01"),
    LoadAsset<AudioClip>("dry_02"),
    LoadAsset<AudioClip>("dry_03"),
    LoadAsset<AudioClip>("dry_04"),
    LoadAsset<AudioClip>("dry_05"),
    LoadAsset<AudioClip>("dry_06"),
    LoadAsset<AudioClip>("dry_07"),
    LoadAsset<AudioClip>("dry_08"),
    LoadAsset<AudioClip>("dry_09"),
    LoadAsset<AudioClip>("wet_01"),
    LoadAsset<AudioClip>("wet_02"),
    LoadAsset<AudioClip>("wet_03"),
    LoadAsset<AudioClip>("wet_04"),
    LoadAsset<AudioClip>("wet_05"),
    LoadAsset<AudioClip>("wet_06"),
    LoadAsset<AudioClip>("wet_07"),
    LoadAsset<AudioClip>("wet_08"),
    LoadAsset<AudioClip>("wet_09"),
            }; // Strider movement grunts

            Classic_StriderIdleVoxSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("vox_dry_01"),
    LoadAsset<AudioClip>("vox_dry_02"),
    LoadAsset<AudioClip>("vox_dry_03"),
    LoadAsset<AudioClip>("vox_dry_04"),
    LoadAsset<AudioClip>("vox_dry_05"),
    LoadAsset<AudioClip>("vox_dry_06"),
    LoadAsset<AudioClip>("vox_dry_07"),
    LoadAsset<AudioClip>("vox_dry_08"),
    LoadAsset<AudioClip>("vox_wet_01"),
    LoadAsset<AudioClip>("vox_wet_02"),
    LoadAsset<AudioClip>("vox_wet_03"),
    LoadAsset<AudioClip>("vox_wet_04"),
    LoadAsset<AudioClip>("vox_wet_05"),
    LoadAsset<AudioClip>("vox_wet_06"),
    LoadAsset<AudioClip>("vox_wet_07"),
    LoadAsset<AudioClip>("vox_wet_08"),
            }; // Strider idle vox

            Classic_StriderDamagedFlinchSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("flinch_01"),
    LoadAsset<AudioClip>("flinch_02"),
    LoadAsset<AudioClip>("flinch_03"),
    LoadAsset<AudioClip>("flinch_wet_01"),
    LoadAsset<AudioClip>("flinch_wet_02"),
    LoadAsset<AudioClip>("flinch_wet_03"),
            }; // Strider damaged flinch

            Classic_StriderdamageSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("striderx_pain2"),
                    LoadAsset<AudioClip>("striderx_pain5"),
                    LoadAsset<AudioClip>("striderx_pain7"),
                    LoadAsset<AudioClip>("striderx_pain8"),
            };

            Classic_StriderdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("striderx_die1"),
            };

            RocketLauncherSounds[0] = LoadAsset<AudioClip>("rocketfire1");
            CumLauncherSounds[0] = LoadAsset<AudioClip>("cumlaunch");

            Stasis_Freeze = LoadAsset<AudioClip>("statiscan_freeze");
            Stasis_Unfreeze = LoadAsset<AudioClip>("statiscan_unfreeze");
            Stasis_Grab = LoadAsset<AudioClip>("statiscan_grab");

            AntlionidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("antlion_idle1"),
                    LoadAsset<AudioClip>("antlion_idle2"),
                    LoadAsset<AudioClip>("antlion_idle3"),
                    LoadAsset<AudioClip>("antlion_idle4"),
                    LoadAsset<AudioClip>("antlion_idle5"),
            };
            AntlionattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("antlion_attack_double1"),
                    LoadAsset<AudioClip>("antlion_attack_double2"),
                    LoadAsset<AudioClip>("antlion_attack_double3"),
                    LoadAsset<AudioClip>("antlion_attack_single1"),
                    LoadAsset<AudioClip>("antlion_attack_single2"),
                    LoadAsset<AudioClip>("antlion_attack_single3"),
            };
            AntlionburrowSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("antlion_digdown1"),
            };
            AntlionemergeSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("antlion_digup1"),
            };
            AntlionchargeSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("antlion_distract1"),
            };
            AntliondeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("antlion_pain1"),
                    LoadAsset<AudioClip>("antlion_pain2"),
            };
            AntlionfootstepSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("antlion_foot1"),
                    LoadAsset<AudioClip>("antlion_foot2"),
                    LoadAsset<AudioClip>("antlion_foot3"),
                    LoadAsset<AudioClip>("antlion_foot4"),
            };

            AntlionGuardchargeSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("alg_shove1"),
            };
            AntlionGuarddeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("alg_antlion_guard_die1"),
                    LoadAsset<AudioClip>("alg_antlion_guard_die2"),
            };
            AntlionGuardfootstepSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("alg_foot_heavy1"),
                    LoadAsset<AudioClip>("alg_foot_heavy2"),
                    LoadAsset<AudioClip>("alg_foot_light1"),
                    LoadAsset<AudioClip>("alg_foot_light2"),
            };

            AntlionGuardidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("alg_growl_idle"),
            };

            AntlionGuardroarSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("alg_angry1"),
                    LoadAsset<AudioClip>("alg_angry2"),
                    LoadAsset<AudioClip>("alg_angry3"),
            };

            AntlionGuardslamSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("alg_shove1"),
            };

            MantaIdleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("mantis_fly"),
            };
            MantaAttackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("mantis_shoot"),
            };
            MantaDeathSounds = new AudioClip[] { MantaAttackSounds[0] };

            BarnacleidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("barnacle_pull1"),
                    LoadAsset<AudioClip>("barnacle_pull2"),
                    LoadAsset<AudioClip>("barnacle_pull3"),
            };

            BarnaclealertSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("barnacle_bark1"),
                    LoadAsset<AudioClip>("barnacle_bark2"),
            };

            BarnaclechewSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("barnacle_crunch2"),
                    LoadAsset<AudioClip>("barnacle_crunch3"),
            };

            BarnacledeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("barnacle_die1"),
                    LoadAsset<AudioClip>("barnacle_die2"),
            };

            GonarchalertSounds = new AudioClip[]                                                // new sounds, actually sounds like a crazy mother now
            {
                    LoadAsset<AudioClip>("gon_alert1"),
                    LoadAsset<AudioClip>("gon_alert2"),
                    LoadAsset<AudioClip>("gon_alert3"),
            };

            GonarchfootstepSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gon_step1"),
                    LoadAsset<AudioClip>("gon_step2"),
                    LoadAsset<AudioClip>("gon_step3"),
                    LoadAsset<AudioClip>("gon_step4"),
                    LoadAsset<AudioClip>("gon_step5"),
                    LoadAsset<AudioClip>("gon_step6"),
            };

            GonarchsackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gon_impact1"),
            };

            GonarchdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gon_death"),
                    LoadAsset<AudioClip>("gon_die1"),
                    LoadAsset<AudioClip>("gon_die2"),
            };

            GonarchattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gon_attack1"),
                    LoadAsset<AudioClip>("gon_attack2"),
                    LoadAsset<AudioClip>("gon_attack3"),
                    LoadAsset<AudioClip>("gon_attack4"),
                    LoadAsset<AudioClip>("gon_attack5"),
            };

            GonarchattackHitSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gon_swish1"),
                    LoadAsset<AudioClip>("gon_thump1"),
            };

            GonarchbirthSounds = new AudioClip[]                                                // so sexy :drooling_face: (I have a pregnancy fetish)
            {
                    LoadAsset<AudioClip>("gon_birth1"),
                    LoadAsset<AudioClip>("gon_birth2"),
                    LoadAsset<AudioClip>("gon_birth3"),
            };

            GonarchpainSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("gon_pain1"),
                    LoadAsset<AudioClip>("gon_pain2"),
                    LoadAsset<AudioClip>("gon_pain3"),
                    LoadAsset<AudioClip>("gon_pain4"),
                    LoadAsset<AudioClip>("gon_pain5"),
                    LoadAsset<AudioClip>("gon_pain6"),
                    LoadAsset<AudioClip>("gon_pain7"),
                    LoadAsset<AudioClip>("gon_pain8"),
            };

            GonarchLairSounds = new AudioClip[]
            {
                        LoadAsset<AudioClip>("gon_shield1"),
                        LoadAsset<AudioClip>("homing_beacon_h01"),
                        LoadAsset<AudioClip>("hub_energyburst02"),
                        LoadAsset<AudioClip>("tc_12_portalsuck"),
                        LoadAsset<AudioClip>("tc_14_beamhit"),
                        LoadAsset<AudioClip>("gon_breath3"),
                        LoadAsset<AudioClip>("gon_breath4"),
                        LoadAsset<AudioClip>("gon_roar1"),
            };

            PitwormidleSounds = new AudioClip[]
{
    LoadAsset<AudioClip>("pit_worm_idle1"),
    LoadAsset<AudioClip>("pit_worm_idle2"),
    LoadAsset<AudioClip>("pit_worm_idle3"),
};

            PitwormalertSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("pit_worm_alert"),
    LoadAsset<AudioClip>("pit_worm_alert(scream)"),
    LoadAsset<AudioClip>("pit_worm_angry1"),
    LoadAsset<AudioClip>("pit_worm_angry2"),
    LoadAsset<AudioClip>("pit_worm_angry3"),
            };

            PitwormmeleeAttackSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("pit_worm_attack_swipe1"),
    LoadAsset<AudioClip>("pit_worm_attack_swipe2"),
    LoadAsset<AudioClip>("pit_worm_attack_swipe3"),
            };

            PitwormrangedAttackSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("pit_worm_attack_eyeblast"),
    LoadAsset<AudioClip>("pit_worm_attack_eyeblast_impact"),
            };

            PitwormpainSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("pit_worm_flinch1"),
    LoadAsset<AudioClip>("pit_worm_flinch2"),
            };

            PitwormdeathSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("pit_worm_death"),
            };

            // IDLE
            VortigoreidleSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("voltigore_idle1"),
    LoadAsset<AudioClip>("voltigore_idle2"),
    LoadAsset<AudioClip>("voltigore_idle3"),
            };

            // ALERT
            VortigorealertSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("voltigore_alert1"),
    LoadAsset<AudioClip>("voltigore_alert2"),
    LoadAsset<AudioClip>("voltigore_alert3"),
            };

            // COMMUNICATION
            VortigorecommunicateSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("voltigore_communicate1"),
    LoadAsset<AudioClip>("voltigore_communicate2"),
    LoadAsset<AudioClip>("voltigore_communicate3"),
            };

            // MELEE ATTACK
            VortigoremeleeAttackSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("voltigore_attack_melee1"),
    LoadAsset<AudioClip>("voltigore_attack_melee2"),
            };

            // RANGED ATTACK (SHOCK)
            VortigorerangedAttackSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("voltigore_attack_shock"),
            };

            // PAIN
            VortigorepainSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("voltigore_pain1"),
    LoadAsset<AudioClip>("voltigore_pain2"),
    LoadAsset<AudioClip>("voltigore_pain3"),
    LoadAsset<AudioClip>("voltigore_pain4"),
            };

            // DEATH
            VortigoredeathSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("voltigore_die1"),
    LoadAsset<AudioClip>("voltigore_die2"),
    LoadAsset<AudioClip>("voltigore_die3"),
            };

            // FOOTSTEPS + RUN GRUNTS
            VortigorefootstepSounds = new AudioClip[]
            {
    LoadAsset<AudioClip>("voltigore_footstep1"),
    LoadAsset<AudioClip>("voltigore_footstep2"),
    LoadAsset<AudioClip>("voltigore_footstep3"),
    LoadAsset<AudioClip>("voltigore_run_grunt1"),
    LoadAsset<AudioClip>("voltigore_run_grunt2"),
            };

            // there are 9 idle sounds, the first one being vort_bm_idle01
            // automatically add them to VortigauntidleSounds array
            VortigauntidleSounds = new AudioClip[8];

            for (int i = 0; i < VortigauntidleSounds.Length; i++)
            {
                string clipName = $"vort_bm_idle{(i + 1).ToString("D2")}";
                VortigauntidleSounds[i] = LoadAsset<AudioClip>(clipName);
            }

            // same here, but with 5 + an extra one that has an 8 for some reason
            // first clip name is vort_bm_alert01
            VortigauntalertSounds = new AudioClip[6];

            for (int i = 0; i < VortigauntalertSounds.Length; i++)
            {
                string clipName =
                    i == 5 ? "vort_bm_alert08" : $"vort_bm_alert{(i + 1).ToString("D2")}";
                VortigauntalertSounds[i] = LoadAsset<AudioClip>(clipName);
            }

            VortigauntattackHitSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("vort_attack_shoot3"),
                    LoadAsset<AudioClip>("vort_attack_shoot4"),
            };
            VortigauntattackMissSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("vort_attack_shoot"),
                    LoadAsset<AudioClip>("vort_attack_shoot1"),
                    LoadAsset<AudioClip>("vort_attack_shoot2"),
            };
            VortigauntpainSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("vort_bm_pain01"),
                    LoadAsset<AudioClip>("vort_bm_pain02"),
                    LoadAsset<AudioClip>("vort_bm_pain03"),
                    LoadAsset<AudioClip>("vort_bm_pain04"),
            };
            VortigauntdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("vort_bm_death01"),
                    LoadAsset<AudioClip>("vort_bm_death02"),
                    LoadAsset<AudioClip>("vort_bm_death03"),
                    LoadAsset<AudioClip>("vort_bm_death04"),
                    LoadAsset<AudioClip>("vort_bm_death05"),
            };
            VortigauntzapSounds = VortigauntattackHitSounds;
            vorticahrge = LoadAsset<AudioClip>("warning_short_dry");
            zapCharge = LoadAsset<AudioClip>("attack_charge");
            zapDispell = LoadAsset<AudioClip>("vort_dispell");

            RoachwalkSounds = new AudioClip[]
            {
                        LoadAsset<AudioClip>("rch_walk"),
            };
            RoachsmashSounds = new AudioClip[]
            {
                        LoadAsset<AudioClip>("rch_smash"),
            };
            RoachdeathSounds = new AudioClip[]
            {
                        LoadAsset<AudioClip>("rch_die"),
            };

            TauCannonchargeSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("tau_gauss_spinup"),
            };
            TauCannonfireSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("tau_single"),
                    LoadAsset<AudioClip>("tau_single01"),
                    LoadAsset<AudioClip>("tau_single02"),
                    LoadAsset<AudioClip>("tau_single2"),
                    LoadAsset<AudioClip>("tau_single03"),
            };

            TauCannonaftershockSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("tau_gauss_undercharge"),
            };
            TauCannonoverchargeSound = LoadAsset<AudioClip>(
                "tau_gauss_overcharged"
            );
            TauCannonspinUpSound = TauCannonchargeSounds[0];

            // load all clips first
            List<AudioClip> clips = new List<AudioClip>();

            string[] names =
            {
    "fcitadel_10sectosingularity",
    "fcitadel_15sectosingularity",
    "fcitadel_1minutetosingularity",
    "fcitadel_2minutestosingularity",
    "fcitadel_30sectosingularity",
    "fcitadel_3minutestosingularity",
    "fcitadel_45sectosingularity",
    "fcitadel_confiscating",
    "fcitadel_confiscationfailure",
    "fcitadel_deploy",
    "fcitadel_transportsequence",
    "fprison_airwatchdispatched",
    "fprison_contactlostlandsea",
    "fprison_containexogens",
    "fprison_deployinb4",
    "fprison_deservicepoliticalconscripts",
    "fprison_detectionsystemsout",
    "fprison_dropforcesixandeight",
    "fprison_exogenbreach",
    "fprison_freemanlocated",
    "fprison_interfacebypass",
    "fprison_missionfailurereminder",
    "fprison_nonstandardexogen",
    "fprison_perimeterrestrictors",
    "fprison_restrictorsdisengaged",
    "f_anticitizenreport_spkr",
    "f_anticivil1_5_spkr",
    "f_anticivilevidence_3_spkr",
    "f_capitalmalcompliance_spkr",
    "f_ceaseevasionlevelfive_spkr",
    "f_citizenshiprevoked_6_spkr",
    "f_confirmcivilstatus_1_spkr",
    "f_evasionbehavior_2_spkr",
    "f_innactionisconspiracy_spkr",
    "f_localunrest_spkr",
    "f_protectionresponse_1_spkr",
    "f_protectionresponse_4_spkr",
    "f_protectionresponse_5_spkr",
    "f_rationunitsdeduct_3_spkr",
    "f_sociolevel1_4_spkr",
    "f_trainstation_assemble_spkr",
    "f_trainstation_assumepositions_spkr",
    "f_trainstation_cooperation_spkr",
    "f_trainstation_inform_spkr",
    "f_trainstation_offworldrelocation_spkr",
    "f_unrestprocedure1_spkr"
};

            foreach (string n in names)
            {
                AudioClip clip = LoadAsset<AudioClip>(n);
                if (clip == null)
                    continue;

                clips.Add(clip);
                Overwatch.Instance.soundEffects.Add(n, clip);
            }

            NihilanthattackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("nihilanth_attack01"),
                    LoadAsset<AudioClip>("nihilanth_attack02"),
                    LoadAsset<AudioClip>("nihilanth_attack03"),
            };
            NihilanthballSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("pportal_throw_attack01"),
            };
            NihilanthdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("nihilanth_death01"),
            };
            NihilanthlaughSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("nihilanth_chuckle01"),
                    LoadAsset<AudioClip>("nihilanth_chuckle02"),
                    LoadAsset<AudioClip>("nihilanth_chuckle03"),
                    LoadAsset<AudioClip>("nihilanth_chuckle04"),
            };
            NihilanthpainSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("nihilanth_pain01"),
            };
            NihilanthrechargeSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("breath1"),
            };
            NihilanthzapSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("pportal_hangloop"),
            };

            #region Scientist Sounds

            // lowk dr kleiner is hot asf
            ScientistidleSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("donuteater"),                                     // Do you know who ate all the donuts?
                    LoadAsset<AudioClip>("weartie"),                                        // Why do we all have to wear these ridiculous ties?
                    LoadAsset<AudioClip>("purereadings"),                                   // Wouldn't it be fantastic if we could get pure readings?
                    LoadAsset<AudioClip>("noidea"),                                         // You have no idea what is going on, do you?
                    LoadAsset<AudioClip>("nogrant"),                                        // Well, there goes our grant money.
                    LoadAsset<AudioClip>("newsample"),                                      // Any idea what this new sample is?
                    LoadAsset<AudioClip>("neverseen"),                                      // Facinating. I've never seen anything like it.
                    LoadAsset<AudioClip>("hungryyet"),                                      // Is anyone else getting hungry?
                    LoadAsset<AudioClip>("howinteresting"),                                 // How interesting, just look at that!
                    LoadAsset<AudioClip>("fascinating"),                                    // Don't you find this fascinating?
            };
            ScientistpanicSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("scream01"),
                    LoadAsset<AudioClip>("scream02"),
                    LoadAsset<AudioClip>("scream03"),
                    LoadAsset<AudioClip>("scream04"),
                    LoadAsset<AudioClip>("scream05"),
                    LoadAsset<AudioClip>("scream06"),
                    LoadAsset<AudioClip>("scream07"),
                    LoadAsset<AudioClip>("scream08"),
                    LoadAsset<AudioClip>("scream09"),
                    LoadAsset<AudioClip>("scream10"),
                    LoadAsset<AudioClip>("scream11"),
                    LoadAsset<AudioClip>("scream12"),
                    LoadAsset<AudioClip>("scream13"),
                    LoadAsset<AudioClip>("scream14"),
                    LoadAsset<AudioClip>("scream15"),
                    LoadAsset<AudioClip>("scream16"),
                    LoadAsset<AudioClip>("scream17"),
                    LoadAsset<AudioClip>("scream18"),
                    LoadAsset<AudioClip>("scream19"),
                    LoadAsset<AudioClip>("scream20"),
                    LoadAsset<AudioClip>("scream21"),
                    LoadAsset<AudioClip>("scream22"),
                    LoadAsset<AudioClip>("scream23"),
                    LoadAsset<AudioClip>("scream24"),
                    LoadAsset<AudioClip>("scream25"),
            };
            ScientistpainSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("pain1s"),
                    LoadAsset<AudioClip>("pain2s"),
                    LoadAsset<AudioClip>("pain3s"),
                    LoadAsset<AudioClip>("pain4s"),
                    LoadAsset<AudioClip>("pain5s"),
                    LoadAsset<AudioClip>("pain6s"),
                    LoadAsset<AudioClip>("pain7s"),
                    LoadAsset<AudioClip>("pain8s"),
                    LoadAsset<AudioClip>("pain9s"),
                    LoadAsset<AudioClip>("pain10s"),
            };
            ScientisthealSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("heal1"),
                    LoadAsset<AudioClip>("heal2"),
                    LoadAsset<AudioClip>("heal3"),
                    LoadAsset<AudioClip>("heal4"),
                    LoadAsset<AudioClip>("heal5"),
            };
            ScientistdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("die1"),
                    LoadAsset<AudioClip>("die2"),
                    LoadAsset<AudioClip>("die3"),
                    LoadAsset<AudioClip>("die4"),
            };
            ScientistfollowSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("yesletsgo"),                                      // "Yes, let's go!" shut the fuck up.
            };
            ScientiststaySounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("stop1"),
                    LoadAsset<AudioClip>("stop2"),
                    LoadAsset<AudioClip>("stop3"),
                    LoadAsset<AudioClip>("stop4"),
                    LoadAsset<AudioClip>("stop5"),
            };

            #endregion Scientist Sounds

            #region Barney Sounds

            BC_greetingSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("btfagget_hellonicesuit"),
                    LoadAsset<AudioClip>("btfagget_mrfreeman"),
                    LoadAsset<AudioClip>("btfagget_howdy"),
                    LoadAsset<AudioClip>("btfagget_howyoudoing"),
                    LoadAsset<AudioClip>("btfagget_heyfella"),
                    LoadAsset<AudioClip>("btfagget_heybuddy"),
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
                .Select(name => LoadAsset<AudioClip>(name))
                .ToArray();
            BC_followSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("btfagget_teamup1"),
                    LoadAsset<AudioClip>("btfagget_teamup2"),
            };
            BC_attackSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("btfagget_ba_attack1"),
            };
            BC_painSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("btfagget_ba_pain1"),
                    LoadAsset<AudioClip>("btfagget_ba_pain2"),
                    LoadAsset<AudioClip>("btfagget_ba_pain3"),
            };
            BC_deathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("btfagget_ba_die1"),
                    LoadAsset<AudioClip>("btfagget_ba_die2"),
                    LoadAsset<AudioClip>("btfagget_ba_die3"),
            };
            BC_shootSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("btfagget_ba_attack2"),                            // who the FUCK named barney bt fagget im coming for you
            };
            BC_angrySounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("btfagget_ba_pissme"),
            };

            #endregion Barney Sounds

            #region Turret Stuff

            TurretfireSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("turr_tu_fire1"),
            };
            TurretpingSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("turr_tu_ping"),
            };
            TurretactiveSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("turr_tu_active"),
                    LoadAsset<AudioClip>("turr_tu_active2"),
            };
            TurretdeathSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("turr_tu_die"),
                    LoadAsset<AudioClip>("turr_tu_die2"),
                    LoadAsset<AudioClip>("turr_tu_die3"),
            };
            TurretdeploySounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("turr_tu_deploy"),
            };
            TurretspinUpSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("turr_tu_spinup"),
            };
            TurretspinDownSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("turr_tu_spindown"),
            };
            TurretsearchSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("turr_tu_search"),
            };
            TurretalertSounds = new AudioClip[]
            {
                    LoadAsset<AudioClip>("turr_tu_alert"),
            };

            #endregion Turret Stuff

            var hevSuit = new GameObject("H.E.V MARK 4").AddComponent<HEVSuit>();

            hevSuit.soundPlayer = hevSuit.gameObject.AddComponent<AudioSource>();
            hevSuit.soundPlayer.outputAudioMixerGroup = mainMixer.FindMatchingGroups("HEV")[0];
            hevSuit.GeigerSource = hevSuit.gameObject.AddComponent<AudioSource>();
            hevSuit.GeigerSource.outputAudioMixerGroup = mainMixer.FindMatchingGroups("HEV")[0];
            hevSuit.GeigerClipsLow = new AudioClip[]
            {
                    LoadAsset<AudioClip>("geiger1"),
                    LoadAsset<AudioClip>("geiger2"),
            };
            hevSuit.GeigerClipsHigh = new AudioClip[]
            {
                    LoadAsset<AudioClip>("geiger3"),
                    LoadAsset<AudioClip>("geiger4"),
            };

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
                    AudioClip clip = LoadAsset<AudioClip>(assetPath);
                    string key = fileName.Substring(4);
                    hevSuit.soundEffects[key] = clip;
                    hevSuit.captionTokens[clip] = key;
                }
            }
            displacerCannonObject = LoadAsset<GameObject>("Displacer_P");
            displacerCannonProjectilePrefab = LoadAsset<GameObject>("DisplacerShot_P");
            displacerCannonBoomPrefab = LoadAsset<GameObject>("DisplacerCumshot_P");
            displacerCannonAudioClips.Add("displacer_self", LoadAsset<AudioClip>("displacer_self"));
            displacerCannonAudioClips.Add("displacer_spin", LoadAsset<AudioClip>("displacer_spin"));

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
                    tempHEV.Add(LoadAsset<AudioClip>(assetPath));
                }
            }

            achiveGotten = LoadAsset<AudioClip>("achievement");
            screenShot = LoadAsset<AudioClip>("camera1");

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
                    AudioClip clip = LoadAsset<AudioClip>(assetPath);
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
                    AudioClip clip = LoadAsset<AudioClip>(assetPath);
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
                    AudioClip clip = LoadAsset<AudioClip>(assetPath);
                    string key = fileName.Substring(5);
                    bmas.soundEffects[key] = clip;
                }
            }

            gibSound = LoadAsset<AudioClip>("nppl_gib");

            Music2D = new GameObject("GPhys Music Player").AddComponent<AudioSource>();
            Music2D.outputAudioMixerGroup = mainMixer.FindMatchingGroups("Music")[0];
            Suspence2D = new GameObject("GPhys Suspence Player").AddComponent<AudioSource>();
            Horror2D = new GameObject("GPhys Horror Player").AddComponent<AudioSource>();

            SpawnSFX = LoadAsset<AudioClip>("airboat_gun_lastshot2");
            boomSFX = LoadAsset<AudioClip>("explode00");
            RocketLauncherSounds[1] = boomSFX;                                                  // ???? why???
                                                                                                // why not :3
            Debug.Log("Loaded audio clips successfully.");
        }

        public void LoadImpactSounds(ImpactSoundManager manager)
        {
            AudioClip LoadAsset(string name)
            {
                AudioClip clip = LoadAsset<AudioClip>(name);
                if (clip == null)
                {
                    Debug.LogWarning($"Failed to load impact sound asset: {name}");
                    return null;
                }
                return clip;
            }

            manager.RegisterWhoosh(new AudioClip[] { LoadAsset<AudioClip>("bulletltor03"),
                LoadAsset<AudioClip>("bulletltor04"),
            LoadAsset<AudioClip>("bulletltor05"),
            LoadAsset<AudioClip>("bulletltor06"),
            LoadAsset<AudioClip>("bulletltor07"),
            LoadAsset<AudioClip>("bulletltor09"),
            LoadAsset<AudioClip>("bulletltor10"),
            LoadAsset<AudioClip>("bulletltor11"),
            LoadAsset<AudioClip>("bulletltor12"),
            LoadAsset<AudioClip>("bulletltor13"),
            LoadAsset<AudioClip>("bulletltor14"),});
            manager.RegisterTink(new AudioClip[] { LoadAsset<AudioClip>("ric1"), LoadAsset<AudioClip>("ric2"), LoadAsset<AudioClip>("ric3"), LoadAsset<AudioClip>("ric4"), LoadAsset<AudioClip>("ric5"), });

            manager.RegisterSurface(SurfaceType.Body, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("body_medium_impact_hard1"),
                    LoadAsset("body_medium_impact_hard2"),
                    LoadAsset("body_medium_impact_hard3"),
                    LoadAsset("body_medium_impact_hard4"),
                    LoadAsset("body_medium_impact_hard5"),
                    LoadAsset("body_medium_impact_hard6")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("body_medium_impact_soft1"),
                    LoadAsset("body_medium_impact_soft2"),
                    LoadAsset("body_medium_impact_soft3"),
                    LoadAsset("body_medium_impact_soft4"),
                    LoadAsset("body_medium_impact_soft5"),
                    LoadAsset("body_medium_impact_soft6"),
                    LoadAsset("body_medium_impact_soft7")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("body_medium_break2"),
                    LoadAsset("body_medium_break3"),
                    LoadAsset("body_medium_break4")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("body_medium_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("body_medium_scrape_smooth_loop1") }
            });

            manager.RegisterSurface(SurfaceType.Cardboard, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("cardboard_box_impact_hard1"),
                    LoadAsset("cardboard_box_impact_hard2"),
                    LoadAsset("cardboard_box_impact_hard3"),
                    LoadAsset("cardboard_box_impact_hard4"),
                    LoadAsset("cardboard_box_impact_hard5"),
                    LoadAsset("cardboard_box_impact_hard6"),
                    LoadAsset("cardboard_box_impact_hard7")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("cardboard_box_impact_soft1"),
                    LoadAsset("cardboard_box_impact_soft2"),
                    LoadAsset("cardboard_box_impact_soft3"),
                    LoadAsset("cardboard_box_impact_soft4"),
                    LoadAsset("cardboard_box_impact_soft5"),
                    LoadAsset("cardboard_box_impact_soft6"),
                    LoadAsset("cardboard_box_impact_soft7")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("cardboard_box_impact_bullet1"),
                    LoadAsset("cardboard_box_impact_bullet2"),
                    LoadAsset("cardboard_box_impact_bullet3"),
                    LoadAsset("cardboard_box_impact_bullet4"),
                    LoadAsset("cardboard_box_impact_bullet5")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("cardboard_box_break1"),
                    LoadAsset("cardboard_box_break2"),
                    LoadAsset("cardboard_box_break3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("cardboard_box_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("cardboard_box_scrape_smooth_loop1") }
            });

            manager.RegisterSurface(SurfaceType.Concrete, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("concrete_impact_hard1"),
                    LoadAsset("concrete_impact_hard2"),
                    LoadAsset("concrete_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("concrete_impact_soft1"),
                    LoadAsset("concrete_impact_soft2"),
                    LoadAsset("concrete_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("concrete_impact_bullet1"),
                    LoadAsset("concrete_impact_bullet2"),
                    LoadAsset("concrete_impact_bullet3"),
                    LoadAsset("concrete_impact_bullet4")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("concrete_break2"),
                    LoadAsset("concrete_break3")
                },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("concrete_scrape_smooth_loop1") }
            });

            manager.RegisterSubSurface("boulder", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("boulder_impact_hard1"),
                    LoadAsset("boulder_impact_hard2"),
                    LoadAsset("boulder_impact_hard3"),
                    LoadAsset("boulder_impact_hard4")
                }
            });

            manager.RegisterSubSurface("rock", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("rock_impact_hard1"),
                    LoadAsset("rock_impact_hard2"),
                    LoadAsset("rock_impact_hard3"),
                    LoadAsset("rock_impact_hard4"),
                    LoadAsset("rock_impact_hard5"),
                    LoadAsset("rock_impact_hard6")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("rock_impact_soft1"),
                    LoadAsset("rock_impact_soft2"),
                    LoadAsset("rock_impact_soft3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("rock_scrape_rough_loop1") }
            });

            manager.RegisterSubSurface("concrete_block", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("concrete_block_impact_hard1"),
                    LoadAsset("concrete_block_impact_hard2"),
                    LoadAsset("concrete_block_impact_hard3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("concrete_block_scrape_rough_loop1") }
            });

            manager.RegisterSurface(SurfaceType.Flesh, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("flesh_impact_hard1"),
                    LoadAsset("flesh_impact_hard2"),
                    LoadAsset("flesh_impact_hard3"),
                    LoadAsset("flesh_impact_hard4"),
                    LoadAsset("flesh_impact_hard5"),
                    LoadAsset("flesh_impact_hard6")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("flesh_impact_bullet1"),
                    LoadAsset("flesh_impact_bullet2"),
                    LoadAsset("flesh_impact_bullet3"),
                    LoadAsset("flesh_impact_bullet4"),
                    LoadAsset("flesh_impact_bullet5")
                },
                Break = new AudioClip[] { LoadAsset("flesh_bloody_break") },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("flesh_scrape_rough_loop") }
            });

            manager.RegisterSubSurface("flesh_squishy", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("flesh_squishy_impact_hard1"),
                    LoadAsset("flesh_squishy_impact_hard2"),
                    LoadAsset("flesh_squishy_impact_hard3"),
                    LoadAsset("flesh_squishy_impact_hard4")
                }
            });

            manager.RegisterSubSurface("flesh_strider", new SurfaceSoundData
            {
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("flesh_strider_impact_bullet1"),
                    LoadAsset("flesh_strider_impact_bullet2"),
                    LoadAsset("flesh_strider_impact_bullet3")
                }
            });

            manager.RegisterSurface(SurfaceType.Glass, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("glass_impact_hard1"),
                    LoadAsset("glass_impact_hard2"),
                    LoadAsset("glass_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("glass_impact_soft1"),
                    LoadAsset("glass_impact_soft2"),
                    LoadAsset("glass_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("glass_impact_bullet1"),
                    LoadAsset("glass_impact_bullet2"),
                    LoadAsset("glass_impact_bullet3"),
                    LoadAsset("glass_impact_bullet4")
                }
            });

            manager.RegisterSubSurface("glass_bottle", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("glass_bottle_impact_hard1"),
                    LoadAsset("glass_bottle_impact_hard2"),
                    LoadAsset("glass_bottle_impact_hard3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("glass_bottle_break1"),
                    LoadAsset("glass_bottle_break2")
                }
            });

            manager.RegisterSubSurface("glass_cup", new SurfaceSoundData
            {
                Break = new AudioClip[]
                {
                    LoadAsset("glass_cup_break1"),
                    LoadAsset("glass_cup_break2")
                }
            });

            manager.RegisterSubSurface("glass_sheet", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("glass_sheet_impact_hard1"),
                    LoadAsset("glass_sheet_impact_hard2"),
                    LoadAsset("glass_sheet_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("glass_sheet_impact_soft1"),
                    LoadAsset("glass_sheet_impact_soft2"),
                    LoadAsset("glass_sheet_impact_soft3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("glass_sheet_break1"),
                    LoadAsset("glass_sheet_break2"),
                    LoadAsset("glass_sheet_break3")
                },
                Footstep = new AudioClip[]
                {
                    LoadAsset("glass_sheet_step1"),
                    LoadAsset("glass_sheet_step2"),
                    LoadAsset("glass_sheet_step3"),
                    LoadAsset("glass_sheet_step4")
                }
            });

            manager.RegisterSubSurface("glass_largesheet", new SurfaceSoundData
            {
                Break = new AudioClip[]
                {
                    LoadAsset("glass_largesheet_break1"),
                    LoadAsset("glass_largesheet_break2"),
                    LoadAsset("glass_largesheet_break3")
                }
            });

            manager.RegisterSubSurface("glass_pottery", new SurfaceSoundData
            {
                Break = new AudioClip[]
                {
                    LoadAsset("glass_pottery_break1"),
                    LoadAsset("glass_pottery_break2"),
                    LoadAsset("glass_pottery_break3"),
                    LoadAsset("glass_pottery_break4")
                }
            });

            manager.RegisterSurface(SurfaceType.Metal, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_solid_impact_hard1"),
                    LoadAsset("metal_solid_impact_hard4"),
                    LoadAsset("metal_solid_impact_hard5")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_solid_impact_soft1"),
                    LoadAsset("metal_solid_impact_soft2"),
                    LoadAsset("metal_solid_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("metal_solid_impact_bullet1"),
                    LoadAsset("metal_solid_impact_bullet2"),
                    LoadAsset("metal_solid_impact_bullet3"),
                    LoadAsset("metal_solid_impact_bullet4")
                },
                Strain = new AudioClip[]
                {
                    LoadAsset("metal_solid_strain1"),
                    LoadAsset("metal_solid_strain2"),
                    LoadAsset("metal_solid_strain3"),
                    LoadAsset("metal_solid_strain4"),
                    LoadAsset("metal_solid_strain5")
                }
            });

            manager.RegisterSubSurface("metal_barrel", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_barrel_impact_hard1"),
                    LoadAsset("metal_barrel_impact_hard2"),
                    LoadAsset("metal_barrel_impact_hard3"),
                    LoadAsset("metal_barrel_impact_hard5"),
                    LoadAsset("metal_barrel_impact_hard6"),
                    LoadAsset("metal_barrel_impact_hard7")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_barrel_impact_soft1"),
                    LoadAsset("metal_barrel_impact_soft2"),
                    LoadAsset("metal_barrel_impact_soft3"),
                    LoadAsset("metal_barrel_impact_soft4")
                }
            });

            manager.RegisterSubSurface("metal_box", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_box_impact_hard1"),
                    LoadAsset("metal_box_impact_hard2"),
                    LoadAsset("metal_box_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_box_impact_soft1"),
                    LoadAsset("metal_box_impact_soft2"),
                    LoadAsset("metal_box_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("metal_box_impact_bullet1"),
                    LoadAsset("metal_box_impact_bullet2"),
                    LoadAsset("metal_box_impact_bullet3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("metal_box_break1"),
                    LoadAsset("metal_box_break2")
                },
                ScrapeRoughLoop = new AudioClip[]
                {
                    LoadAsset("metal_box_scrape_rough_loop1"),
                    LoadAsset("metal_box_scrape_rough_loop2")
                },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("metal_box_scrape_smooth_loop1") },
                Strain = new AudioClip[]
                {
                    LoadAsset("metal_box_strain1"),
                    LoadAsset("metal_box_strain2"),
                    LoadAsset("metal_box_strain3"),
                    LoadAsset("metal_box_strain4")
                },
                Footstep = new AudioClip[]
                {
                    LoadAsset("metal_box_footstep1"),
                    LoadAsset("metal_box_footstep2"),
                    LoadAsset("metal_box_footstep3"),
                    LoadAsset("metal_box_footstep4")
                }
            });

            manager.RegisterSubSurface("metal_canister", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_canister_impact_hard1"),
                    LoadAsset("metal_canister_impact_hard2"),
                    LoadAsset("metal_canister_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_canister_impact_soft1"),
                    LoadAsset("metal_canister_impact_soft2"),
                    LoadAsset("metal_canister_impact_soft3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("canister_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("canister_scrape_smooth_loop1") }
            });

            manager.RegisterSubSurface("metal_chainlink", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_chainlink_impact_hard1"),
                    LoadAsset("metal_chainlink_impact_hard2"),
                    LoadAsset("metal_chainlink_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_chainlink_impact_soft1"),
                    LoadAsset("metal_chainlink_impact_soft2"),
                    LoadAsset("metal_chainlink_impact_soft3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("metal_chainlink_scrape_rough_loop1") }
            });

            manager.RegisterSubSurface("metal_computer", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_computer_impact_hard1"),
                    LoadAsset("metal_computer_impact_hard2"),
                    LoadAsset("metal_computer_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_computer_impact_soft1"),
                    LoadAsset("metal_computer_impact_soft2"),
                    LoadAsset("metal_computer_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("metal_computer_impact_bullet1"),
                    LoadAsset("metal_computer_impact_bullet2"),
                    LoadAsset("metal_computer_impact_bullet3")
                }
            });

            manager.RegisterSubSurface("metal_grate", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_grate_impact_hard1"),
                    LoadAsset("metal_grate_impact_hard2"),
                    LoadAsset("metal_grate_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_grate_impact_soft1"),
                    LoadAsset("metal_grate_impact_soft2"),
                    LoadAsset("metal_grate_impact_soft3")
                }
            });

            manager.RegisterSubSurface("metal_grenade", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_grenade_impact_hard1"),
                    LoadAsset("metal_grenade_impact_hard2"),
                    LoadAsset("metal_grenade_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("metal_grenade_impact_soft1"),
                    LoadAsset("metal_grenade_impact_soft2"),
                    LoadAsset("metal_grenade_impact_soft3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("metal_grenade_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("metal_grenade_scrape_smooth_loop1") }
            });

            manager.RegisterSubSurface("metal_sheet", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("metal_sheet_impact_hard2"),
                    LoadAsset("metal_sheet_impact_hard6"),
                    LoadAsset("metal_sheet_impact_hard7"),
                    LoadAsset("metal_sheet_impact_hard8")
                },
                ImpactSoft = new AudioClip[] { LoadAsset("metal_sheet_impact_soft2") },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("metal_sheet_impact_bullet1"),
                    LoadAsset("metal_sheet_impact_bullet2")
                }
            });

            manager.RegisterSubSurface("paintcan", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("paintcan_impact_hard1"),
                    LoadAsset("paintcan_impact_hard2"),
                    LoadAsset("paintcan_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("paintcan_impact_soft1"),
                    LoadAsset("paintcan_impact_soft2"),
                    LoadAsset("paintcan_impact_soft3")
                }
            });

            manager.RegisterSubSurface("soda_can", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("soda_can_impact_hard1"),
                    LoadAsset("soda_can_impact_hard2"),
                    LoadAsset("soda_can_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("soda_can_impact_soft1"),
                    LoadAsset("soda_can_impact_soft2"),
                    LoadAsset("soda_can_impact_soft3")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("soda_can_scrape_rough_loop1") }
            });

            manager.RegisterSubSurface("sawblade", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("sawblade_stick1"),
                    LoadAsset("sawblade_stick2"),
                    LoadAsset("sawblade_stick3")
                }
            });

            manager.RegisterSubSurface("weapon", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("weapon_impact_hard1"),
                    LoadAsset("weapon_impact_hard2"),
                    LoadAsset("weapon_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("weapon_impact_soft1"),
                    LoadAsset("weapon_impact_soft2"),
                    LoadAsset("weapon_impact_soft3")
                },
                Footstep = new AudioClip[]
                {
                    LoadAsset("weapon_footstep1"),
                    LoadAsset("weapon_footstep2")
                }
            });

            manager.RegisterSurface(SurfaceType.Plaster, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("drywall_impact_hard1"),
                    LoadAsset("drywall_impact_hard2"),
                    LoadAsset("drywall_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("drywall_impact_soft1"),
                    LoadAsset("drywall_impact_soft2"),
                    LoadAsset("drywall_impact_soft3")
                },
                Footstep = new AudioClip[]
                {
                    LoadAsset("drywall_footstep1"),
                    LoadAsset("drywall_footstep2"),
                    LoadAsset("drywall_footstep3"),
                    LoadAsset("drywall_footstep4")
                }
            });

            manager.RegisterSubSurface("ceiling_tile", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("ceiling_tile_impact_hard1"),
                    LoadAsset("ceiling_tile_impact_hard2"),
                    LoadAsset("ceiling_tile_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("ceiling_tile_impact_soft1"),
                    LoadAsset("ceiling_tile_impact_soft2"),
                    LoadAsset("ceiling_tile_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("ceiling_tile_impact_bullet1"),
                    LoadAsset("ceiling_tile_impact_bullet2"),
                    LoadAsset("ceiling_tile_impact_bullet3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("ceilingtile_break1"),
                    LoadAsset("ceilingtile_break2")
                },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("ceiling_tile_scrape_smooth_loop1") },
                Footstep = new AudioClip[]
                {
                    LoadAsset("ceiling_tile_step1"),
                    LoadAsset("ceiling_tile_step2"),
                    LoadAsset("ceiling_tile_step3"),
                    LoadAsset("ceiling_tile_step4")
                }
            });

            manager.RegisterSurface(SurfaceType.Plastic, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("plastic_box_impact_hard1"),
                    LoadAsset("plastic_box_impact_hard2"),
                    LoadAsset("plastic_box_impact_hard3"),
                    LoadAsset("plastic_box_impact_hard4")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("plastic_box_impact_soft1"),
                    LoadAsset("plastic_box_impact_soft2"),
                    LoadAsset("plastic_box_impact_soft3"),
                    LoadAsset("plastic_box_impact_soft4")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("plastic_box_impact_bullet1"),
                    LoadAsset("plastic_box_impact_bullet2"),
                    LoadAsset("plastic_box_impact_bullet3"),
                    LoadAsset("plastic_box_impact_bullet4"),
                    LoadAsset("plastic_box_impact_bullet5")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("plastic_box_break1"),
                    LoadAsset("plastic_box_break2")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("plastic_box_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[]
                {
                    LoadAsset("plastic_box_scrape_smooth_loop1"),
                    LoadAsset("plastic_box_scrape_smooth_loop2")
                }
            });

            manager.RegisterSubSurface("plastic_barrel", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("plastic_barrel_impact_hard1"),
                    LoadAsset("plastic_barrel_impact_hard2"),
                    LoadAsset("plastic_barrel_impact_hard3"),
                    LoadAsset("plastic_barrel_impact_hard4")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("plastic_barrel_impact_soft1"),
                    LoadAsset("plastic_barrel_impact_soft2"),
                    LoadAsset("plastic_barrel_impact_soft3"),
                    LoadAsset("plastic_barrel_impact_soft4"),
                    LoadAsset("plastic_barrel_impact_soft5"),
                    LoadAsset("plastic_barrel_impact_soft6")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("plastic_barrel_impact_bullet1"),
                    LoadAsset("plastic_barrel_impact_bullet2"),
                    LoadAsset("plastic_barrel_impact_bullet3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("plastic_barrel_break1"),
                    LoadAsset("plastic_barrel_break2")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("plastic_barrel_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("plastic_barrel_scrape_smooth_loop1") }
            });

            manager.RegisterSurface(SurfaceType.Rubber, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("rubber_tire_impact_hard1"),
                    LoadAsset("rubber_tire_impact_hard2"),
                    LoadAsset("rubber_tire_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("rubber_tire_impact_soft1"),
                    LoadAsset("rubber_tire_impact_soft2"),
                    LoadAsset("rubber_tire_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("rubber_tire_impact_bullet1"),
                    LoadAsset("rubber_tire_impact_bullet2"),
                    LoadAsset("rubber_tire_impact_bullet3")
                }
            });

            manager.RegisterSurface(SurfaceType.Wood, new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("wood_solid_impact_hard1"),
                    LoadAsset("wood_solid_impact_hard2"),
                    LoadAsset("wood_solid_impact_hard3")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("wood_solid_impact_soft1"),
                    LoadAsset("wood_solid_impact_soft2"),
                    LoadAsset("wood_solid_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("wood_solid_impact_bullet1"),
                    LoadAsset("wood_solid_impact_bullet2"),
                    LoadAsset("wood_solid_impact_bullet3"),
                    LoadAsset("wood_solid_impact_bullet4"),
                    LoadAsset("wood_solid_impact_bullet5")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("wood_solid_scrape_rough_loop1") },
                Strain = new AudioClip[]
                {
                    LoadAsset("wood_strain2"),
                    LoadAsset("wood_strain3"),
                    LoadAsset("wood_strain4")
                }
            });

            manager.RegisterSubSurface("wood_box", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("wood_box_impact_hard1"),
                    LoadAsset("wood_box_impact_hard2"),
                    LoadAsset("wood_box_impact_hard3"),
                    LoadAsset("wood_box_impact_hard4"),
                    LoadAsset("wood_box_impact_hard5"),
                    LoadAsset("wood_box_impact_hard6")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("wood_box_impact_soft1"),
                    LoadAsset("wood_box_impact_soft2"),
                    LoadAsset("wood_box_impact_soft3")
                },
                ImpactBullet = new AudioClip[]
                {
                    LoadAsset("wood_box_impact_bullet1"),
                    LoadAsset("wood_box_impact_bullet2"),
                    LoadAsset("wood_box_impact_bullet3"),
                    LoadAsset("wood_box_impact_bullet4")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("wood_box_break1"),
                    LoadAsset("wood_box_break2")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("wood_box_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("wood_box_scrape_smooth_loop1") },
                Footstep = new AudioClip[]
                {
                    LoadAsset("wood_box_footstep1"),
                    LoadAsset("wood_box_footstep2"),
                    LoadAsset("wood_box_footstep3"),
                    LoadAsset("wood_box_footstep4")
                }
            });

            manager.RegisterSubSurface("wood_crate", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("wood_crate_impact_hard1"),
                    LoadAsset("wood_crate_impact_hard2"),
                    LoadAsset("wood_crate_impact_hard3"),
                    LoadAsset("wood_crate_impact_hard4"),
                    LoadAsset("wood_crate_impact_hard5")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("wood_crate_impact_soft1"),
                    LoadAsset("wood_crate_impact_soft2"),
                    LoadAsset("wood_crate_impact_soft3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("wood_crate_break1"),
                    LoadAsset("wood_crate_break2"),
                    LoadAsset("wood_crate_break3"),
                    LoadAsset("wood_crate_break4"),
                    LoadAsset("wood_crate_break5")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("wood_crate_scrape_rough_loop1") }
            });

            manager.RegisterSubSurface("wood_plank", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[]
                {
                    LoadAsset("wood_plank_impact_hard1"),
                    LoadAsset("wood_plank_impact_hard2"),
                    LoadAsset("wood_plank_impact_hard3"),
                    LoadAsset("wood_plank_impact_hard4"),
                    LoadAsset("wood_plank_impact_hard5")
                },
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("wood_plank_impact_soft1"),
                    LoadAsset("wood_plank_impact_soft2"),
                    LoadAsset("wood_plank_impact_soft3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("wood_plank_break1"),
                    LoadAsset("wood_plank_break2"),
                    LoadAsset("wood_plank_break3"),
                    LoadAsset("wood_plank_break4")
                },
                ScrapeRoughLoop = new AudioClip[] { LoadAsset("wood_plank_scrape_rough_loop1") },
                ScrapeSmoothLoop = new AudioClip[] { LoadAsset("wood_plank_scrape_smooth_loop1") }
            });

            manager.RegisterSubSurface("wood_furniture", new SurfaceSoundData
            {
                ImpactSoft = new AudioClip[]
                {
                    LoadAsset("wood_furniture_impact_soft1"),
                    LoadAsset("wood_furniture_impact_soft2"),
                    LoadAsset("wood_furniture_impact_soft3")
                },
                Break = new AudioClip[]
                {
                    LoadAsset("wood_furniture_break1"),
                    LoadAsset("wood_furniture_break2")
                }
            });

            manager.RegisterSubSurface("wood_panel", new SurfaceSoundData
            {
                ImpactHard = new AudioClip[] { LoadAsset("wood_panel_impact_hard1") },
                Break = new AudioClip[] { LoadAsset("wood_panel_break1") }
            });
        }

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
                ChangeWindowTitle("GPhys - Basically Garry's Mod in Gorilla Tag");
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

        public bool isMenuButtonPressed()
        {
            bool final = false;
            if (Gamepad.current != null)
            {
                final = Gamepad.current.buttonWest.isPressed;
            }
            if (!final)
            {
                if (Keyboard.current == null) return false;
                final = Keyboard.current.rKey.isPressed;
            }
            return final;
        }

        public float connectHEVTime = 0f;

        public void Update()
        {
            // if menu isnt enabled and Gamepad.current.buttonWest.isPressed is on, enable menu
            if (!XRSettings.isDeviceActive)
            {
                menuEnabled = isMenuButtonPressed();
            }

            customPlugins.ForEach(plugin => plugin.Update());
            PluginLoader.UpdateScriptedPlugins();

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

            // for every collider, make it include all layers
            Collider[] colliders = physicObject.GetComponentsInChildren<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                colliders[i].includeLayers = ~0;
            }

            if (prefab == PhysicPrefabs[1])
            {
                ExplosiveObject obj = physicObject.AddComponent<ExplosiveObject>();
                obj.manualDetonation = true;
                obj.catchOnFire = true;
                obj.source = physicObject
                    .transform.GetChild(0)
                    .gameObject.GetComponent<AudioSource>();
                obj.effect = physicObject
                    .transform.GetChild(0)
                    .gameObject.GetComponent<ParticleSystem>();
            }
            if (prefab == PhysicPrefabs[3])
            {
                VisualDisplacement placement = physicObject.AddComponent<VisualDisplacement>();
                physicObject.layer = 4;
            }
            if (prefab == PhysicPrefabs[13])
            {
                ExplosiveObject obj = physicObject.AddComponent<ExplosiveObject>();
                obj.manualDetonation = true;
            }
            if (prefab.name.Contains("Chair"))
            {
                Seat s = physicObject.transform.FindBone("Seat")?.AddComponent<Seat>();
                s.seatTransform = s.transform;
                physicObject.gameObject.layer = 18;
                physicObject.GetComponentInChildren<Collider>().includeLayers = LayerMask.GetMask(
    "Gorilla Object",
    "Default",
    "NoMirror"
);
                physicObject.transform.GetChild(0).gameObject.layer = 18;
                physicObject.GetComponentInChildren<Collider>().excludeLayers = LayerMask.GetMask(
                    "Gorilla Head",
                    "GorillaEquipmentContainer"
                );
                try
                {
                    IgnoreObject(physicObject.GetComponentInChildren<Collider>(), null, s.transform);
                    IgnoreObject(
                        VRRig.LocalRig.gameObject.GetComponentInChildren<Collider>(),
                        physicObject.GetComponentInChildren<Collider>(),
                        s.transform
                    );
                    IgnoreObject(
                        s.gameObject.GetComponentInChildren<Collider>(),
                        physicObject.GetComponentInChildren<Collider>(),
                        s.transform
                    );
                    try
                    {
                        IgnoreObject(
                            GameObject.Find("Local Gorilla Player").gameObject.GetComponentInChildren<Collider>(),
                            physicObject.GetComponentInChildren<Collider>(),
                            s.transform
                        );
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning(
                            $"Failed to ignore Local Gorilla Player collider: {ex.Message}"
                        );
                    }

                    Collider sCol = physicObject.GetComponentInChildren<Collider>();
                    if (sCol != null)
                        IgnoreObject(sCol, physicObject.GetComponentInChildren<Collider>(), s.transform);

                    if (VRRig.LocalRig != null)
                    {
                        Collider rigCol = VRRig.LocalRig.gameObject.GetComponentInChildren<Collider>();
                        if (rigCol != null)
                            IgnoreObject(rigCol, null, s.transform);

                        foreach (Transform child in VRRig.LocalRig.transform)
                        {
                            Collider childCol = child.GetComponentInChildren<Collider>();
                            if (childCol != null)
                                IgnoreObject(
                                    childCol,
                                    physicObject.GetComponentInChildren<Collider>(),
                                    s.transform
                                );
                        }
                    }

                    if (GTPlayer.Instance != null)
                    {
                        foreach (Transform child in GTPlayer.Instance.transform)
                        {
                            Collider childCol = child.GetComponentInChildren<Collider>();
                            if (childCol != null)
                                IgnoreObject(
                                    childCol,
                                    physicObject.GetComponentInChildren<Collider>(),
                                    s.transform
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
                    physicObject.GetComponentInChildren<Collider>(),
                    s.transform
                );
                IgnoreAllPlayerColliders(
                    GTPlayer.Instance.gameObject,
                    physicObject.GetComponentInChildren<Collider>(),
                    s.transform
                );
            }

            Collider col = physicObject.GetComponent<Collider>();
            Debug.Log($"Spawned physic object: {physicObject.name} at {position}");

            createdObjects.Add(physicObject);
            return physicObject;
        }

        public GameObject SpawnDisplacerCannon(Transform parent = null)
        {
            GameObject obj = GameObject.Instantiate(displacerCannonObject);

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
            cann.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = cann.transform.FindBone("HoldPoint")
                }
            }, parent);
            cann.Init();

            return obj;
        }
        public GameObject SpawnGravGun(Transform parent = null)
        {
            GameObject physGun = Instantiate(GravGunPrefab);
            if (physGun == null)
            {
                Debug.LogError("Failed to instantiate Phys Gun.");
                return null;
            }
            physGun.AddComponent<GravGun>();
            physGun.AddComponent<GPhysHoldable>();
            physGun.GetComponent<GravGun>().sfxSource = physGun.GetComponent<AudioSource>();
            Debug.Log("Spawned Grav Gun");
            physGun.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = physGun.transform.FindBone("HoldPointHEV")
                }
            }, parent);
            return physGun;
        }

        public GameObject SpawnPhysGun(Transform parent = null)
        {
            GameObject physGun = Instantiate(PhysGunPrefab);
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
            physGun.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = physGun.transform.FindBone("HoldPoint")
                }
            }, parent);
            return physGun;
        }

        public GameObject SpawnStasisCannon(Transform parent = null)
        {
            GameObject stasisCann = Instantiate(StasisCannonPrefab);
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

            stasisCann.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = stasisCann.transform.FindBone("HoldPoint")
                }
            }, parent);

            return stasisCann;
        }

        public GameObject SpawnBugbait(Transform parent = null)
        {
            GameObject bugbait = Instantiate(PrecacheAsset<GameObject>("Bugbait_P"));
            if (bugbait == null)
            {
                Debug.LogError("Failed to instantiate");
                return null;
            }
            bugbait.AddComponent<GPhysHoldable>();
            bugbait.AddComponent<Bugbait>();
            bugbait.GetComponent<Bugbait>().devHoldable = bugbait.GetComponent<GPhysHoldable>();
            bugbait.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = bugbait.transform.FindBone("HoldPoint")
                }
            }, parent);

            return bugbait;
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

        public GameObject SpawnRocketLauncher(Transform parent = null)
        {
            if (RocketLauncherPrefab == null)
            {
                Debug.LogError("Rocket Launcher prefab is null. Cannot spawn Rocket Launcher.");
                return null;
            }
            GameObject rocketLauncher = Instantiate(RocketLauncherPrefab);
            if (rocketLauncher == null)
            {
                Debug.LogError("Failed to instantiate Rocket Launcher.");
                return null;
            }
            rocketLauncher.AddComponent<RocketLauncher>();
            rocketLauncher.GetComponent<RocketLauncher>().launchPoint =
                rocketLauncher.transform.FindBone("LaunchPoint");
            rocketLauncher.GetComponent<RocketLauncher>().rocketType = RocketType.Normal;
            rocketLauncher.GetComponent<RocketLauncher>().rocketPrefab = RocketProjectilePrefab;
            rocketLauncher.AddComponent<GPhysHoldable>();
            rocketLauncher.GetComponent<RocketLauncher>().sfxSource =
                rocketLauncher.GetComponent<AudioSource>();
            rocketLauncher.GetComponent<RocketLauncher>().launchParticles = rocketLauncher
                .transform.FindBone("LaunchPoint")
                .GetChild(0)
                .GetComponent<ParticleSystem>();
            rocketLauncher.GetComponent<RocketLauncher>().launchFireClip =
                        RocketLauncherSounds[0];
            rocketLauncher.GetComponent<RocketLauncher>().rocketExplode = RocketLauncherSounds[1];
            rocketLauncher.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = rocketLauncher.transform.FindBone("HoldPoint")
                }
            }, parent);
            Debug.Log("Spawned Rocket Launcher");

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

        public AudioClip GCFromIndec(int index)
        {
            AudioClip commentary = null;
            switch (index)
            {
                case 0:
                    commentary = AttackChopperCommentary;
                    break;
                case 1:
                    commentary = DropshipCommentary;
                    break;
                case 2:
                    commentary = GunshipCommentary;
                    break;
                case 3:
                    commentary = HeadcrabCommentary;
                    break;
                case 4:
                    commentary = HeadcrabCanisterCommentary;
                    break;
                case 5:
                    commentary = HoundeyeCommentary;
                    break;
                default:
                    Debug.LogError("Invalid index for GCFromIndec. Returning null.");
                    break;
            }
            return commentary;
        }

        public CommentaryNode SpawnGCCommentaryNode(Vector3 position, int index)
        {
            AudioClip commentary = GCFromIndec(index);
            if (commentary == null)
            {
                Debug.LogError("Commentary clip is null. Cannot spawn Commentary Node.");
                return null;
            }
            return SpawnCommentaryNode(position, commentary);
        }

        public CommentaryNode SpawnCommentaryNode(Vector3 position, AudioClip commentary)
        {
            if (CommentaryNodePrefab == null)
            {
                Debug.LogError("Commentary Node prefab is null. Cannot spawn Commentary Node.");
                return null;
            }
            GameObject nodeObj = Instantiate(CommentaryNodePrefab, position, Quaternion.identity);
            if (nodeObj == null)
            {
                Debug.LogError("Failed to instantiate Commentary Node.");
                return null;
            }
            CommentaryNode node = nodeObj.AddComponent<CommentaryNode>();
            node.commentaryAudio = commentary;
            node.highlightMaterial = highlightCommentary;
            node.nonHighlightMaterial = nonHighlightCommentary;
            createdObjects.Add(nodeObj);
            return node;
        }

        public ToolGun SpawnToolGun(Transform parent = null)
        {
            GameObject toolGun = Instantiate(ToolGunPrefab);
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
            Debug.Log("Spawned Tool Gun");

            toolGun.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = toolGun.transform.FindBone("HoldPoint")
                }
            }, parent);

            return toolGun.GetComponent<ToolGun>();
        }

        public CombineBall SpawnCombineBall(Vector3 positon, Quaternion rotation, Vector3 velocity)
        {
            if (CombineBallPrefab == null)
            {
                Debug.LogError("Combine Ball prefab is null. Cannot spawn Combine Ball.");
                return null;
            }
            GameObject ballObj = Instantiate(CombineBallPrefab, positon, rotation);
            if (ballObj == null)
            {
                Debug.LogError("Failed to instantiate Combine Ball.");
                return null;
            }
            CombineBall ball = ballObj.AddComponent<CombineBall>();
            ball.rb = ballObj.GetComponent<Rigidbody>();
            if (velocity != Vector3.zero)
            {
                ball.rb.AddForce(velocity, ForceMode.Impulse);
            }
            else
            {
                // random dir
                Vector3 randomDir = new Vector3(
                    UnityEngine.Random.Range(-1f, 1f),
                    UnityEngine.Random.Range(-1f, 1f),
                    UnityEngine.Random.Range(-1f, 1f)
                ).normalized;
                ball.rb.AddForce(randomDir * 2f, ForceMode.Impulse);
            }
            ball.slip = cbslip;
            ball.kill = cbkill;
            ball.hit = cbhit;
            createdObjects.Add(ballObj);
            return ball;
        }

        public NPCPistol SpawnNPCPistol(Transform parent, GNPC owner)
        {
            if (NPCPistolPrefab == null)
            {
                Debug.LogError("NPC Pistol prefab is null. Cannot spawn NPC Pistol.");
                return null;
            }
            GameObject pistolObj = Instantiate(NPCPistolPrefab, parent);
            pistolObj.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (pistolObj == null)
            {
                Debug.LogError("Failed to instantiate NPC Pistol.");
                return null;
            }
            NPCPistol pistol = pistolObj.AddComponent<NPCPistol>();
            pistol.shootPoint = pistolObj.transform.FindBone("ShootPoint");
            pistol.audioSource = pistolObj.GetComponent<AudioSource>();
            pistol.muzzleFlash = pistolObj.transform.FindBone("ShootPoint").GetComponentInChildren<ParticleSystem>(); ;
            pistol.owner = owner;
            pistol.shootSounds = (AudioClip[])PistolshootSounds.Clone();
            pistol.emptyClickSounds = (AudioClip[])PistolreloadSounds.Clone();
            return pistol;
        }

        public SomethingThatsAgainstStriders SpawnStriderBuster(Vector3 position, Quaternion rotation)
        {
            if (StriderBusterPrefab == null)
            {
                Debug.LogError("Strider Buster prefab is null. Cannot spawn Strider Buster.");
                return null;
            }
            GameObject obj = Instantiate(StriderBusterPrefab, position, rotation);
            if (obj == null)
            {
                Debug.LogError("Failed to instantiate Strider Buster.");
                return null;
            }
            StriderBuster striderBuster = obj.AddComponent<StriderBuster>();
            createdObjects.Add(obj);
            return (SomethingThatsAgainstStriders)striderBuster;
        }
        public GameObject SpawnAR2(Transform parent = null)
        {
            GameObject ar2 = Instantiate(AR2Prefab);
            if (ar2 == null)
            {
                Debug.LogError("Failed to instantiate Tool Gun.");
                return null;
            }
            ar2.AddComponent<AR2>();
            ar2.GetComponent<AR2>().shootPoint = ar2.transform.GetChild(0);
            ar2.AddComponent<GPhysHoldable>();
            ar2.GetComponent<AR2>().audioSource = ar2.GetComponent<AudioSource>();
            ar2.GetComponent<AR2>().shootEffect = ar2
                .transform.GetChild(0)
                .GetChild(0)
                .GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();
            ar2.GetComponent<AR2>().ar2AltFireSound = ar2AltFireSound;
            ar2.GetComponent<AR2>().ar2ShotSound = ar2ShotSound;
            ar2.GetComponent<AR2>().ar2ReloadFirst = ar2ReloadFirst;
            ar2.GetComponent<AR2>().ar2ReloadLast = ar2ReloadLast;
            ar2.GetComponent<AR2>().ar2Charge = ar2Charge;
            ar2.GetComponent<AR2>().bulletHolePrefab = BulletHolePrefab;
            ar2.GetComponent<AR2>().bulletHoleBloodPrefab = BulletHoleBloodPrefab;
            ar2.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = ar2.transform.FindBone("HoldPoint")
                }
            }, parent);
            Debug.Log("Spawned AR2");

            return ar2;
        }

        public GameObject SpawnSMG(Transform parent = null)
        {
            GameObject smg = Instantiate(SMGPrefab);
            if (smg == null)
            {
                Debug.LogError("Failed to instantiate Tool Gun.");
                return null;
            }
            smg.AddComponent<SMG>();
            smg.GetComponent<SMG>().shootPoint = smg.transform.GetChild(0);
            smg.AddComponent<GPhysHoldable>();
            smg.GetComponent<SMG>().audioSource = smg.GetComponent<AudioSource>();
            smg.GetComponent<SMG>().shootEffect = smg
                .transform.GetChild(0)
                .GetChild(0)
                .GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();
            smg.GetComponent<SMG>().smgShotSound = smgShotSound;
            smg.GetComponent<SMG>().reloadSounds = smgReloadSounds;
            smg.GetComponent<SMG>().emptyClickSounds = smgEmptyClickSounds;
            smg.GetComponent<SMG>().smgGrenadeShotSound = smgGrenadeShotSound;
            smg.GetComponent<SMG>().bulletHolePrefab = BulletHolePrefab;
            smg.GetComponent<SMG>().bulletHoleBloodPrefab = BulletHoleBloodPrefab;

            smg.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = smg.transform.FindBone("HoldPoint")
                }
            }, parent);

            return smg;
        }

        public GameObject SpawnPistol(Transform parent = null)
        {
            GameObject pistol = Instantiate(PistolPrefab);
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

            Debug.Log("Spawned Pistol");

            pistol.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = pistol.transform.FindBone("HoldPoint")
                }
            }, parent);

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

        public GameObject SpawnTauCannon(Transform parent = null)
        {
            if (TauCannonPrefab == null)
            {
                Debug.LogError("tau cannon is null 3:");
            }
            GameObject tauCann = Instantiate(TauCannonPrefab);
            TauCannon cannon = tauCann.AddComponent<TauCannon>();
            cannon.chargeSounds = (AudioClip[])TauCannonchargeSounds.Clone();
            cannon.fireSounds = (AudioClip[])TauCannonfireSounds.Clone();
            cannon.aftershockSounds = (AudioClip[])TauCannonaftershockSounds.Clone();
            cannon.overchargeSound = TauCannonoverchargeSound;
            cannon.spinUpSound = TauCannonspinUpSound;

            tauCann.AddComponent<GPhysHoldable>();
            tauCann.GetComponent<GPhysHoldable>().Setup(new GPhysHoldable.HoldPoint[] {
                new GPhysHoldable.HoldPoint() {
                    point = tauCann.transform.FindBone("HoldPoint")
                }
            }, parent);

            return tauCann;
        }

        public GNPC SpawnBigMama(Vector3 position, Quaternion rotation)
        {
            if (BigMamaPrefab == null)
            {
                Debug.LogError("Big Mama prefab is null. Cannot spawn Big Mama.");
                return null;
            }
            GameObject bigMamaObj = Instantiate(BigMamaPrefab, position, rotation);
            if (bigMamaObj == null)
            {
                Debug.LogError("Failed to instantiate Big Mama.");
                return null;
            }
            var bigMama = bigMamaObj.AddComponent<BigMama>();
            createdObjects.Add(bigMamaObj);
            return bigMama;
        }

        public GNPC SpawnCrabSynth(Vector3 position, Quaternion rotation)
        {
            if (CrabSynthPrefab == null)
            {
                Debug.LogError("Crab Synth prefab is null. Cannot spawn Crab Synth.");
                return null;
            }
            GameObject crabSynthObj = Instantiate(CrabSynthPrefab, position, rotation);
            if (crabSynthObj == null)
            {
                Debug.LogError("Failed to instantiate Crab Synth.");
                return null;
            }
            var crabSynth = crabSynthObj.AddComponent<CrabSynth>();
            createdObjects.Add(crabSynthObj);
            return crabSynth;
        }

        public GNPC SpawnMortarSynth(Vector3 position, Quaternion rotation)
        {
            if (MortarSynthPrefab == null)
            {
                Debug.LogError("Mortar Synth prefab is null. Cannot spawn Mortar Synth.");
                return null;
            }
            GameObject mortarSynthObj = Instantiate(MortarSynthPrefab, position, rotation);
            if (mortarSynthObj == null)
            {
                Debug.LogError("Failed to instantiate Mortar Synth.");
                return null;
            }
            var mortarSynth = mortarSynthObj.AddComponent<MortarSynth>();
            createdObjects.Add(mortarSynthObj);
            return mortarSynth;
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

        public GNPC SpawnMissileDefense(Vector3 position, Quaternion rotation)
        {
            if (MissileDefensePrefab == null)
            {
                Debug.LogError("Missile Defense prefab is null. Cannot spawn Missile Defense.");
                return null;
            }
            GameObject missileDefenseObj = Instantiate(MissileDefensePrefab, position, rotation);
            if (missileDefenseObj == null)
            {
                Debug.LogError("Failed to instantiate Missile Defense.");
                return null;
            }
            var missileDefense = missileDefenseObj.AddComponent<MissileDefense>();
            createdObjects.Add(missileDefenseObj);
            return missileDefense;
        }

        public GNPC TrySpawnMissileDefense(Vector3 position, Quaternion rotation)
        {
            Vector3 spawnPosition = position + Vector3.up * 0.5f;
            RaycastHit hit;
            if (Physics.Raycast(spawnPosition, Vector3.down, out hit, 20f))
            {
                spawnPosition = hit.point;
            }
            else
            {
                Debug.LogWarning(
                    "No suitable ground found for Missile Defense. Spawning at default height."
                );
            }
            return SpawnMissileDefense(spawnPosition, rotation);
        }

        public Thumper SpawnThumper(Vector3 positon, Quaternion rotation)
        {
            if (ThumperPrefab == null)
            {
                Debug.LogError("Thumper prefab is null. Cannot spawn Thumper.");
                return null;
            }
            GameObject thumperObj = Instantiate(ThumperPrefab, positon, rotation);
            if (thumperObj == null)
            {
                Debug.LogError("Failed to instantiate Thumper.");
                return null;
            }
            var thumper = thumperObj.AddComponent<Thumper>();
            createdObjects.Add(thumperObj);
            return thumper;
        }

        public Thumper TrySpawnThumper(Vector3 position, Quaternion rotation)
        {
            Vector3 spawnPosition = position + Vector3.up * 0.5f;
            RaycastHit hit;
            if (Physics.Raycast(spawnPosition, Vector3.down, out hit, 20f))
            {
                spawnPosition = hit.point;
            }
            else
            {
                Debug.LogWarning(
                    "No suitable ground found for Xen Plant Light. Spawning at default height."
                );
            }
            return SpawnThumper(spawnPosition, rotation);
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

        public VRRig FindPlayerVRRigByID(string id)
        {
            NetPlayer player = PhotonNetwork.PlayerList.FirstOrDefault(player => player.UserId == id);
            VRRig rig = GorillaGameManager.instance.FindPlayerVRRig(player);

            // sanity check
            if (rig == null)
            {
                Debug.LogError($"Failed to find VRRig for player ID: {id}");
                return null;
            }
            return rig;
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

            var airboatController = airboat.AddComponent<Airboat>();
            airboatController.rb = airboat.GetComponent<Rigidbody>();
            airboatController.engineAudio = airboat.GetComponent<AudioSource>();
            if (airboatController.engineAudio == null)
                airboatController.engineAudio = airboat.AddComponent<AudioSource>();
            airboatController.shootLoop = AirBoatshootLoop;
            airboatController.lastShoot = AirBoatlastShoot;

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

            airboatController.seatTransform = airboat.transform.GetChild(1);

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

        public GameObject SpawnHelicopterBomb(Vector3 position, Quaternion rotation)
        {
            GameObject bomb = Instantiate(ChopperBomb, position, rotation);
            if (bomb == null)
            {
                Debug.LogError("Failed to instantiate Helicopter Bomb.");
                return null;
            }
            var bombController = bomb.AddComponent<ExplosiveObject>();
            bombController.explosionDelay = 3f + 5.5f;
            bombController.manualDetonation = false;
            bombController.destructOnTouch = false;
            var cbase = bomb.AddComponent<AttackChopper.CBaseHeliBomb>();
            createdObjects.Add(bomb);
            return bomb;
        }

        public static GNPC[] EmulateFindGNPC()
        {
            // remove null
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

        public Door SpawnDoor(Vector3 position, Quaternion rotation, Texture2D mainText = null, Texture2D normalText = null)
        {
            if (Door01Prefab == null)
            {
                Debug.LogError("Door prefab is null. Cannot spawn Door.");
                return null;
            }
            GameObject doorObj = Instantiate(Door01Prefab, position, rotation);
            if (doorObj == null)
            {
                Debug.LogError("Failed to instantiate Door.");
                return null;
            }
            var door = doorObj.AddComponent<Door>();
            createdObjects.Add(doorObj);
            return door;
        }

        public GameObject SpawnPortal(Vector3 position, Quaternion rotation, bool autoLinkToAnotherIfExisting = true)
        {
            GameObject PortalPrefab = BluePortalPrefab;
            if (autoLinkToAnotherIfExisting)
            {
                // first of all, just check if there are any existing portals
                MirrorReflection[] existingPortals = FindObjectsOfType<MirrorReflection>();

                // make sure it doesnt already have a linked portal
                existingPortals = existingPortals.Where(p => p.linkedPortal == null).ToArray();
                if (existingPortals.Length > 0)
                {
                    PortalPrefab = OrangePortalPrefab;
                    Debug.Log("Existing unlinked portals found, new portal will attempt to link to them.");
                }
            }

            if (PortalPrefab == null)
            {
                Debug.LogError("Portal prefab is null. Cannot spawn portal.");
                return null;
            }
            GameObject portal = Instantiate(PortalPrefab, position, rotation);
            if (portal == null)
            {
                Debug.LogError("Failed to instantiate Portal.");
                return null;
            }
            MirrorReflection leftEye = portal.AddComponent<MirrorReflection>();
            MirrorReflection rightEye = portal.AddComponent<MirrorReflection>();
            leftEye.reflectionType = MirrorReflection.ReflectionType.leftEye;
            rightEye.reflectionType = MirrorReflection.ReflectionType.rightEye;
            leftEye.otherEye = rightEye;
            rightEye.otherEye = leftEye;
            leftEye.tuffrender = portal.transform.FindBone("View").gameObject.GetComponent<MeshRenderer>();
            rightEye.tuffrender = portal.transform.FindBone("View").gameObject.GetComponent<MeshRenderer>();

            // add the Portal type to "View"
            Portal sex = portal.transform.FindBone("View").AddComponent<Portal>();
            sex.IsPlaced = true;
            sex.mirrorReflection = leftEye; // just assign one of the mirror reflections, it doesnt matter which one
            leftEye.Init();
            rightEye.Init();
            if (autoLinkToAnotherIfExisting)
            {
                MirrorReflection[] existingPortals = FindObjectsOfType<MirrorReflection>();
                // make sure it isnt ours
                existingPortals = existingPortals.Where(p => p != leftEye && p != rightEye).ToArray();
                // make sure it doesnt already have a linked portal
                existingPortals = existingPortals.Where(p => p.linkedPortal == null).ToArray();

                // get specifically the left eyes first
                MirrorReflection existingLeftEye = existingPortals.FirstOrDefault(p => p.reflectionType == MirrorReflection.ReflectionType.leftEye);
                MirrorReflection existingRightEye = existingPortals.FirstOrDefault(p => p.reflectionType == MirrorReflection.ReflectionType.rightEye);

                if (existingLeftEye != null && existingRightEye != null)
                {
                    leftEye.linkedPortal = existingLeftEye;
                    existingLeftEye.linkedPortal = leftEye;
                    rightEye.linkedPortal = existingRightEye;
                    existingRightEye.linkedPortal = rightEye;
                    Debug.Log("Auto-linked new portal to existing portal pair.");
                }
            }
            createdObjects.Add(portal);
            return portal;
        }
        public static void Run(Action action, string error)
        {
            try { action(); }
            catch (Exception e) { Debug.LogError($"{error}: {e.Message}"); }
        }

        public static async Task RunAsync(Func<Task> action, string error)
        {
            try { await action(); }
            catch (Exception e) { Debug.LogError($"{error}: {e.Message}"); }
        }
        public GameObject SpawnAPC(Vector3 position, Quaternion rotation)
        {
            if (APCPrefab == null)
            {
                Debug.LogError("APC prefab is null. Cannot spawn jalopy.");
                return null;
            }

            GameObject jalopy = Instantiate(APCPrefab, position, rotation);
            if (jalopy == null)
            {
                Debug.LogError("Failed to instantiate APC.");
                return null;
            }

            var jalopyController = jalopy.AddComponent<APC>();

            jalopyController.frontLeftWheelTransform = jalopyController.transform.FindBone("APC.Wheel_FL_Rotate").parent;
            jalopyController.frontRightWheelTransform = jalopyController.transform.FindBone("APC.Wheel_FR_Rotate").parent;
            jalopyController.rearLeftWheelTransform = jalopyController.transform.FindBone("APC.Wheel_RL_Rotate").parent;
            jalopyController.rearRightWheelTransform = jalopyController.transform.FindBone("APC.Wheel_RR_Rotate").parent;

            if (jalopyController.frontLeftWheelTransform) jalopyController.frontLeftWheel = jalopyController.frontLeftWheelTransform.GetComponent<WheelCollider>();
            if (jalopyController.frontRightWheelTransform) jalopyController.frontRightWheel = jalopyController.frontRightWheelTransform.GetComponent<WheelCollider>();
            if (jalopyController.rearLeftWheelTransform) jalopyController.rearLeftWheel = jalopyController.rearLeftWheelTransform.GetComponent<WheelCollider>();
            if (jalopyController.rearRightWheelTransform) jalopyController.rearRightWheel = jalopyController.rearRightWheelTransform.GetComponent<WheelCollider>();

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
        public GameObject SpawnApache(Vector3 position, Quaternion rotation)
        {
            if (ApachePrefab == null)
            {
                Debug.LogError("APC prefab is null. Cannot spawn jalopy.");
                return null;
            }

            GameObject jalopy = Instantiate(ApachePrefab, position, rotation);
            if (jalopy == null)
            {
                Debug.LogError("Failed to instantiate .");
                return null;
            }

            var jalopyController = jalopy.AddComponent<Types.Objects.Vehicles.Apache>();

            jalopy.layer = 18;

            jalopy.GetComponents<Collider>().ForEach((s) => s.includeLayers = LayerMask.GetMask(
                "Gorilla Object",
                "Default",
                "NoMirror"
            ));
            jalopy.GetComponents<Collider>().ForEach((s) => s.excludeLayers = LayerMask.GetMask(
                "Gorilla Head",
                "GorillaEquipmentContainer"
            ));
            try
            {
                var jalopyColliders = jalopy.GetComponents<Collider>();
                foreach (var jalopyCol in jalopyColliders)
                {
                    if (VRRig.LocalRig != null)
                    {
                        Collider rigCol = VRRig.LocalRig.gameObject.GetComponent<Collider>();
                        if (rigCol != null)
                            IgnoreObject(rigCol, jalopyCol, jalopy.transform);

                        foreach (Transform child in VRRig.LocalRig.transform)
                        {
                            Collider childCol = child.GetComponent<Collider>();
                            if (childCol != null)
                                IgnoreObject(childCol, jalopyCol, jalopy.transform);
                        }
                    }

                    if (GTPlayer.Instance != null)
                    {
                        foreach (Transform child in GTPlayer.Instance.transform)
                        {
                            Collider childCol = child.GetComponent<Collider>();
                            if (childCol != null)
                                IgnoreObject(childCol, jalopyCol, jalopy.transform);
                        }
                    }

                    try
                    {
                        var localGorilla = GameObject.Find("Local Gorilla Player");
                        if (localGorilla != null)
                        {
                            Collider localCol = localGorilla.GetComponent<Collider>();
                            if (localCol != null)
                                IgnoreObject(localCol, jalopyCol, jalopy.transform);
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"Failed to ignore Local Gorilla Player collider: {ex.Message}");
                    }

                    IgnoreObject(jalopyCol, jalopyCol, jalopy.transform);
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
            Func<Vector3, Quaternion, GameObject> spawnFunction, Texture2D texture = null
        )
        {
            if (string.IsNullOrEmpty(name) || spawnFunction == null)
            {
                Debug.LogError("Invalid spawnable registration");
                return;
            }

            customSpawnables[name] = new CustomSpawnable(name, spawnFunction, texture);
            Debug.Log($"Registered custom spawnable: {name}");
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

            customSpawnables[name] = new CustomSpawnable(name, spawnFunction);
            Debug.Log($"Registered custom spawnable: {name}");
        }


        public GameObject SpawnCustomObject(string name, Vector3 position, Quaternion rotation)
        {
            if (customSpawnables.TryGetValue(name, out var spawnFunction))
            {
                GameObject obj = spawnFunction.spawnFunction(position, rotation);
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

        public GNPC SpawnGunship(Vector3 position, Quaternion rotation, bool noMusic = false, bool isLiveEventShip = false)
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
            gunshipAI.chargeUp_belly = gunship_belly_chargeUp;
            gunshipAI.attack_belly = gunship_belly_attack;
            gunshipAI.isLiveEventShip = isLiveEventShip;

            createdObjects.Add(gunship);

            return gunshipAI;
        }

        public GNPC SpawnPlasmaGunship(Vector3 position, Quaternion rotation, bool noMusic = false, bool isLiveEventShip = false)
        {
            if (PlasmaGunShipPrefab == null)
            {
                Debug.LogError("Gunship prefab is null. Cannot spawn Gunship.");
                return null;
            }
            GameObject gunship = Instantiate(PlasmaGunShipPrefab, position, rotation);
            if (gunship == null)
            {
                Debug.LogError("Failed to instantiate Gunship.");
                return null;
            }
            GunShip gunshipAI = gunship.AddComponent<GunShip>();
            gunshipAI.dontPlayMusic = noMusic;
            gunshipAI.engineSounds =
                GSengineSounds != null ? (AudioClip[])GSengineSounds.Clone() : new AudioClip[0];
            gunshipAI.machineGunSounds = new AudioClip[] { PrecacheAsset<AudioClip>("strider_vox_ping_02"), PrecacheAsset<AudioClip>("plasmaship_attack_stop1") };
            gunshipAI.alertSounds =
                GSalertSounds != null ? (AudioClip[])GSalertSounds.Clone() : new AudioClip[0];
            gunshipAI.chargeUp_belly = PrecacheAsset<AudioClip>("warning_short_dry");
            gunshipAI.attack_belly = PrecacheAsset<AudioClip>("land_core");
            gunshipAI.isLiveEventShip = isLiveEventShip;
            gunshipAI.isPlasmaGunship = true;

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
            if (RoachPrefab == null)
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

        public Hassasin SpawnHassasin(Vector3 position, Quaternion rotation)
        {
            if (hassasinPrefab == null) return null;
            var instance = Instantiate(hassasinPrefab, position, rotation);
            var assassin = instance.AddComponent<Hassasin>();
            createdObjects.Add(instance);
            return assassin;
        }

        public GNPC SpawnHumanGrunt(Vector3 position, Quaternion rotation)
        {
            float roll = UnityEngine.Random.value;
            var weapons = roll < .2f ? HGrunt.Loadout.Shotgun :
                roll < .32f ? HGrunt.Loadout.GrenadeLauncher : HGrunt.Loadout.Mp5;
            return SpawnHumanGrunt(position, rotation, weapons);
        }

        public HGrunt SpawnDeadHumanGrunt(Vector3 position, Quaternion rotation, HGrunt.CorpsePose pose,
            bool commander = false, bool hasWeapon = true)
        {
            if (hGruntPrefab == null) return null;
            var corpse = Instantiate(hGruntPrefab, position, rotation);
            var grunt = corpse.AddComponent<HGrunt>();
            grunt.InitialCorpse = pose;
            grunt.Commander = commander;
            grunt.CorpseHasWeapon = hasWeapon;
            createdObjects.Add(corpse);
            return grunt;
        }

        public GNPC SpawnHumanGrunt(Vector3 position, Quaternion rotation, HGrunt.Loadout weapons)
        {
            if (hGruntPrefab != null)
            {
                var grunt = Instantiate(hGruntPrefab, position, rotation);
                var ai = grunt.AddComponent<HGrunt>();
                ai.Weapons = weapons;
                createdObjects.Add(grunt);
                return ai;
            }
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

        public GNPC SpawnOsprey(Vector3 position, Quaternion rotation)
        {
            if (OspreyPrefab == null)
            {
                Debug.LogError("Osprey prefab is null. Cannot spawn Osprey.");
                return null;
            }
            GameObject osprey = Instantiate(OspreyPrefab, position, rotation);
            if (osprey == null)
            {
                Debug.LogError("Failed to instantiate Osprey.");
                return null;
            }
            Osprey ospreyAI = osprey.AddComponent<Osprey>();
            createdObjects.Add(osprey);
            return ospreyAI;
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

            vortigauntAI.zapCharge = zapCharge;
            vortigauntAI.zapDispell = zapDispell;

            createdObjects.Add(vortigaunt);
            return vortigauntAI;
        }

        public GNPC SpawnHunter(Vector3 position, Quaternion rotation)
        {
            if (HunterPrefab == null)
            {
                Debug.LogError("Hunter prefab is null. Cannot spawn Hunter.");
                return null;
            }
            GameObject hunter = Instantiate(HunterPrefab, position, rotation);
            if (hunter == null)
            {
                Debug.LogError("Failed to instantiate Hunter.");
                return null;
            }
            Hunter hunterAI = hunter.AddComponent<Hunter>();
            createdObjects.Add(hunter);
            return hunterAI;
        }
        public GNPC SpawnMiniStrider(Vector3 position, Quaternion rotation)
        {
            if (MiniStriderPrefab == null)
            {
                Debug.LogError("MS prefab is null. Cannot spawn MS.");
                return null;
            }
            GameObject hunter = Instantiate(MiniStriderPrefab, position, rotation);
            if (hunter == null)
            {
                Debug.LogError("Failed to instantiate MS.");
                return null;
            }
            Hunter hunterAI = hunter.AddComponent<Hunter>();
            hunterAI.isMiniStrider = true;
            createdObjects.Add(hunter);
            return hunterAI;
        }
        public Nextbot SpawnNextbot(Vector3 position, Texture2D texture, AudioClip loop, AudioClip kill)
        {
            GameObject prefab = PrecacheAsset<GameObject>("NextBot_P");
            if (prefab == null)
            {
                CLog("Failed to load Nextbot prefab.", GConsole.LogLevel.Error);
                return null;
            }
            GameObject obj = Instantiate(prefab, position, Quaternion.identity);
            obj.transform.localScale = new Vector3(3, 3, 3);
            if (obj == null)
            {
                CLog("Failed to spawn Nextbot.", GConsole.LogLevel.Error);
                return null;
            }
            Nextbot nextbot = obj.AddComponent<Nextbot>();
            nextbot.transform.GetChild(0).GetComponent<MeshRenderer>().material.mainTexture = texture;
            nextbot.GetComponent<AudioSource>().clip = loop;
            nextbot.killSound = kill;
            nextbot.GetComponent<AudioSource>().Play();
            createdObjects.Add(obj);
            return nextbot;
        }

        public GNPC SpawnMetrocop(Vector3 position, Quaternion rotation, bool isSimple = false)
        {
            if (MetrocopPrefab == null)
            {
                Debug.LogError("Metrocop prefab is null. Cannot spawn Metrocop.");
                return null;
            }
            GameObject metrocop = Instantiate(MetrocopPrefab, position, rotation);
            if (metrocop == null)
            {
                Debug.LogError("Failed to instantiate Metrocop.");
                return null;
            }
            Metrocop metrocopAI = metrocop.AddComponent<Metrocop>();
            metrocopAI.metrocopType = isSimple ? MetrocopType.Simple : MetrocopType.Normal;
            return metrocopAI;
        }

        public GNPC SpawnDropship(Vector3 position, Quaternion rotation)
        {
            if (DropshipPrefab == null)
            {
                Debug.LogError("Dropship prefab is null. Cannot spawn Dropship.");
                return null;
            }
            GameObject dropship = Instantiate(DropshipPrefab, position, rotation);
            if (dropship == null)
            {
                Debug.LogError("Failed to instantiate Dropship.");
                return null;
            }
            DropShip dropshipAI = dropship.AddComponent<DropShip>();
            createdObjects.Add(dropship);
            return dropshipAI;
        }
        public GNPC SpawnOralship(Vector3 position, Quaternion rotation)
        {
            if (OralDropshipPrefab == null)
            {
                Debug.LogError("Dropship prefab is null. Cannot spawn Dropship.");
                return null;
            }
            GameObject dropship = Instantiate(OralDropshipPrefab, position, rotation);
            if (dropship == null)
            {
                Debug.LogError("Failed to instantiate Dropship.");
                return null;
            }
            DropShip dropshipAI = dropship.AddComponent<DropShip>();
            dropshipAI.OralDropship = true;
            createdObjects.Add(dropship);
            return dropshipAI;
        }

        public GNPC SpawnStalker(Vector3 position, Quaternion rotation)
        {
            if (StalkerPrefab == null)
            {
                Debug.LogError("Stalker prefab is null. Cannot spawn Stalker.");
                return null;
            }
            GameObject stalker = Instantiate(StalkerPrefab, position, rotation);
            if (stalker == null)
            {
                Debug.LogError("Failed to instantiate Stalker.");
                return null;
            }
            Stalker stalkerAI = stalker.AddComponent<Stalker>();
            createdObjects.Add(stalker);
            return stalkerAI;
        }

        // Called AttackChopper in files, so refer to it as such.
        public GNPC SpawnHunterChopper(Vector3 position, Quaternion rotation)
        {
            if (AttackChopperPrefab == null)
            {
                Debug.LogError("Hunter Chopper prefab is null. Cannot spawn Hunter Chopper.");
                return null;
            }
            GameObject hunterChopper = Instantiate(AttackChopperPrefab, position, rotation);
            if (hunterChopper == null)
            {
                Debug.LogError("Failed to instantiate Hunter Chopper.");
                return null;
            }
            AttackChopper hunterChopperAI = hunterChopper.AddComponent<AttackChopper>();
            hunterChopperAI.chargeUp = AttackChopperchargeUp;
            hunterChopperAI.gunSound = AttackChoppergunSound;
            hunterChopperAI.bombSounds =
                AttackChopperbombSounds != null
                    ? (AudioClip[])AttackChopperbombSounds.Clone()
                    : new AudioClip[0];
            hunterChopperAI.alertSounds =
                AttackChopperalertSounds != null
                    ? (AudioClip[])AttackChopperalertSounds.Clone()
                    : new AudioClip[0];
            hunterChopperAI.deathSounds =
                AttackChopperdeathSounds != null
                    ? (AudioClip[])AttackChopperdeathSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(hunterChopper);
            return hunterChopperAI;
        }

        public Balloon SpawnBalloon(Vector3 position, Quaternion rotation, Transform parent)
        {
            GameObject BalloonPrefab = BalloonPrefabs[RandomInt(0, BalloonPrefabs.Length)];
            if (BalloonPrefab == null)
            {
                Debug.LogError("Balloon prefab is null. Cannot spawn Balloon.");
                return null;
            }
            GameObject balloon = Instantiate(BalloonPrefab, position, rotation);
            if (balloon == null)
            {
                Debug.LogError("Failed to instantiate Balloon.");
                return null;
            }
            Balloon balloonAI = balloon.AddComponent<Balloon>();
            balloonAI.AddComponent<PhysicObject>();

            GameObject ropeGO = new GameObject("Rope");
            ropeGO.transform.position = balloon.transform.position;

            Rope rope = ropeGO.AddComponent<Rope>();
            rope.StartPoint = balloon.transform;
            rope.EndPoint = parent;
            rope.EndDetached = false;

            rope.Segments = 24;
            rope.Slack = 0.35f;
            rope.SolverIterations = 3;
            rope.Energy = 0.98f;
            rope.GravityScale = 1.0f;
            rope.SimulateRope = true;

            rope.LockStartPoint = true;
            rope.LockEndPoint = true;
            rope.LockStartDirection = false;
            rope.LockEndDirection = false;

            rope.RopeMaterial = PrecacheAsset<Material>("RopeMat");
            rope.Width = 0.03f;
            rope.TextureScale = 4.0f;
            rope.ScrollSpeed = 0f;
            rope.TileTextureByLength = true;

            rope.Collide = false;
            rope.EnableWindForces = true;
            rope.Wind = Vector3.zero;

            this.DelayedActionFrames(2, () =>
            {
                rope._ropeLength = Vector3.Distance(
                balloon.transform != null ? balloon.transform.transform.position : Vector3.zero,
                parent != null ? parent.position : Vector3.zero);
            });

            if (balloon.TryGetComponent<Rigidbody>(out Rigidbody balloonRb) && parent.TryGetComponent<Rigidbody>(out Rigidbody parentRb))
            {
                SpringJoint springJoint = balloon.AddComponent<SpringJoint>();
                springJoint.connectedBody = parentRb;
                springJoint.autoConfigureConnectedAnchor = false;
                springJoint.anchor = Vector3.zero;
                springJoint.connectedAnchor = Vector3.zero;
                springJoint.spring = 10f;
                springJoint.damper = 1f;
                springJoint.minDistance = 0.1f;
                springJoint.maxDistance = 0.5f;
            }
            else
            {
                Debug.LogError("Either balloon or parent does not have a Rigidbody component.");
            }
            Plugin.Instance.createdObjects.Add(ropeGO);
            createdObjects.Add(balloon);
            return balloonAI;
        }

        public GNPC SpawnDog(Vector3 position, Quaternion rotation)
        {
            if (DogPrefab == null)
            {
                Debug.LogError("Dog prefab is null. Cannot spawn Dog.");
                return null;
            }
            GameObject dog = Instantiate(DogPrefab, position, rotation);
            if (dog == null)
            {
                Debug.LogError("Failed to instantiate Dog.");
                return null;
            }
            Dog dogAI = dog.AddComponent<Dog>();
            createdObjects.Add(dog);
            return dogAI;
        }

        public GNPC SpawnLambdaChopper(Vector3 position, Quaternion rotation)
        {
            if (FriendlyAttackChopperPrefab == null)
            {
                Debug.LogError("Hunter Chopper prefab is null. Cannot spawn Hunter Chopper.");
                return null;
            }
            GameObject hunterChopper = Instantiate(FriendlyAttackChopperPrefab, position, rotation);
            if (hunterChopper == null)
            {
                Debug.LogError("Failed to instantiate Hunter Chopper.");
                return null;
            }
            LambdaChopper hunterChopperAI = hunterChopper.AddComponent<LambdaChopper>();
            hunterChopperAI.chargeUp = AttackChopperchargeUp;
            hunterChopperAI.gunSound = AttackChoppergunSound;
            hunterChopperAI.bombSounds =
                AttackChopperbombSounds != null
                    ? (AudioClip[])AttackChopperbombSounds.Clone()
                    : new AudioClip[0];
            hunterChopperAI.alertSounds =
                AttackChopperalertSounds != null
                    ? (AudioClip[])AttackChopperalertSounds.Clone()
                    : new AudioClip[0];
            hunterChopperAI.deathSounds =
                AttackChopperdeathSounds != null
                    ? (AudioClip[])AttackChopperdeathSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(hunterChopper);
            return hunterChopperAI;
        }

        public GNPC SpawnHopperMine(Vector3 position, Quaternion rotation)
        {
            if (HopperMinePrefab == null)
            {
                Debug.LogError("Hopper Mine prefab is null. Cannot spawn Hopper Mine.");
                return null;
            }
            GameObject hopperMine = Instantiate(HopperMinePrefab, position, rotation);
            if (hopperMine == null)
            {
                Debug.LogError("Failed to instantiate Hopper Mine.");
                return null;
            }
            CombineMine hopperMineAI = hopperMine.AddComponent<CombineMine>();
            createdObjects.Add(hopperMine);
            return hopperMineAI;
        }

        public GNPC SpawnFloorTurret(Vector3 positon, Quaternion rotation)
        {
            if (FloorTurretPrefab == null)
            {
                Debug.LogError("Floor Turret prefab is null. Cannot spawn Floor Turret.");
                return null;
            }
            GameObject FloorTurret = Instantiate(FloorTurretPrefab, positon, rotation);
            if (FloorTurret == null)
            {
                Debug.LogError("Failed to instantiate Floor Turret.");
                return null;
            }
            FloorTurret floorTurret = FloorTurret.AddComponent<FloorTurret>();
            /*         public AudioClip FloorTurretdeploySound;
public AudioClip FloorTurretretractSound;
public AudioClip FloorTurretalertSound;
public AudioClip FloorTurretactiveSound; // before starts shooting
public AudioClip[] FloorTurretshootSounds;
*/
            floorTurret.deploySound = FloorTurretdeploySound;
            floorTurret.retractSound = FloorTurretretractSound;
            floorTurret.alertSound = FloorTurretalertSound;
            floorTurret.activeSound = FloorTurretactiveSound;
            floorTurret.pingSound = FloorTurretpingSound;
            floorTurret.shootSounds =
                FloorTurretshootSounds != null
                    ? (AudioClip[])FloorTurretshootSounds.Clone()
                    : new AudioClip[0];
            createdObjects.Add(FloorTurret);
            return floorTurret;
        }

        public GNPC SpawnKa_12(Vector3 position, Quaternion rotation)
        {
            if (Ka12Prefab == null)
            {
                Debug.LogError("Hunter Chopper prefab is null. Cannot spawn Hunter Chopper.");
                return null;
            }
            GameObject hunterChopper = Instantiate(Ka12Prefab, position, rotation);
            if (hunterChopper == null)
            {
                Debug.LogError("Failed to instantiate Hunter Chopper.");
                return null;
            }
            Ka_27 hunterChopperAI = hunterChopper.AddComponent<Ka_27>();
            hunterChopperAI.chargeUp = Ka12Charge;
            hunterChopperAI.gunSound = Ka12GunSound;
            hunterChopperAI.alertSounds =
                Ka12AlertAndDeath != null
                    ? (AudioClip[])Ka12AlertAndDeath.Clone()
                    : new AudioClip[0];
            hunterChopperAI.deathSounds =
                Ka12AlertAndDeath != null
                    ? (AudioClip[])Ka12AlertAndDeath.Clone()
                    : new AudioClip[0];
            createdObjects.Add(hunterChopper);
            return hunterChopperAI;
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

        public GNPC SpawnClassicStrider(Vector3 position, Quaternion rotation)
        {
            if (Classic_StriderPrefab == null)
            {
                Debug.LogError("Strider prefab is null. Cannot spawn Strider.");
                return null;
            }
            GameObject strider = Instantiate(Classic_StriderPrefab, position, rotation);
            if (strider == null)
            {
                Debug.LogError("Failed to instantiate Strider.");
                return null;
            }
            ClassicStrider striderAI = strider.AddComponent<ClassicStrider>();
            striderAI.walkSounds = Classic_StriderwalkSounds;
            striderAI.alertSounds = Classic_StrideralertSounds;
            striderAI.cannonSounds = Classic_StridercannonSounds;
            striderAI.damageSounds = Classic_StriderdamageSounds;
            striderAI.deathSounds = Classic_StriderdeathSounds;
            striderAI.ShootWarningLayerSounds = Classic_StriderShootWarningLayerSounds;
            striderAI.animator = strider.GetComponentInChildren<Animator>();

            createdObjects.Add(strider);

            return striderAI;
        }

        public GNPC SpawnStrider(Vector3 position, Quaternion rotation, bool isAgressive = false)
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
            striderAI.isAgressive = isAgressive;
            striderAI.striderFootstepSound = striderFootstepSound;
            striderAI.striderSkewerSound = striderSkewerSound;
            striderAI.striderMinigun = striderMinigun;
            striderAI.gunship_belly_chargeUp = gunship_belly_chargeUp;
            striderAI.gunship_belly_attack = gunship_belly_attack;
            striderAI.striderAlert = striderAlert;
            striderAI.striderPain = striderPain;
            striderAI.striderDeath = striderDeath;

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
                (Classic_StriderPrefab, (pos, rot) => SpawnClassicStrider(pos, rot)),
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
            var tentacleAI = tentacle.AddComponent<Tentacle>();
            createdObjects.Add(tentacle);
            return tentacleAI;
        }

        public GNPC SpawnHeadcrab(
            Vector3 position,
            Quaternion rotation,
            HeadcrabType type = HeadcrabType.Fast, bool CanOfBeanCrab = false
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

            Headcrab ai = headcrab.AddComponent<Headcrab>();
            ai.WillCrawlFromCanisterWhenSpawned = CanOfBeanCrab;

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
                    ai.PoisionScreams =
                        PoisionScreams != null
                            ? (AudioClip[])PoisionScreams.Clone()
                            : new AudioClip[0];
                    ai.poisionJunmps =
                        poisionJunmps != null
                            ? (AudioClip[])poisionJunmps.Clone()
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

        /*public GNPC SpawnApache(Vector3 position, Quaternion rotation)
        {
            if (ApacheClassicPrefab == null)
            {
                Debug.LogError("Apache prefab is null. Cannot spawn Apache.");
                return null;
            }

            GameObject apache = Instantiate(ApacheClassicPrefab, position, rotation);
            if (apache == null)
            {
                Debug.LogError("Failed to instantiate Apache.");
                return null;
            }

            ClassicApache apacheAI = apache.AddComponent<ClassicApache>();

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
        }*/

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
            return SpawnScientist(position, rotation, false);
        }

        public Scientist SpawnScientist(Vector3 position, Quaternion rotation, bool seated, Scientist.CorpsePose? corpse = null)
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
            ai.Seated = seated;
            ai.InitialCorpse = corpse;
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
            if (controllerPrefab == null)
                return SpawnClassicAlienController(position, rotation);
            var instance = Instantiate(controllerPrefab, position, rotation);
            var controller = instance.AddComponent<Controller>();
            createdObjects.Add(instance);
            return controller;
        }

        internal GNPC SpawnClassicAlienController(Vector3 position, Quaternion rotation)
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
            ClassicBarnacle barnacleAI = barnacle.AddComponent<ClassicBarnacle>();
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

        public GNPC SpawnBarneyCalhoun(Vector3 position, Quaternion rotation) => SpawnBarney(position, rotation);

        public Barney SpawnBarney(Vector3 position, Quaternion rotation, Barney.CorpsePose? pose = null)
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
            Barney ai = barney.AddComponent<Barney>();
            ai.InitialCorpse = pose;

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
            => SpawnTurretVariant(TurretPrefab, Turret.TurretKind.Large, position, rotation);

        public GNPC SpawnMiniTurret(Vector3 position, Quaternion rotation)
            => SpawnTurretVariant(MiniTurretPrefab, Turret.TurretKind.Mini, position, rotation);

        public GNPC SpawnSentry(Vector3 position, Quaternion rotation)
            => SpawnTurretVariant(SentryPrefab, Turret.TurretKind.Sentry, position, rotation);

        private GNPC SpawnTurretVariant(GameObject prefab, Turret.TurretKind kind, Vector3 position, Quaternion rotation)
        {
            if (prefab == null)
            {
                Debug.LogError("Turret prefab is null. Cannot spawn Turret.");
                return null;
            }

            GameObject turret = Instantiate(prefab, position, rotation);
            if (turret == null)
            {
                Debug.LogError("Failed to instantiate Turret.");
                return null;
            }

            Turret ai = turret.AddComponent<Turret>();
            ai.Kind = kind;
            ai.ceilingMounted = Vector3.Dot(rotation * Vector3.up, Vector3.down) > .5f;

            createdObjects.Add(turret);
            return ai;
        }

        public GNPC SpawnAntlion(Vector3 position, Quaternion rotation, bool startBurrowed = false)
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
            ai.unBorrowWhenSpawned = startBurrowed;
            createdObjects.Add(antlion);
            return ai;
        }
        public GNPC SpawnAntlionWorker(Vector3 position, Quaternion rotation, bool startBurrowed = false)
        {
            if (AntlionWorkerPrefab == null)
            {
                Debug.LogError("Antlion prefab is null. Cannot spawn Antlion.");
                return null;
            }
            GameObject antlion = Instantiate(AntlionWorkerPrefab, position, rotation);
            if (antlion == null)
            {
                Debug.LogError("Failed to instantiate Antlion.");
                return null;
            }
            Antlion ai = antlion.AddComponent<Antlion>();
            ai.unBorrowWhenSpawned = startBurrowed;
            ai.isWorker = true;
            createdObjects.Add(antlion);
            return ai;
        }

        public GNPC SpawnClassicAntlion(Vector3 position, Quaternion rotation)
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
            ClassicAntlion ai = antlion.AddComponent<ClassicAntlion>();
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

        public GNPC SpawnClassicAntlionGuard(Vector3 position, Quaternion rotation)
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
            ClassicAntlionGuard ai = antlionGuard.AddComponent<ClassicAntlionGuard>();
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
            createdObjects.Add(antlionGuard);
            return ai;
        }

        public GNPC SpawnCityScanner(Vector3 position, Quaternion rotation, CityScanner.ScannerType type)
        {
            GameObject prefab = type switch
            {
                CityScanner.ScannerType.CityScanner => CityScannerPrefab,
                CityScanner.ScannerType.ShieldScanner => ShieldScannerPrefab,
                _ => throw new NotImplementedException($"City Scanner type {type} not implemented"),
            };
            if (prefab == null)
            {
                Debug.LogError("CityScanner prefab is null. Cannot spawn City Scanner.");
                return null;
            }
            GameObject cityScanner = Instantiate(prefab, position, rotation);
            if (cityScanner == null)
            {
                Debug.LogError("Failed to instantiate City Scanner.");
                return null;
            }
            CityScanner ai = cityScanner.AddComponent<CityScanner>();
            ai.Type = type;
            createdObjects.Add(cityScanner);
            return ai;
        }
        public GNPC SpawnClassicCityScanner(Vector3 position, Quaternion rotation)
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
            ClassicCityScanner ai = cityScanner.AddComponent<ClassicCityScanner>();
            ai.alertSounds =
                ClassicCityScanneralertSounds != null
                    ? (AudioClip[])ClassicCityScanneralertSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                ClassicCityScannerdeathSounds != null
                    ? (AudioClip[])ClassicCityScannerdeathSounds.Clone()
                    : new AudioClip[0];
            ai.idleSounds =
                ClassicCityScanneridleSounds != null
                    ? (AudioClip[])ClassicCityScanneridleSounds.Clone()
                    : new AudioClip[0];
            ai.flashSounds =
                ClassicCityScannerflashSounds != null
                    ? (AudioClip[])ClassicCityScannerflashSounds.Clone()
                    : new AudioClip[0];

            createdObjects.Add(cityScanner);
            return ai;
        }

        public GNPC SpawnAlienGrunt(Vector3 position, Quaternion rotation)
        {
            if (aGruntPrefab == null)
                return SpawnClassicAlienGrunt(position, rotation);

            GameObject grunt = Instantiate(aGruntPrefab, position, rotation);
            var ai = grunt.AddComponent<AGrunt>();
            createdObjects.Add(grunt);
            return ai;
        }

        internal GNPC SpawnClassicAlienGrunt(Vector3 position, Quaternion rotation)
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
            var animator = nihilanth.GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null &&
                animator.runtimeAnimatorController.name == "Nihilanth")
            {
                var boss = nihilanth.AddComponent<Nihilanth>();
                createdObjects.Add(nihilanth);
                return boss;
            }
            ClassicNihilanth ai = nihilanth.AddComponent<ClassicNihilanth>();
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
            Bullchicken ai = bullSquid.AddComponent<Bullchicken>();
            createdObjects.Add(bullSquid);
            return ai;
        }
        public GNPC SpawnClassicBullSquid(Vector3 position, Quaternion rotation)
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

            ClassicBullSquid ai = bullSquid.AddComponent<ClassicBullSquid>();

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

        public void Cleanup(GameObject[] exclude = null, bool showNotif = true)
        {
            int objectCount = createdObjects.Count;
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
            if (showNotif)
            {
                NotificationSystem.Instance.ShowNotification(NotificationSystem.NotificationType.Cleanup, $"Cleaned up {objectCount} {(objectCount > 1 ? "objects" : "object")}");
            }

            foreach (var obj in createdObjects)
            {
                if (obj == null)
                {
                    createdObjects.Remove(obj);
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
            var playerColliders = UnityEngine.Pool.ListPool<Collider>.Get();
            var parentColliders = UnityEngine.Pool.ListPool<Collider>.Get();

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

            UnityEngine.Pool.ListPool<Collider>.Release(playerColliders);
            UnityEngine.Pool.ListPool<Collider>.Release(parentColliders);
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
            Music,
            Util,
        }

        private MenuTab currentTab = MenuTab.Spawnables;

        private Vector2 addonsScrollPosition = Vector2.zero,
            spawnablesScrollPosition = Vector2.zero;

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
            if (!didGameFinallyInit)
            {
                // draw Texture2D GPhysIconWithBG in the center of the screen, and then have a background behind it with the color 82, 113, 255 that covers the whole screen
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

            // ongui will no longer be used.
#if false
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

                case MenuTab.Util:
                    GUI.Label(new Rect(50, 75, 200, 25), "Util", categoryStyle);
                    DrawUtilContent();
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
#endif
        }


        public void DrawUtilContent()
        {
            const int buttonWidth = 140;
            const int buttonHeight = 30;
            const int margin = 10;
            int buttonsPerRow = Mathf.FloorToInt((Screen.width - 120) / (buttonWidth + margin));
            int sectionY = 0;
            int currentIndex = 0;

            // Calculate total content height
            int totalButtons = utilityButtons.Count + 15 + 10 + 8 + 6; // Estimate for all sections
            int totalRows = Mathf.CeilToInt((float)totalButtons / buttonsPerRow);
            int totalContentHeight = (totalRows + 8) * (buttonHeight + margin) + 200; // Extra space for headers

            Rect viewRect = new Rect(50, 110, Screen.width - 100, Screen.height - 200);
            Rect contentRect = new Rect(0, 0, Screen.width - 120, totalContentHeight);

            addonsScrollPosition = GUI.BeginScrollView(viewRect, addonsScrollPosition, contentRect);

            void DrawSectionHeader(string title)
            {
                const int headerHeight = 35;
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
                sectionY += headerHeight + 10;
                currentIndex = 0;
            }

            void EndSection()
            {
                int rowsUsed = (currentIndex + buttonsPerRow - 1) / buttonsPerRow;
                sectionY += rowsUsed * (buttonHeight + margin) + 20;
            }

            void DrawButton(string name, Action action, Color? textColor = null)
            {
                int column = currentIndex % buttonsPerRow;
                int row = currentIndex / buttonsPerRow;
                int x = column * (buttonWidth + margin);
                int y = sectionY + row * (buttonHeight + margin);

                var style = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 12,
                    alignment = TextAnchor.MiddleCenter
                };

                if (textColor.HasValue)
                    style.normal.textColor = textColor.Value;

                if (GUI.Button(new Rect(x, y, buttonWidth, buttonHeight), name, style))
                {
                    try
                    {
                        action();
                        if (uiAudioSource && clickAudioClip)
                            uiAudioSource.PlayOneShot(clickAudioClip);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"Error executing {name}: {ex.Message}");
                    }
                }

                currentIndex++;
            }

            // === CORE UTILITIES ===
            DrawSectionHeader("Core Utilities");
            foreach (var utility in utilityButtons)
            {
                DrawButton(utility.Key, utility.Value);
            }
            EndSection();

            // === PLAYER UTILITIES ===
            DrawSectionHeader("Player Utilities");
            DrawButton("Teleport to Origin", () =>
            {
                var player = GTPlayer.Instance;
                if (player != null)
                    player.transform.position = Vector3.zero;
            });
            DrawButton("Reset Player Rotation", () =>
            {
                var player = GTPlayer.Instance;
                if (player != null)
                    player.transform.rotation = Quaternion.identity;
            });
            DrawButton("Infinite Health", () =>
            {
                if (GTHealth.Instance != null)
                    GTHealth.Instance.SetHealth(GTHealth.Instance.maxHealth);
            });
            DrawButton("Show Credits", () => CreditsManager.ShowCredits());
            DrawButton("Screenshot", () => _ = TakePhotoAsync(Camera.main, "", false, "gphys_screenshot", 1920, 1080));
            EndSection();

            // === HEV SUIT UTILITIES ===
            DrawSectionHeader("H.E.V. Suit System");
            DrawButton("Play HEV Logon", () => HEVSuit.Instance.PlayPredefinedSequence("logon", true), Color.cyan);
            DrawButton("Play HEV PowerUp", () => HEVSuit.Instance.PlayPredefinedSequence("powerup", true), Color.cyan);
            DrawButton("Play Flatline", () => HEVSuit.Instance.StartCoroutine(HEVSuit.Instance.PlayFlatline()), Color.red);
            DrawButton("HEV Heal 25", () => HEVSuit.Instance.Heal(25f, GTHealth.Instance.currentHealth), Color.green);
            DrawButton("HEV Heal 50", () => HEVSuit.Instance.Heal(50f, GTHealth.Instance.currentHealth), Color.green);
            DrawButton("HEV Heal 100", () => HEVSuit.Instance.Heal(100f, GTHealth.Instance.currentHealth), Color.green);
            DrawButton("Show HEV GUI", () =>
            {
                if (VRGUI.Instance != null)
                    VRGUI.Instance.StartCoroutine(VRGUI.Instance.ShowHEVWidget());
            });
            EndSection();

            // === GNPC UTILITIES ===
            DrawSectionHeader("GNPC Management");
            DrawButton("Kill All NPCs", () => KillAllNPCs(), Color.red);
            DrawButton("Heal All NPCs", () =>
            {
                foreach (var gnpc in SpawnedGNPCs_GNPCType)
                {
                    if (gnpc != null && !gnpc.IsDead)
                        gnpc.Heal(gnpc.maxHealth);
                }
            }, Color.green);
            DrawButton("Damage All NPCs", () =>
            {
                foreach (var gnpc in SpawnedGNPCs_GNPCType)
                {
                    if (gnpc != null && !gnpc.IsDead)
                        gnpc.TakeDamage(25f, "Server");
                }
            }, Color.yellow);
            DrawButton("Toggle NPC Thinking", () =>
            {
                GNPC.globalDisableThinking = !GNPC.globalDisableThinking;
                Debug.Log($"Global NPC thinking: {!GNPC.globalDisableThinking}");
            });
            DrawButton("Force NPCs Idle", () =>
            {
                foreach (var gnpc in SpawnedGNPCs_GNPCType)
                {
                    if (gnpc != null)
                        gnpc.ForceChangeState("idle");
                }
            });
            DrawButton("NPC Count Info", () =>
            {
                int totalNPCs = SpawnedGNPCs_GNPCType?.Count ?? 0;
                int aliveNPCs = SpawnedGNPCs_GNPCType?.Count(npc => npc != null && !npc.IsDead) ?? 0;
                Debug.Log($"Total NPCs: {totalNPCs}, Alive: {aliveNPCs}");
                if (VRGUI.Instance != null)
                    VRGUI.Instance.ShowCaptionsText($"NPCs: {totalNPCs} total, {aliveNPCs} alive", Color.cyan, 3f);
            });
            EndSection();

            // === HEADCRAB CANISTER UTILITIES ===
            DrawSectionHeader("Headcrab Canister System");
            var playerPos = GTPlayer.Instance?.transform.position ?? Vector3.zero;
            var frontPos = playerPos + GTPlayer.Instance?.transform.forward * 10f ?? Vector3.forward * 10f;

            DrawButton("Launch Single Strike", () =>
            {
                HeadcrabCanisterManager.LaunchStrikeAt(frontPos, HeadcrabType.Normal, 4);
            }, Color.orange);
            DrawButton("Launch Fast Headcrabs", () =>
            {
                HeadcrabCanisterManager.LaunchStrikeAt(frontPos, HeadcrabType.Fast, 6);
            }, Color.yellow);
            DrawButton("Launch Poison Headcrabs", () =>
            {
                HeadcrabCanisterManager.LaunchStrikeAt(frontPos, HeadcrabType.Poison, 3);
            }, Color.green);
            DrawButton("Random Strikes", () =>
            {
                HeadcrabCanisterManager.CreateRandomAttack(playerPos, 20f, 5);
            });
            DrawButton("Circular Barrage", () =>
            {
                var barrage = HeadcrabCanisterManager.Instance.CreateCircularBarrage(playerPos, 15f, 8);
                HeadcrabCanisterManager.Instance.LaunchBarrage(barrage);
            });
            DrawButton("Emergency Stop", () => HeadcrabCanisterManager.Instance?.EmergencyStop(), Color.red);
            DrawButton("Play Warning Siren", () => HeadcrabCanisterManager.Instance?.PlayWarningSound(10f));
            EndSection();

            // === PROFILER & DEBUG ===
            DrawSectionHeader("Debug & Performance");
            DrawButton("Toggle GProfiler", () =>
            {
                if (GProfiler.Instance != null)
                {
                    // Toggle visibility by simulating F12 key
                    var profiler = GProfiler.Instance;
                    var field = typeof(GProfiler).GetField("_visible", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                    if (field != null)
                    {
                        bool current = (bool)field.GetValue(null);
                        field.SetValue(null, !current);
                    }
                }
            });
            DrawButton("Start Profiling", () => GProfiler.Begin("Manual Test"));
            DrawButton("End Profiling", () => GProfiler.End("Manual Test"));
            DrawButton("Memory Cleanup", () =>
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            });
            DrawButton("Log Object Count", () =>
            {
                int objCount = createdObjects?.Count ?? 0;
                Debug.Log($"Created Objects: {objCount}");
            });
            EndSection();

            // === MUSIC & AUDIO ===
            DrawSectionHeader("Audio Controls");
            DrawButton("Stop All Music", () =>
            {
                if (Music2D) Music2D.Stop();
                MusicPlayer.StopMusic();
            });
            DrawButton("Play Random Music", () =>
            {
                if (MusicClips.Length > 0)
                    MusicPlayer.PlayMusic(UnityEngine.Random.Range(0, MusicClips.Length));
            });
            DrawButton("Test HEV Sounds", () =>
            {
                var sounds = new[] { "hev_logon", "powerarmor_on", "vitalsigns_on", "safe_day" };
                string randomSound = sounds[UnityEngine.Random.Range(0, sounds.Length)];
                HEVSuit.Instance.PlaySound(randomSound, 1f, true);
            });
            DrawButton("Mute All Audio", () =>
            {
                AudioListener.volume = AudioListener.volume > 0 ? 0 : 1;
            });
            EndSection();

            // === PLUGIN MANAGEMENT ===
            DrawSectionHeader("Plugin Management");
            DrawButton("Reload Plugins", () =>
            {
                string pluginDir = Path.Combine(Paths.PluginPath, "GPhys", "Addons");
                PluginLoader.LoadPluginsFromDirectory(pluginDir, this);
            });
            DrawButton("Update Script Plugins", () => PluginLoader.UpdateScriptedPlugins());
            DrawButton("Plugin Count", () =>
            {
                int count = customPlugins?.Count ?? 0;
                Debug.Log($"Loaded plugins: {count}");
                if (VRGUI.Instance != null)
                    VRGUI.Instance.ShowCaptionsText($"Plugins: {count}", Color.cyan, 2f);
            });
            EndSection();

            // === SENTENCES SYSTEM ===
            if (SentencesSystem.Instance != null)
            {
                DrawSectionHeader("Sentences System");
                DrawButton("Test Sentence", () =>
                {
                    var source = GetComponent<AudioSource>();
                    if (source == null) source = gameObject.AddComponent<AudioSource>();
                    SentencesSystem.Instance.PlaySentence("test_sentence", source);
                });
                DrawButton("Reload Sentences", () =>
                {
                    string sentencePath = Path.Combine(Paths.ConfigPath, "sentences.txt");
                    if (File.Exists(sentencePath))
                        SentencesSystem.Instance.LoadSentences(sentencePath);
                });
                EndSection();
            }

            GUI.EndScrollView();
        }

        private static int selectedSong = 0;
        private Vector2 scrollPos = Vector2.zero; // Persist scroll position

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
            GUI.Label(new Rect(centerX + 20, centerY + 30, centerWidth - 40, 40),
                $"Now Playing:\n<b>{songName}</b>",
                new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, richText = true });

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
            GUI.Box(new Rect(listX, listY, listWidth, listHeight), "Songs",
                new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.UpperCenter });

            int contentHeight = MusicClips.Length * (buttonHeight + margin);
            scrollPos = GUI.BeginScrollView(new Rect(listX + 8, listY + 32, listWidth - 16, listHeight - 40),
                scrollPos, new Rect(0, 0, listWidth - 32, contentHeight));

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
            // Define tab names and count
            string[] tabNames = { "Spawnables", "Addons", "GameModes", "Settings", "Music", "Util" };
            int tabCount = tabNames.Length;
            int tabWidth = 160, tabHeight = 36, spacing = 12;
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

            // Draw tab buttons dynamically
            for (int i = 0; i < tabCount; i++)
            {
                MenuTab tabEnum = (MenuTab)i;
                bool isActive = currentTab == tabEnum;
                if (GUI.Button(
                    new Rect(startX + i * (tabWidth + spacing), startY, tabWidth, tabHeight),
                    tabNames[i],
                    isActive ? activeTabStyle : inactiveTabStyle
                ))
                {
                    currentTab = tabEnum;
                }
            }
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

        public GameObject TPC;
        public string currentHovered = "";
        static int dpadSelectedIndex = 0;
        static int dpadLastFrameCount = -1;

        //' chat gpt'
        private void DrawSpawnableButtons()
        {
            if (TPC == null)
                TPC = GameObject.Find("Shoulder Camera");

            Vector3 basePos = !Keyboard.current.uKey.isPressed
                ? GorillaTagger.Instance.bodyCollider.transform.position + new Vector3(0, 0.4f, 0)
                : TPC.transform.position;

            const int buttonWidth = 100, margin = 10;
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

            void Draw(string name, Action action, bool isSelected = false)
            {
                if (!HEVSuit.Instance.isPCOrConsoleMode)
                {
                    dpadSelectedIndex = -1; // no selection
                }

                int column = currentIndex % buttonsPerRow;
                int row = currentIndex / buttonsPerRow;
                int x = column * (buttonWidth + margin);
                int y = sectionY + row * (buttonWidth + margin);

                if (!iconDictionary.TryGetValue(name, out Texture2D icon) || icon == null)
                    icon = MakeTexture(Color.gray);

                Rect buttonRect = new Rect(x, y, buttonWidth, buttonWidth);

                // Detect hover
                bool isHover = buttonRect.Contains(Event.current.mousePosition);

                // Optionally change style on hover or selection
                GUIStyle style = new GUIStyle(itemButtonStyle);
                if (isHover || isSelected)
                {
                    style.normal.textColor = Color.yellow;
                    if (isSelected)
                        style.normal.background = MakeTexture(new Color(0.3f, 0.5f, 0.8f));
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

            int totalButtons = 0;
            List<(Action action, string name, int sectionStartIndex, int sectionLength)> buttonActions = new List<(Action, string, int, int)>();
            int sectionStartIndex = 0;

            // Group GPhysObjects by ObjectType
            var groupedObjects = allPrefabs
                .Where(obj => obj != null && obj.Prefab != null && obj.Info != null)
                .GroupBy(obj => obj.Info.ObjectType)
                .OrderBy(group => allPrefabs.FindIndex(p => p.Info != null && p.Info.ObjectType == group.Key));

            // Draw each section based on ObjectType
            foreach (var group in groupedObjects)
            {
                DrawSectionHeader(group.Key);
                int sectionButtonCount = 0;
                foreach (var gphysObj in allPrefabs.Where(obj => obj != null && obj.Prefab != null && obj.Info != null && obj.Info.ObjectType == group.Key))
                {
                    string displayName = !string.IsNullOrEmpty(gphysObj.Info.NickName)
                        ? gphysObj.Info.NickName
                        : gphysObj.Prefab.name;

                    int thisButtonIndex = totalButtons;
                    Action spawnAction = () =>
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
                    };
                    buttonActions.Add((spawnAction, displayName, sectionStartIndex, 0));
                    Draw(displayName, spawnAction, dpadSelectedIndex == thisButtonIndex);
                    totalButtons++;
                    sectionButtonCount++;
                }
                // Update section length for this section
                for (int i = sectionStartIndex; i < sectionStartIndex + sectionButtonCount; i++)
                {
                    var tuple = buttonActions[i];
                    buttonActions[i] = (tuple.action, tuple.name, sectionStartIndex, sectionButtonCount);
                }
                sectionStartIndex += sectionButtonCount;
                EndSection();
            }

            // Draw custom spawnable section if any exist
            if (customSpawnables.Count > 0)
            {
                DrawSectionHeader("Addons");
                int sectionButtonCount = 0;
                foreach (var customSpawnable in customSpawnables)
                {
                    int thisButtonIndex = totalButtons;
                    Action spawnAction = () => SpawnCustomObject(customSpawnable.Key, basePos, Quaternion.identity);
                    buttonActions.Add((spawnAction, customSpawnable.Key, sectionStartIndex, 0));
                    Draw(customSpawnable.Key, spawnAction, HEVSuit.Instance.isPCOrConsoleMode && dpadSelectedIndex == thisButtonIndex);
                    totalButtons++;
                    sectionButtonCount++;
                }
                for (int i = sectionStartIndex; i < sectionStartIndex + sectionButtonCount; i++)
                {
                    var tuple = buttonActions[i];
                    buttonActions[i] = (tuple.action, tuple.name, sectionStartIndex, sectionButtonCount);
                }
                sectionStartIndex += sectionButtonCount;
                EndSection();
            }

            // --- Gamepad DPad navigation logic ---
            if (Gamepad.current != null && totalButtons > 0 && HEVSuit.Instance.isPCOrConsoleMode)
            {
                // Only update once per frame
                if (dpadLastFrameCount != Time.frameCount)
                {
                    dpadLastFrameCount = Time.frameCount;
                    int prevIndex = dpadSelectedIndex;
                    int col = dpadSelectedIndex % buttonsPerRow;
                    int row = dpadSelectedIndex / buttonsPerRow;

                    // DPad navigation
                    if (Gamepad.current.dpad.right.wasPressedThisFrame)
                    {
                        if (col < buttonsPerRow - 1 && dpadSelectedIndex + 1 < totalButtons)
                            dpadSelectedIndex++;
                    }
                    else if (Gamepad.current.dpad.left.wasPressedThisFrame)
                    {
                        if (col > 0)
                            dpadSelectedIndex--;
                    }
                    else if (Gamepad.current.dpad.down.wasPressedThisFrame)
                    {
                        if (dpadSelectedIndex + buttonsPerRow < totalButtons)
                            dpadSelectedIndex += buttonsPerRow;
                        else
                        {
                            // Clamp to last button in last row
                            int lastRow = (totalButtons - 1) / buttonsPerRow;
                            dpadSelectedIndex = Math.Min(dpadSelectedIndex + buttonsPerRow, totalButtons - 1);
                        }
                    }
                    else if (Gamepad.current.dpad.up.wasPressedThisFrame)
                    {
                        if (dpadSelectedIndex - buttonsPerRow >= 0)
                            dpadSelectedIndex -= buttonsPerRow;
                    }

                    // Clamp index
                    dpadSelectedIndex = Mathf.Clamp(dpadSelectedIndex, 0, totalButtons - 1);

                    // DPad/A button to activate
                    if (Gamepad.current.aButton.wasPressedThisFrame)
                    {
                        buttonActions[dpadSelectedIndex].action?.Invoke();
                        OnNetworkEventHappened();
                        uiAudioSource.PlayOneShot(clickAudioClip);
                    }
                }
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
            => TrySpawnTurret(basePos, Turret.TurretKind.Large);

        private void TrySpawnTurret(Vector3 basePos, Turret.TurretKind kind)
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
            if (kind == Turret.TurretKind.Mini) SpawnMiniTurret(chosen.point, rot);
            else SpawnTurret(chosen.point, rot);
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
            { "Test Campaign", () => MapManager.EnterMap(typeof(XenPart1)) },
            { "Tech Demo", () => MapManager.EnterMap(typeof(TechDemoRoom)) },
            { "Unload Map", MapManager.ExitMap },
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
                        15f
                    )
            },
            { "Give HEV", () => HEVSuit.Instance.hevEquiped = true },
            { "Give HEV LJM", () => HEVSuit.Instance.AddExtension(new HEVLongJumpModule()) },
            { "Give HEV LE", () => HEVSuit.Instance.AddExtension(new HEVLaserEyes()) },
            { "Kill All GNPCs", () => KillAllNPCs() },
            { "Toggle GodMode", () => GTHealth.godMode.SetValue(GTHealth.godMode.Value == "1" ? "0" : "1") },
            { "Cleanup", () => Plugin.Instance.Cleanup() },
        };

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
                        Debug.LogError($"Failed to kill GNPC {npc.name}: {e.Message}");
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
            const int buttonWidth = 150, margin = 10;
            int buttonCount = utilityButtons.Count;
            int maxWidth = Screen.width - 40;
            int totalWidth = buttonWidth * buttonCount + margin * (buttonCount - 1);

            // If buttons overflow, scale down button width to fit all
            int scaledButtonWidth = buttonWidth;
            if (totalWidth > maxWidth)
            {
                scaledButtonWidth = Mathf.FloorToInt((maxWidth - margin * (buttonCount - 1)) / buttonCount);
                totalWidth = scaledButtonWidth * buttonCount + margin * (buttonCount - 1);
            }

            int startX = (Screen.width - totalWidth) / 2;
            int y = Screen.height - 80;

            int i = 0;
            foreach (var kvp in utilityButtons)
            {
                int x = startX + i * (scaledButtonWidth + margin);
                if (GUI.Button(new Rect(x, y, scaledButtonWidth, 30), kvp.Key, utilityButtonStyle))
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
            // log every prefab name first
            allPrefabs.ForEach(obj =>
            {
                if (obj.Prefab != null)
                    Debug.Log($"Available prefab: {obj.Prefab.name}");
            });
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
                return spawnFunc.spawnFunction(position, rotation);

            Debug.LogWarning($"SpawnObjectWithName: No prefab or custom spawnable found for '{name}'.");
            return null;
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

            PathFinder.myCocksName = scene.name;
            PathFinder.BakeOrLoadNavmesh(false);

            // cool little hunter easter egg sighting sound
            if (scene.name.ToLower().Contains("city"))
            {
                // play sighting sound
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
                        // find the children (CurvePoint_0 - CurvePoint_10) and then make an array of positions then generate a path track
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

                    Debug.Log($"Parsing parts: {string.Join("|", parts)}");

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
                            Debug.Log($"Spawning Manta - Passive: {isPassive}, Circle: {isCircle}, Radius: {circleRadius}, Speed: {circleSpeed}, Height: {circleHeight}");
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
                gphys["IsInMap"] = MapManager.IsInAMap();
                gphys["CurrentMap"] =
                    MapManager.IsInAMap() && MapManager.Instance.CurrentMap != null
                        ? MapManager.Instance.CurrentMap.GetType().Name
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

        private Stack<GameObject> undoStack = new Stack<GameObject>();
        private Stack<(string name, Vector3 pos, Quaternion rot)> redoStack = new Stack<(string, Vector3, Quaternion)>();
        public string lastUndo = ""; public Vector3 lastPos; public Quaternion lastRot;

        public void Undo()
        {
            if (createdObjects.Count > 0)
            {
                var last = createdObjects[^1];
                if (last != null)
                {
                    // Store for redo
                    redoStack.Push((last.name, last.transform.position, last.transform.rotation));

                    // Store for undo notification
                    lastUndo = last.name;
                    lastPos = last.transform.position;
                    lastRot = last.transform.rotation;

                    // Destroy object
                    Destroy(last);
                    createdObjects.RemoveAt(createdObjects.Count - 1);
                    UpdateProps();
                    NotificationSystem.Instance.ShowNotification(NotificationSystem.NotificationType.Undo, $"Undid {lastUndo}");
                }
            }
        }

        public void Redo()
        {
            if (redoStack.Count > 0)
            {
                var item = redoStack.Pop();
                SpawnObjectWithName(item.name, item.pos, item.rot);
                lastUndo = item.name; // keep for notification
                NotificationSystem.Instance.ShowNotification(NotificationSystem.NotificationType.Undo, $"Redid {lastUndo}");
            }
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
        internal const string GUID = "Rhosyn.GPhys",
            Name = "GPhys",
            Version = "0.2";
    }
}
