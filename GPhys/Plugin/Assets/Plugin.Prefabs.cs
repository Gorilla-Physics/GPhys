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

using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.Objects.RaceX.PitFamily;
using GPhys.Types.Objects.RaceX.ShockFamily;
using GPhys.Types.Objects.RaceX.ShockFamily.Heavy;
using GPhys.Types.Objects.RaceX.StandFamily;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys
{
    public partial class Plugin
    {
        public List<GameObject> PhysicPrefabs { get; private set; } = new List<GameObject>();
        public GameObject PhysGunPrefab => Prefabs.Get("PhysGun_P");
        public GameObject GravGunPrefab => Prefabs.Get("GravGun_P");
        public GameObject ToolGunPrefab => Prefabs.Get("ToolGun_P");
        public GameObject BombPrefab => Prefabs.Get("Bomb_P");
        public GameObject HeadcrabPrefab = null;
        private GameObject retroHeadcrabPrefab => Prefabs.Get("RetroHeadcrab_P");
        private GameObject retroBullsquidPrefab => Prefabs.Get("RetroBullsquid_P");
        private GameObject retroHoundeyePrefab => Prefabs.Get("RetroHoundeye_P");
        private GameObject retroZombiePrefab => Prefabs.Get("RetroZombie_P");
        private GameObject retroApachePrefab => Prefabs.Get("RetroApache_P");
        private GameObject retroOspreyPrefab => Prefabs.Get("RetroOsprey_P");
        public GameObject HeadcrabSlowPrefab = null;                                         // for the slow headcrab, yuh
        public GameObject HeadcrabPoisionPrefab = null;                                      // for the poison headcrab, spooky ass headcrab
        public GameObject HeadcrabBabyPrefab = null;
        public GameObject HoundeyePrefab => Prefabs.Get("Houndeye_P");
        public GameObject HotDogHoundeyePrefab => Prefabs.Get("Hoteye_P"); // houndeye with a hotdog costume, adorable (or a suicidal houndeye)
        public GameObject KnockbackHoundeyePrefab => Prefabs.Get("KnockbackHoundeye_P"); // idk
        public GameObject StarvedHoundeyePrefab => Prefabs.Get("StarvedHoundeye_P"); // skinny houndeye, someone should've fed him, he looks like he needs food badly
        public GameObject BullsquidPrefab { get; private set; } = null;
        public GameObject HawkTuahPrefab { get; private set; } = null;                       // hawk, tuah!
        public GameObject AirboatPrefab => Prefabs.Get("Airboat_P");
        public GameObject ScoutCarPrefab => Prefabs.Get("ScoutCar_P");
        public GameObject petRockPrefab { get; private set; } = null;
        public GameObject evilPetRockPrefab { get; private set; } = null;
        public GameObject BulletHolePrefab { get; private set; } = null;
        public GameObject BulletHoleBloodPrefab { get; private set; } = null;
        public GameObject PipeToolGun { get; private set; } = null;
        public GameObject LavaPrefab { get; private set; } = null;
        public GameObject PistolPrefab { get; private set; } = null;
        public GameObject NPCPistolPrefab { get; private set; } = null;
        public GameObject SCP096Prefab { get; private set; } = null;
        public GameObject StasisCannonPrefab { get; private set; } = null;
        public GameObject SCP173Prefab { get; private set; } = null;
        public GameObject MagnetPrefab { get; private set; } = null;
        public GameObject RocketLauncherPrefab { get; private set; } = null;
        public GameObject CumLauncherPrefab { get; private set; } = null;                    // mortar launcher, just renamed it to be funny
        public GameObject RocketProjectilePrefab { get; private set; } = null;
        private GameObject retroBarnaclePrefab => Prefabs.Get("RetroBarnacle_P");
        public GameObject BarnaclePrefab { get; private set; } = null;
        public GameObject AntlionGrubPrefab { get; private set; } = null;
        public Texture2D placeHolder;
        public Texture2D Combinelogo;
        public GameObject ErrorPrefab;
        public Material ErrorMaterial;
        public GameObject PlasmaGunShipPrefab => Prefabs.Get("PlasmaGunship_P");
        public GameObject GunShipPrefab => Prefabs.Get("Gunship_P");
        public GameObject Classic_StriderPrefab => Prefabs.Get("ClassicStrider_P");
        public GameObject StriderPrefab => Prefabs.Get("Strider_P");
        public GameObject JalopyPrefab => Prefabs.Get("Jalopy_P");
        public GameObject APCPrefab => Prefabs.Get("APC_P");
        public GameObject GonarchPrefab => Prefabs.Get("Gonarch_P");
        public GameObject mortarPrefab;
        public GameObject mortarBoomPrefab => Prefabs.Get("MortarBoom_P");
        public GameObject NihilanthPrefab => Prefabs.Get("Nihilanth_P");
        public GameObject energyBallPrefab;
        public GameObject ScientistPrefab => Prefabs.Get("Scientist_P");
        public GameObject ClassicCityScannerPrefab { get; private set; } = null;
        public GameObject CityScannerPrefab => Prefabs.Get("CityScanner_P");
        public GameObject ShieldScannerPrefab => Prefabs.Get("ShieldScanner_P");
        public GameObject ManHackPrefab { get; private set; } = null;
        public GameObject AntlionPrefab { get; private set; } = null;
        public GameObject AntlionWorkerPrefab => Prefabs.Get("AntlionWorker_P");
        public Material[] antlionSkins;
        public GameObject AntlionGuardPrefab { get; private set; } = null;
        public GameObject AntlionGuardianPrefab { get; private set; } = null;
        public GameObject BarneyCalhounPrefab => Prefabs.Get("Barney_P");
        public GameObject bloodPrefab => Prefabs.Get("BloodShot_P");
        public GameObject TurretPrefab => Prefabs.Get("Turret_P");
        public GameObject MiniTurretPrefab => Prefabs.Get("MiniTurret_P");
        public GameObject SentryPrefab => Prefabs.Get("Sentry_P");
        public GameObject TeleporterPrefab => Prefabs.Get("Teleporter_P");
        public GameObject TPTPrtedPrefab => Prefabs.Get("TeleporterTeleported_P"); // TeleporterPrefab but it doesnt constantly animate
        public GameObject MantaPrefab => Prefabs.Get("Manta_P");
        private GameObject retroBoidPrefab => Prefabs.Get("RetroBoid_P");
        private GameObject retroAFlockPrefab => Prefabs.Get("RetroAflock_P");
        public GameObject BoidPrefab => Prefabs.Get("Boid_P"); // boring because it doesnt have sounds yet im too lazy to make them
        public GameObject XenTreePrefab => Prefabs.Get("XenTree_P"); // Also known as "Hacker Tree", no sounds because they aren't physically able to make sounds
        // i spelt all these wrong, too lazy to change them
        public GameObject GargauntuaPrefab => Prefabs.Get("Gargantua_P"); // big boi, actually can make sounds so let's do it
        public GameObject CreditScreen;
        public GameObject IntroScreen;
        public GameObject CrowbarPrefab => Prefabs.Get("Crowbar_P");
        public GameObject RollerMinePrefab => Prefabs.Get("RollerMine_P");
        public GameObject XenPlantLightPrefab => Prefabs.Get("XenPlantLight_P");
        public GameObject XenSporePrefab => Prefabs.Get("XenSpore_P");
        public GameObject XenSporeSmallPrefab => Prefabs.Get("XenSporeSmall_P");
        public GameObject XenSporeMediumPrefab => Prefabs.Get("XenSporeMedium_P");
        public GameObject XenSporeCloudPrefab => Prefabs.Get("XenSporeCloud_P");
        public GameObject TauCannonPrefab => Prefabs.Get("TauCannon_P");
        public GameObject HornetPrefab => Prefabs.Get("Hornet_P");
        public GameObject AlienGruntPrefab => Prefabs.Get("AlienGrunt_P");
        private GameObject aGruntPrefab;
        public GameObject AlienControllerprefab => Prefabs.Get("AlienController_P");
        private GameObject controllerPrefab;
        public GameObject ACenergyBallPrefab => Prefabs.Get("EnergyOrb_P");
        public GameObject ACheadBallPrefab => Prefabs.Get("EnergyHeadOrb_P");
        public GameObject LongJumpModel => Prefabs.Get("HEVLongJump_P");
        public GameObject CosmeticLJ;
        public GameObject IchthyosaurPrefab => Prefabs.Get("Ichthyosaur_P");
        public GameObject LeechPrefab => Prefabs.Get("Leech_P");
        public GameObject ProtozoanPrefab => Prefabs.Get("Protozoan_P");
        public GameObject ChumtoadPrefab => Prefabs.Get("Chumtoad_P");
        public GameObject TentaclePrefab => Prefabs.Get("Tentacle_P");
        public GameObject SnarkPrefab => Prefabs.Get("Snark_P");
        public GameObject SnarkNestPrefab => Prefabs.Get("SnarkNest_P");
        public GameObject BugPrefab => Prefabs.Get("Bug_P");
        public GameObject HairPrefab => Prefabs.Get("Hair_P");
        public GameObject ThumperPrefab => Prefabs.Get("Thumper_P");
        // ive done it, ive added all of the xen creatures from half life 1!
        // im so proud of myself :3
        public GameObject BatteryPrefab => Prefabs.Get("Battery_P");
        public GameObject humanGruntPrefab => Prefabs.Get("HumanGrunt_P");
        private GameObject hGruntPrefab => Prefabs.Get("HGrunt_P");
        private GameObject hassasinPrefab => Prefabs.Get("Hassasin_P");
        public GameObject GrenadePrefab => Prefabs.Get("Grenade_P");
        public GameObject SMGGrenadePrefab => Prefabs.Get("AR2Grenade_P");
        public static GameObject displacerCannonObject;
        public static GameObject displacerCannonProjectilePrefab;
        public static GameObject displacerCannonBoomPrefab;
        public GameObject PitdronePrefab => Prefabs.Get("PitDrone_P");
        public GameObject ShockRoachPrefab => Prefabs.Get("ShockRoach_P");
        public GameObject VortigorePrefab => Prefabs.Get("ClassicVortigore_P");
        public GameObject VoltigorePrefab => Prefabs.Get("Voltigore_P");
        public GameObject BabyVoltigorePrefab => Prefabs.Get("VoltigoreBaby_P");
        public GameObject BabyVortigorePrefab => Prefabs.Get("ClassicVortigoreBaby_P");
        public GameObject ShockTrooperPrefab => Prefabs.Get("ShockTrooper_P");
        public GameObject SpritePrefab => Prefabs.Get("Sprite_P"); // no sounds for the sprite, its a silent killer
        public GameObject PitwormPrefab => Prefabs.Get("Pitworm_P"); // finally! an npc that DOESNT need a ragdoll counterpart! or any static props for that matter!
        public GameObject GenewormPrefab => Prefabs.Get("Geneworm_P");
        public Texture2D GenewormbothEyesOpen;
        public Texture2D GenewormleftEyeClosed;
        public Texture2D GenewormrightEyeClosed;
        public Texture2D GenewormbothEyesClosed;
        public GameObject RoachPrefab => Prefabs.Get("Roach_P");
        public Material electricBoltMat;
        public GameObject ControlSpherePrefab => Prefabs.Get("ControlSphere_P");
        public GameObject ExplosionEffect => Prefabs.Get("ExplosionEffect");
        public GameObject SmokeExplosion => Prefabs.Get("SmokeBoom_P");
        public GameObject SmokeTrail => Prefabs.Get("SmokeTrail_P");
        public GameObject SmokeSteam => Prefabs.Get("Smoking_P");
        public GameObject ArcherPrefab => Prefabs.Get("Archer_P");
        public GameObject ApacheClassicPrefab => Prefabs.Get("ClassicApache_P");
        public GameObject ApacheRocketPrefab => Prefabs.Get("ApacheMissile_P");
        public GameObject ApachePrefab => Prefabs.Get("Apache_P");
        public GameObject HeadcrabCanisterPrefab;
        public GameObject LambdaCachePrefab => Prefabs.Get("LambdaCache_P");
        public GameObject OspreyPrefab => Prefabs.Get("Osprey_P");
        public Material WaterMaterial;
        public GameObject BluePortalPrefab => Prefabs.Get("Portal_P");
        public GameObject OrangePortalPrefab => Prefabs.Get("Orange_Portal_P");
        public GameObject GunshipMachineProjectile => Prefabs.Get("GunshipMachine");
        public GameObject GunshipMachineProjectile_Hit => Prefabs.Get("GunshipMachine_Impact");
        public GameObject DefaultProjectile => Prefabs.Get("DefaultProjectile");
        public GameObject DefaultProjectile_Hit => Prefabs.Get("DefaultProjectile_Impact");
        public GameObject GunshipMachineProjectile_FleshHit => Prefabs.Get("GunshipMachine_FleshImpact");
        public GameObject ChainGunProjectile => Prefabs.Get("ChopperMachine");
        public GameObject ChainGunProjectile_Hit => Prefabs.Get("ChainGunProjectile_Impact");
        public GameObject ChopperProjectile => Prefabs.Get("ChopperMachine");
        public GameObject ChopperProjectile_Hit => Prefabs.Get("ChopperMachine_Impact");
        public GameObject AttackChopperPrefab => Prefabs.Get("HunterChopper_P");
        public GameObject FriendlyAttackChopperPrefab => Prefabs.Get("LambdaHunterChopper_P");
        public GameObject Ka12Prefab => Prefabs.Get("Ka27_P");
        public GameObject HunterFlechetteProjectile => Prefabs.Get("FlechetteProjectile");
        public GameObject HunterFlechetteProjectile_Hit;
        public GameObject HunterPrefab => Prefabs.Get("Hunter_P");
        public GameObject MiniStriderPrefab => Prefabs.Get("MiniStrider_P");
        public GameObject DropshipPrefab => Prefabs.Get("Dropship_P");
        public GameObject OralDropshipPrefab => Prefabs.Get("OralShip_P");
        public GameObject DropshipContainerPrefab => Prefabs.Get("Cargo_P");
        public GameObject SMGPrefab => Prefabs.Get("SMG_P");
        public GameObject AR2Prefab => Prefabs.Get("AR2_P");
        public GameObject ShotgunPrefab => Prefabs.Get("Shotgun_P");
        public GameObject RevolverPrefab => Prefabs.Get("Revolver_P");
        public GameObject CrossbowPrefab => Prefabs.Get("Crossbow_P");
        public GameObject SniperRiflePrefab => Prefabs.Get("SniperRifle_P");
        public GameObject PortalGunPrefab => Prefabs.Get("PortalGun_P");
        public GameObject StriderBusterPrefab => Prefabs.Get("StriderBuster_P");
        public GameObject CombineBallPrefab => Prefabs.Get("Comball_P");
        public GameObject HopperMinePrefab => Prefabs.Get("CombineMine_P");
        public GameObject RotorWash;
        public GameObject ChopperBomb => Prefabs.Get("HelicopterBomb_P");
        public Texture2D BombOff;
        public Texture2D BombOn;
        public GameObject FloorTurretPrefab => Prefabs.Get("FloorTurret_P");
        public GameObject CeilingTurretPrefab => Prefabs.Get("CeilingTurret_P");
        public GameObject GroundTurretPrefab => Prefabs.Get("GroundTurret_P");
        public GameObject CombineCameraPrefab => Prefabs.Get("CombineCamera_P");
        public GameObject Door01Prefab => Prefabs.Get("Door_P");
        public GameObject gunshipBellyBoom;
        public GameObject StalkerPrefab => Prefabs.Get("Stalker_P");
        public GameObject CommentaryNodePrefab => Prefabs.Get("CommentaryNode_P");
        public Material highlightCommentary;
        public Material nonHighlightCommentary;
        public GameObject MissileDefensePrefab => Prefabs.Get("MissileDefense_P");
        public GameObject CrabSynthPrefab => Prefabs.Get("CrabSynth_P");
        public GameObject MortarSynthPrefab => Prefabs.Get("MortarSynth_P");
        public GameObject BigMamaPrefab => Prefabs.Get("BigMama_P");
        public GameObject DogPrefab => Prefabs.Get("Dog_P");
        public GameObject[] BalloonPrefabs;
        #region Ragdoll Counterparts

        public GameObject ScientistCounterpart => Prefabs.Get("ScientistRagdoll_P");
        public GameObject SlowHeadcrabCounterpart => Prefabs.Get("SlowHeadcrabRagdoll_P");
        public GameObject BarneyCalhounCounterpart => Prefabs.Get("BarneyCalhounRagdoll_P");
        public GameObject HassasinCounterpart => Prefabs.Get("HassasinRagdoll_P");
        public GameObject HeadcrabCounterpart => Prefabs.Get("HeadcrabRagdoll_P");
        public GameObject PoisonHeadcrabCounterpart => Prefabs.Get("PoisonHeadcrabRagdoll_P");
        public GameObject BabyHeadcrabCounterpart => Prefabs.Get("BabyHeadcrabRagdoll_P");
        public GameObject BullsquidCounterpart => Prefabs.Get("BullsquidRagdoll_P");
        public GameObject HoundeyeCounterpart => Prefabs.Get("HoundeyeRagdoll_P");
        public GameObject KBHoundeyeCounterpart => Prefabs.Get("KnockbackHoundeyeRagdoll_P");
        public GameObject AntlionCounterpart => Prefabs.Get("AntlionRagdoll_P");
        public GameObject AntlionGuardCounterpart => Prefabs.Get("AntlionGuardRagdoll_P");
        public GameObject HumanGruntCounterpart => Prefabs.Get("HumanGruntRagdoll_P");
        public GameObject StriderCounterpart => Prefabs.Get("StriderRagdoll_P");
        public GameObject HunterCounterpart => Prefabs.Get("HunterRagdoll_P");
        public GameObject PitdroneCounterpart => Prefabs.Get("PitdroneRagdoll_P");
        public GameObject ShockRoachCounterpart => Prefabs.Get("ShockRoachRagdoll_P");
        public GameObject VortigoreCounterpart => Prefabs.Get("VortigoreRagdoll_P");
        public GameObject BabyVortigoreCounterpart => Prefabs.Get("VortigoreBabyRagdoll_P");
        public GameObject ShockTrooperCounterpart => Prefabs.Get("ShockTrooperRagdoll_P");
        public GameObject GunShipCounterpart => Prefabs.Get("GunshipRagdoll_P");

        #endregion Ragdoll Counterparts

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
                // normal props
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

                // buttons (17 - 23)
                LoadAsset<GameObject>("Button01_P"),
                LoadAsset<GameObject>("Button02_P"),
                LoadAsset<GameObject>("Button03_P"),
                LoadAsset<GameObject>("Button04_P"),
                LoadAsset<GameObject>("Button05_P"),
                LoadAsset<GameObject>("Button06_P"),
                LoadAsset<GameObject>("Button07_P"),

                // snacks
                LoadAsset<GameObject>("Burger_P"),
                LoadAsset<GameObject>("Hotdog_P"),

                LoadAsset<GameObject>("Chair_Airboat"),
                LoadAsset<GameObject>("Chair_Arm"),
                LoadAsset<GameObject>("Chair_Buggy"),
                LoadAsset<GameObject>("Chair_Jalopy"),
                LoadAsset<GameObject>("Chair_Office"),
                LoadAsset<GameObject>("Chair_Office2"),
                LoadAsset<GameObject>("Chair_Plastic"),
                LoadAsset<GameObject>("Chair_Wood"),
            });
            Prefabs.Preload(
                "PhysGun_P",
                "GravGun_P",
                "Bomb_P",
                "HelicopterBomb_P",
                "CommentaryNode_P",
                "ToolGun_P",
                "RetroHeadcrab_P",
                "Houndeye_P",
                "Hoteye_P",
                "KnockbackHoundeye_P",
                "StarvedHoundeye_P",
                "RetroBullsquid_P",
                "RetroHoundeye_P",
                "Airboat_P",
                "ScoutCar_P",
                "RetroBarnacle_P",
                "Gunship_P",
                "PlasmaGunship_P",
                "ClassicStrider_P",
                "Strider_P",
                "Jalopy_P",
                "APC_P",
                "Gonarch_P",
                "MortarBoom_P",
                "Nihilanth_P",
                "Scientist_P",
                "CityScanner_P",
                "ShieldScanner_P",
                "AntlionWorker_P",
                "Barney_P",
                "BloodShot_P",
                "Turret_P",
                "MiniTurret_P",
                "Sentry_P",
                "Manta_P",
                "Boid_P",
                "RetroBoid_P",
                "RetroAflock_P",
                "XenTree_P",
                "Gargantua_P",
                "Crowbar_P",
                "RollerMine_P",
                "XenPlantLight_P",
                "XenSpore_P",
                "XenSporeSmall_P",
                "XenSporeMedium_P",
                "XenSporeCloud_P",
                "TauCannon_P",
                "AlienGrunt_P",
                "Hornet_P",
                "AlienController_P",
                "EnergyOrb_P",
                "EnergyHeadOrb_P",
                "HEVLongJump_P",
                "RetroZombie_P",
                "RetroApache_P",
                "RetroOsprey_P",
                "Ichthyosaur_P",
                "Leech_P",
                "Protozoan_P",
                "Chumtoad_P",
                "Tentacle_P",
                "Snark_P",
                "SnarkNest_P",
                "Bug_P",
                "Hair_P",
                "Battery_P",
                "HumanGrunt_P",
                "HGrunt_P",
                "Hassasin_P",
                "Grenade_P",
                "AR2Grenade_P",
                "PitDrone_P",
                "ShockRoach_P",
                "ClassicVortigore_P",
                "ClassicVortigoreBaby_P",
                "Voltigore_P",
                "VoltigoreBaby_P",
                "ShockTrooper_P",
                "Sprite_P",
                "Pitworm_P",
                "Geneworm_P",
                "Roach_P",
                "ControlSphere_P",
                "ExplosionEffect",
                "SmokeBoom_P",
                "SmokeTrail_P",
                "Smoking_P",
                "Archer_P",
                "ClassicApache_P",
                "Apache_P",
                "ApacheMissile_P",
                "Osprey_P",
                "DefaultProjectile",
                "DefaultProjectile_Impact",
                "GunshipMachine",
                "GunshipMachine_Impact",
                "GunshipMachine_FleshImpact",
                "FlechetteProjectile",
                "ChopperMachine",
                "ChainGunProjectile_Impact",
                "ChopperMachine",
                "ChopperMachine_Impact",
                "HunterChopper_P",
                "LambdaHunterChopper_P",
                "Ka27_P",
                "Hunter_P",
                "MiniStrider_P",
                "LambdaCache_P",
                "Portal_P",
                "Orange_Portal_P",
                "Dropship_P",
                "OralShip_P",
                "Cargo_P",
                "SMG_P",
                "Comball_P",
                "AR2_P",
                "Shotgun_P",
                "Revolver_P",
                "Crossbow_P",
                "SniperRifle_P",
                "PortalGun_P",
                "PortalGunBlue_P",
                "PortalGunOrange_P",
                "StriderBuster_P",
                "CombineMine_P",
                "FloorTurret_P",
                "CeilingTurret_P",
                "GroundTurret_P",
                "CombineCamera_P",
                "Door_P",
                "Stalker_P",
                "Thumper_P",
                "MissileDefense_P",
                "CrabSynth_P",
                "MortarSynth_P",
                "BigMama_P",
                "Dog_P",
                "ScientistRagdoll_P",
                "SlowHeadcrabRagdoll_P",
                "BarneyCalhounRagdoll_P",
                "HassasinRagdoll_P",
                "HeadcrabRagdoll_P",
                "PoisonHeadcrabRagdoll_P",
                "BabyHeadcrabRagdoll_P",
                "HoundeyeRagdoll_P",
                "KnockbackHoundeyeRagdoll_P",
                "BullsquidRagdoll_P",
                "AntlionRagdoll_P",
                "AntlionGuardRagdoll_P",
                "AntlionGrubRagdoll_P",
                "HumanGruntRagdoll_P",
                "StriderRagdoll_P",
                "HunterRagdoll_P",
                "PitdroneRagdoll_P",
                "ShockRoachRagdoll_P",
                "VortigoreRagdoll_P",
                "VortigoreBabyRagdoll_P",
                "ShockTrooperRagdoll_P",
                "GunshipRagdoll_P",
                "Teleporter_P",
                "TeleporterTeleported_P");
            highlightCommentary = LoadAsset<Material>("speech_info");
            nonHighlightCommentary = LoadAsset<Material>("speech_info_off");
            RotorWash = LoadAsset<GameObject>("RotorWash_P");
            BombOff = LoadAsset<Texture2D>("helicopter_bomb_off01");
            BombOn = LoadAsset<Texture2D>("helicopter_bomb01");
            HeadcrabPrefab = LoadAsset<GameObject>("Headcrab_P");
            HeadcrabSlowPrefab = LoadAsset<GameObject>("SlowHeadcrab_P");
            HeadcrabPoisionPrefab = LoadAsset<GameObject>("PoisonHeadcrab_P");
            HeadcrabBabyPrefab = LoadAsset<GameObject>("BabyHeadcrab_P");
            BullsquidPrefab = LoadAsset<GameObject>("Bullsquid_P");
            HawkTuahPrefab = LoadAsset<GameObject>("HawkTuah_P");                   // bullsquid spit. hands off, toolgun
            LavaPrefab = LoadAsset<GameObject>("RisingLava_P");
            petRockPrefab = LoadAsset<GameObject>("PetRock_P");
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
            BarnaclePrefab = LoadAsset<GameObject>("Barnacle_P");
            AntlionGrubPrefab = LoadAsset<GameObject>("AntlionGrub_P");
            mortarPrefab = LoadAsset<GameObject>("Mortar_P");                       // looks ass tbh
            energyBallPrefab = LoadAsset<GameObject>("EnergyBall_P");
            ManHackPrefab = LoadAsset<GameObject>("ManHack_P");
            AntlionPrefab = LoadAsset<GameObject>("Antlion_P");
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
            AntlionGuardianPrefab = LoadAsset<GameObject>("AntlionGuardian_P");
            BulletHoleBloodPrefab = bloodPrefab;
            aGruntPrefab = LoadAsset<Material>("agrunt_muzzleflash") != null ? LoadAsset<GameObject>("AGrunt_P") : null;
            controllerPrefab = LoadAsset<Material>("Controller Energy Sprite") != null ? LoadAsset<GameObject>("Controller_P") : null;
            ClassicPitdrone.spikeProjectilePrefab = LoadAsset<GameObject>("PitdroneHorn_P");
            ClassicVortigore.electricBallPrefab = LoadAsset<GameObject>("VortigoreProjectile_P");
            ClassicVortigore.electricBallExplosionPrefab = LoadAsset<GameObject>("VortigoreProjectileBoom_P");

            ClassicShockTrooper.sporeGrenadePrefab = LoadAsset<GameObject>("SporeGrenade_P");
            ClassicShockTrooper.sporeGrenadePrefabBoom = LoadAsset<GameObject>("SporeGrenadeBoom_P");
            ClassicShockTrooper.shockBeamPrefab = LoadAsset<GameObject>("ShockProjectile_P");
            ClassicShockTrooper.shockBeamPrefabBoom = LoadAsset<GameObject>("ShockProjectileBoom_P");
            GenewormbothEyesOpen = LoadAsset<Texture2D>("geneworm_eye1");
            GenewormbothEyesClosed = LoadAsset<Texture2D>("geneworm_eye4");
            GenewormleftEyeClosed = LoadAsset<Texture2D>("geneworm_lefteyeclosed");
            GenewormrightEyeClosed = LoadAsset<Texture2D>("geneworm_righteyeclosed");
            ClassicGeneworm.biotoxinProjectilePrefab = LoadAsset<GameObject>("BiotoxinProjectile_P");
            ClassicApache.RocketPrefab = ApacheRocketPrefab;
            Types.Objects.Vehicles.Apache.RocketPrefab = ApacheRocketPrefab;
            BalloonPrefabs = new GameObject[]
            {
                LoadAsset<GameObject>("Balloon_Classic_P"),
                LoadAsset<GameObject>("Balloon_Heart_P"),
                LoadAsset<GameObject>("Balloon_Star_P"),
                LoadAsset<GameObject>("Balloon_Dog_P"),
                LoadAsset<GameObject>("Balloon_GMan_P"),
                LoadAsset<GameObject>("Balloon_Mossman_P"),
            };

            BloodSystem.BloodPrefab = bloodPrefab;
            DecalSystem.bulletHolePrefab = BulletHolePrefab;
            DecalSystem.bulletHoleBloodPrefab = BulletHoleBloodPrefab;

            AssignGPhysObjects();
            CheckSpawnIconVersion();

            SnarkNest.explosionEffect = LoadAsset<ParticleSystem>("Snark GutSplash");
        }
    }
}