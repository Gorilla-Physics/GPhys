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

using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Blobulator;
using GPhys.Types.Objects;
using GPhys.Types.Objects.FlyingNPCs;
using GPhys.Types.Objects.Healers;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GPhys
{
    public partial class Plugin
    {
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

        public List<GPhysObject> allPrefabs { get; private set; } = new List<GPhysObject>();

        // 525 lines of one very wide method. turn on word wrap, or dont, theres no good option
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
                    gphysObj.ReloadIconFunc = onComplete => DownloadSpawnIcon(gphysObj, textureURL, onComplete);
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

            if (HL2Props.Has(HL2Props.HealthKit))
                allPrefabs.Add(CreateGPhysObject(
                    HL2Props.Model(HL2Props.HealthKit),
                    (pos, rot) => SpawnHealthKit(pos + new Vector3(0, 2, 2), rot),
                    new GPhysObject.Data { NickName = "Health Kit", ObjectType = "Props" },
                    (pos, rot) => SpawnHealthKit(pos + new Vector3(0, 2, 2), rot)));

            foreach (var ammo in AmmoPickup.Items)
            {
                var prefab = Prefabs.Get(ammo.Key);
                if (!prefab) continue;
                allPrefabs.Add(CreateGPhysObject(
                    prefab,
                    (pos, rot) => SpawnAmmo(ammo.Key, pos, rot),
                    new GPhysObject.Data { NickName = ammo.Value.Name, ObjectType = "Ammo" },
                    (pos, rot) => SpawnAmmo(ammo.Key, pos, rot)));
            }

            allPrefabs.Add(CreateGPhysObject(BluePortalPrefab, (pos, rot) => SpawnPortal(pos, rot), new GPhysObject.Data { NickName = "Portal", ObjectType = "Phys Objects" }, (pos, rot) => SpawnPortal(pos, rot), (pos) => SpawnPortal(pos, Quaternion.identity), "https://quantumleapstudios.org/gt_bundles/spawnable/Portal.png"));
            allPrefabs.Add(CreateGPhysObject(Door01Prefab, (pos, rot) => SpawnDoor(pos, rot), new GPhysObject.Data { NickName = "Door01", ObjectType = "Phys Objects" }, (pos, rot) => SpawnDoor(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Door.png"));
            allPrefabs.Add(CreateGPhysObject(ThumperPrefab, (pos, rot) => SpawnThumper(pos, rot), new GPhysObject.Data { NickName = "Thumper", ObjectType = "Phys Objects" }, (pos, rot) => SpawnThumper(pos, rot).gameObject, (pos) => TrySpawnThumper(pos, Quaternion.identity), "https://quantumleapstudios.org/gt_bundles/spawnable/Thumper.png"));
            // guns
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

            // creatures and friends
            allPrefabs.Add(CreateGPhysObject(HeadcrabPrefab, (pos, rot) => SpawnHeadcrab(pos, rot), new GPhysObject.Data { NickName = "Fast Headcrab", ObjectType = "Xen" }, (pos, rot) => SpawnHeadcrab(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Fast%20Headcrab.png"));
            allPrefabs.Add(CreateGPhysObject(HeadcrabSlowPrefab, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Normal), new GPhysObject.Data { NickName = "Headcrab", ObjectType = "Xen" }, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Normal).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Headcrab.png"));
            allPrefabs.Add(CreateGPhysObject(retroHeadcrabPrefab, (pos, rot) => SpawnRetroHeadcrab(pos, rot),
                new GPhysObject.Data { NickName = "Retro Headcrab", ObjectType = "Xen" },
                (pos, rot) => SpawnRetroHeadcrab(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Retro%20Headcrab.png"));
            allPrefabs.Add(CreateGPhysObject(HeadcrabPoisionPrefab, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Poison), new GPhysObject.Data { NickName = "Poison Headcrab", ObjectType = "Xen" }, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Poison).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Poison%20Headcrab.png"));
            allPrefabs.Add(CreateGPhysObject(HeadcrabBabyPrefab, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Baby), new GPhysObject.Data { NickName = "Baby Headcrab", ObjectType = "Xen" }, (pos, rot) => SpawnHeadcrab(pos, rot, HeadcrabType.Baby).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Baby%20Headcrab.png"));
            allPrefabs.Add(CreateGPhysObject(HoundeyePrefab, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Normal), new GPhysObject.Data { NickName = "Houndeye", ObjectType = "Xen" }, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Normal).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Houndeye.png"));
            allPrefabs.Add(CreateGPhysObject(HotDogHoundeyePrefab, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Suicidal), new GPhysObject.Data { NickName = "Hoteye", ObjectType = "Xen" }, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Suicidal).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Hoteye.png"));
            allPrefabs.Add(CreateGPhysObject(KnockbackHoundeyePrefab, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Knockback), new GPhysObject.Data { NickName = "Knockback Houndeye", ObjectType = "Xen" }, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Knockback).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Knockback%20Houndeye.png"));
            allPrefabs.Add(CreateGPhysObject(StarvedHoundeyePrefab, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Starved), new GPhysObject.Data { NickName = "Starved Houndeye", ObjectType = "Xen" }, (pos, rot) => SpawnHoundeye(pos, rot, HoundeyeType.Starved).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Starved%20Houndeye.png"));
            allPrefabs.Add(CreateGPhysObject(retroHoundeyePrefab, (pos, rot) => SpawnRetroHoundeye(pos, rot),
                new GPhysObject.Data { NickName = "Retro Houndeye", ObjectType = "Xen" },
                (pos, rot) => SpawnRetroHoundeye(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Retro%20Houndeye.png"));
            allPrefabs.Add(CreateGPhysObject(retroBullsquidPrefab, (pos, rot) => SpawnRetroBullsquid(pos, rot),
                new GPhysObject.Data { NickName = "Retro Bullsquid", ObjectType = "Xen" },
                (pos, rot) => SpawnRetroBullsquid(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Retro%20Bullsquid.png"));
            allPrefabs.Add(CreateGPhysObject(BullsquidPrefab, (pos, rot) => SpawnBullSquid(pos, rot), new GPhysObject.Data { NickName = "BullSquid", ObjectType = "Xen" }, (pos, rot) => SpawnBullSquid(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Bullsquid.png"));
            allPrefabs.Add(CreateGPhysObject(petRockPrefab, (pos, rot) => SpawnPetRock(pos, rot), new GPhysObject.Data { NickName = "PetRock", ObjectType = "Xen" }, (pos, rot) => SpawnPetRock(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Pet%20Rock.png"));
            if (retroBarnaclePrefab)
                allPrefabs.Add(CreateGPhysObject(retroBarnaclePrefab, (pos, rot) => SpawnRetroBarnacle(pos, rot),
                    new GPhysObject.Data { NickName = "Retro Barnacle", ObjectType = "Xen" },
                    (pos, rot) => SpawnRetroBarnacle(pos, rot)?.gameObject, pos =>
                    {
                        if (Physics.Raycast(pos, Vector3.up, out var ceiling, 30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                            SpawnRetroBarnacle(ceiling.point, Quaternion.identity);
                    }, "https://quantumleapstudios.org/gt_bundles/spawnable/Retro%20Barnacle.png"));
            allPrefabs.Add(CreateGPhysObject(BarnaclePrefab, (pos, rot) => SpawnBarnacle(pos, rot), new GPhysObject.Data { NickName = "Barnacle", ObjectType = "Xen" }, (pos, rot) => SpawnBarnacle(pos, rot)?.gameObject, (pos) => TrySpawnBarnacle(pos), "https://quantumleapstudios.org/gt_bundles/spawnable/Barnacle.png"));
            // allPrefabs.Add(CreateGPhysObject(SCP173Prefab, (pos, rot) => SpawnSCP173(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "SCP173", ObjectType = "Xen" }, (pos, rot) => SpawnSCP173(pos + new Vector3(0, 0, 3), rot)));
            // allPrefabs.Add(CreateGPhysObject(SCP096Prefab, (pos, rot) => SpawnSCP096(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "SCP096", ObjectType = "Xen" }, (pos, rot) => SpawnSCP096(pos + new Vector3(0, 0, 3), rot)));
            void AddCombineInfantry(string template, string nick, Func<Vector3, Quaternion, GNPC> spawn)
            {
                GameObject Spawn(Vector3 pos, Quaternion rot) => spawn(pos + Vector3.up * .5f, rot)?.gameObject;
                allPrefabs.Add(CreateGPhysObject(CitizenTemplate(template), (pos, rot) => Spawn(pos, rot),
                    new GPhysObject.Data { NickName = nick, ObjectType = "Combine" }, Spawn, null, SpawnIconUrl(nick)));
            }
            void AddMetrocop(string nick, Metropolice.WeaponType weapon) =>
                AddCombineInfantry(MetrocopTemplateName(weapon), nick, (pos, rot) => SpawnMetrocop(pos, rot, weapon));
            void AddSoldier(string nick, CombineSoldier.Variant variant) =>
                AddCombineInfantry(SoldierTemplateName(variant), nick, (pos, rot) => SpawnCombineSoldier(pos, rot, variant));

            AddMetrocop("Metrocop (Pistol)", Metropolice.WeaponType.Pistol);
            AddMetrocop("Metrocop (SMG)", Metropolice.WeaponType.Smg1);
            AddMetrocop("Metrocop (Stunstick)", Metropolice.WeaponType.Stunstick);
            AddSoldier("Combine Soldier (SMG)", CombineSoldier.Variant.StandardSoldier);
            AddSoldier("Combine Soldier (AR2)", CombineSoldier.Variant.Rifleman);
            AddSoldier("Combine Shotgunner", CombineSoldier.Variant.Shotgunner);
            AddSoldier("Prison Guard (SMG)", CombineSoldier.Variant.PrisonGuard);
            AddSoldier("Prison Guard (AR2)", CombineSoldier.Variant.PrisonRifleman);
            AddSoldier("Prison Shotgunner", CombineSoldier.Variant.PrisonShotgunner);
            AddSoldier("Combine Elite", CombineSoldier.Variant.Elite);
            AddCombineInfantry("CombineSniper_P", "Combine Sniper", (pos, rot) => SpawnCombineSniper(pos, rot));
            AddCombineInfantry("Advisor_P", "Combine Advisor", (pos, rot) => SpawnAdvisor(pos + Vector3.up * 4f, rot));

            void AddCanister(string template, string nick, HeadcrabType type, string iconUrl = null) =>
                allPrefabs.Add(CreateGPhysObject(CitizenTemplate(template), (pos, rot) => SpawnHeadcrabCanister(pos, type),
                    new GPhysObject.Data { NickName = nick, ObjectType = "Combine" }, (pos, rot) => SpawnHeadcrabCanister(pos, type), null, iconUrl));
            AddCanister("HeadcrabCanister_P", "Headcrab Canister", HeadcrabType.Normal, SpawnIconUrl("Headcrab Canister"));
            AddCanister("FastHeadcrabCanister_P", "Fast Headcrab Canister", HeadcrabType.Fast);
            AddCanister("PoisonHeadcrabCanister_P", "Poison Headcrab Canister", HeadcrabType.Poison);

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
            if (AntlionGrubPrefab)
                allPrefabs.Add(CreateGPhysObject(AntlionGrubPrefab, (pos, rot) => SpawnAntlionGrub(pos + new Vector3(0, 0, 2), rot), new GPhysObject.Data { NickName = "Antlion Grub", ObjectType = "Alien" }, (pos, rot) => SpawnAntlionGrub(pos + new Vector3(0, 0, 2), rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Antlion%20Grub.png"));
            allPrefabs.Add(CreateGPhysObject(AntlionGuardPrefab, (pos, rot) => SpawnAntlionGuard(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Antlion Guard", ObjectType = "Alien" }, (pos, rot) => SpawnAntlionGuard(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Antlion%20Guard.png"));
            if (AntlionGuardianPrefab)
                allPrefabs.Add(CreateGPhysObject(AntlionGuardianPrefab, (pos, rot) => SpawnAntlionGuardian(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Antlion Guardian", ObjectType = "Alien" }, (pos, rot) => SpawnAntlionGuardian(pos + new Vector3(0, 2, 0), rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Antlion%20Guardian.png"));
            allPrefabs.Add(CreateGPhysObject(TurretPrefab, (pos, rot) => SpawnTurret(pos, rot), new GPhysObject.Data { NickName = "Turret", ObjectType = "HECU" }, (pos, rot) => SpawnTurret(pos, rot).gameObject, (pos) => TrySpawnTurret(pos), "https://quantumleapstudios.org/gt_bundles/spawnable/Turret.png"));
            allPrefabs.Add(CreateGPhysObject(MiniTurretPrefab, (pos, rot) => SpawnMiniTurret(pos, rot), new GPhysObject.Data { NickName = "Mini Turret", ObjectType = "HECU" }, (pos, rot) => SpawnMiniTurret(pos, rot).gameObject, pos => TrySpawnTurret(pos, Turret.TurretKind.Mini), "https://quantumleapstudios.org/gt_bundles/spawnable/Mini%20Turret.png"));
            allPrefabs.Add(CreateGPhysObject(SentryPrefab, (pos, rot) => SpawnSentry(pos, rot), new GPhysObject.Data { NickName = "Sentry", ObjectType = "HECU" }, (pos, rot) => SpawnSentry(pos, rot).gameObject, textureURL: "https://quantumleapstudios.org/gt_bundles/spawnable/Sentry.png"));
            allPrefabs.Add(CreateGPhysObject(MantaPrefab, (pos, rot) => SpawnManta(pos + new Vector3(0, 10, 0), rot), new GPhysObject.Data { NickName = "Manta", ObjectType = "Xen" }, (pos, rot) => SpawnManta(pos + new Vector3(0, 10, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Manta.png"));
            allPrefabs.Add(CreateGPhysObject(XenTreePrefab, (pos, rot) => SpawnXenTree(pos, rot), new GPhysObject.Data { NickName = "Xen Tree", ObjectType = "Xen" }, (pos, rot) => SpawnXenTree(pos, rot).gameObject, (pos) => TrySpawnXenTree(pos), "https://quantumleapstudios.org/gt_bundles/spawnable/Xen%20Tree.png"));
            allPrefabs.Add(CreateGPhysObject(GargauntuaPrefab, (pos, rot) => SpawnGargauntua(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "Gargantua", ObjectType = "Xen" }, (pos, rot) => SpawnGargauntua(pos + new Vector3(0, 0, 3), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Gargantua.png"));
            allPrefabs.Add(CreateGPhysObject(RollerMinePrefab, (pos, rot) => SpawnRollerMine(pos, rot), new GPhysObject.Data { NickName = "RollerMine", ObjectType = "Combine" }, (pos, rot) => SpawnRollerMine(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Rollermine.png"));
            allPrefabs.Add(CreateGPhysObject(RollerMinePrefab, (pos, rot) => SpawnBuriedRollerMine(pos, rot), new GPhysObject.Data { NickName = "RollerMine (Buried)", ObjectType = "Combine" }, (pos, rot) => SpawnBuriedRollerMine(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Rollermine.png"));
            allPrefabs.Add(CreateGPhysObject(RollerMinePrefab, (pos, rot) => SpawnHackedRollerMine(pos, rot), new GPhysObject.Data { NickName = "RollerMine (Hacked)", ObjectType = "Combine" }, (pos, rot) => SpawnHackedRollerMine(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Rollermine.png"));
            allPrefabs.Add(CreateGPhysObject(XenSporePrefab, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Large), new GPhysObject.Data { NickName = "Xen Spore (Large)", ObjectType = "Xen" }, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Large).gameObject, (pos) => TrySpawnXenSpore(pos, XenSpore.SporeSize.Large), "https://quantumleapstudios.org/gt_bundles/spawnable/Spores.png"));
            allPrefabs.Add(CreateGPhysObject(XenSporeMediumPrefab, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Medium), new GPhysObject.Data { NickName = "Xen Spore (Medium)", ObjectType = "Xen" }, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Medium).gameObject, (pos) => TrySpawnXenSpore(pos, XenSpore.SporeSize.Medium), "https://quantumleapstudios.org/gt_bundles/spawnable/Spores.png"));
            allPrefabs.Add(CreateGPhysObject(XenSporeSmallPrefab, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Small), new GPhysObject.Data { NickName = "Xen Spore (Small)", ObjectType = "Xen" }, (pos, rot) => SpawnXenSpore(pos, rot, XenSpore.SporeSize.Small).gameObject, (pos) => TrySpawnXenSpore(pos, XenSpore.SporeSize.Small), "https://quantumleapstudios.org/gt_bundles/spawnable/Spores.png"));
            var retroSlave = LoadAsset<GameObject>("RetroASlave_P");
            if (retroSlave)
                allPrefabs.Add(CreateGPhysObject(retroSlave, (pos, rot) => SpawnRetroISlave(pos, rot),
                    new GPhysObject.Data { NickName = "Retro Vortigaunt", ObjectType = "Xen" },
                    (pos, rot) => SpawnRetroISlave(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Retro%20Vortigaunt.png"));
            allPrefabs.Add(CreateGPhysObject(VortigauntTemplate, (pos, rot) => SpawnVortigaunt(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Vortigaunt", ObjectType = "Xen" }, (pos, rot) => SpawnVortigaunt(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Vortigaunt.png"));
            Vector3 gruntSpawnOffset = aGruntPrefab != null ? Vector3.zero : Vector3.up * 2f;
            allPrefabs.Add(CreateGPhysObject(aGruntPrefab != null ? aGruntPrefab : AlienGruntPrefab, (pos, rot) => SpawnAlienGrunt(pos + gruntSpawnOffset, rot), new GPhysObject.Data { NickName = "Alien Grunt", ObjectType = "Xen" }, (pos, rot) => SpawnAlienGrunt(pos + gruntSpawnOffset, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Alien%20Grunt.png"));
            allPrefabs.Add(CreateGPhysObject(HornetPrefab, (pos, rot) => SpawnHornet(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Hornet", ObjectType = "Xen" }, (pos, rot) => SpawnHornet(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Hornet.png"));
            allPrefabs.Add(CreateGPhysObject(controllerPrefab != null ? controllerPrefab : AlienControllerprefab, (pos, rot) => SpawnAlienController(pos + Vector3.up * 2f, rot), new GPhysObject.Data { NickName = "Alien Controller", ObjectType = "Xen" }, (pos, rot) => SpawnAlienController(pos + Vector3.up * 2f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Alien%20Controller.png"));
            if (retroOspreyPrefab)
                allPrefabs.Add(CreateGPhysObject(retroOspreyPrefab, (pos, rot) => SpawnRetroOsprey(pos + Vector3.up * 5f, rot),
                    new GPhysObject.Data { NickName = "Retro Osprey", ObjectType = "HECU" },
                    (pos, rot) => SpawnRetroOsprey(pos + Vector3.up * 5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Retro%20Osprey.png"));
            if (retroApachePrefab)
                allPrefabs.Add(CreateGPhysObject(retroApachePrefab, (pos, rot) => SpawnRetroApache(pos + Vector3.up * 5f, rot),
                    new GPhysObject.Data { NickName = "Retro Apache", ObjectType = "HECU" },
                    (pos, rot) => SpawnRetroApache(pos + Vector3.up * 5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Retro%20Apache.png"));
            allPrefabs.Add(CreateGPhysObject(CitizenTemplate("Zombie_P"), (pos, rot) => SpawnZombie(pos, rot),
                new GPhysObject.Data { NickName = "Zombie", ObjectType = "Xen" },
                (pos, rot) => SpawnZombie(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Zombie.png"));
            allPrefabs.Add(CreateGPhysObject(CitizenTemplate("ZombieTorso_P"), (pos, rot) => SpawnZombie(pos, rot, true),
                new GPhysObject.Data { NickName = "Zombie Torso", ObjectType = "Xen" },
                (pos, rot) => SpawnZombie(pos, rot, true)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Zombie%20Torso.png"));
            allPrefabs.Add(CreateGPhysObject(CitizenTemplate("PoisonZombie_P"), (pos, rot) => SpawnPoisonZombie(pos, rot),
                new GPhysObject.Data { NickName = "Poison Zombie", ObjectType = "Xen" },
                (pos, rot) => SpawnPoisonZombie(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Poison%20Zombie.png"));
            allPrefabs.Add(CreateGPhysObject(CitizenTemplate("FastZombie_P"), (pos, rot) => SpawnFastZombie(pos, rot),
                new GPhysObject.Data { NickName = "Fast Zombie", ObjectType = "Xen" },
                (pos, rot) => SpawnFastZombie(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Fast%20Zombie.png"));
            allPrefabs.Add(CreateGPhysObject(CitizenTemplate("FastZombieTorso_P"), (pos, rot) => SpawnFastZombie(pos, rot, true),
                new GPhysObject.Data { NickName = "Fast Zombie Torso", ObjectType = "Xen" },
                (pos, rot) => SpawnFastZombie(pos, rot, true)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Fast%20Zombie%20Torso.png"));
            allPrefabs.Add(CreateGPhysObject(CitizenTemplate("Zombine_P"), (pos, rot) => SpawnZombine(pos, rot),
                new GPhysObject.Data { NickName = "Zombine", ObjectType = "Xen" },
                (pos, rot) => SpawnZombine(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Zombine.png"));
            if (retroZombiePrefab)
                allPrefabs.Add(CreateGPhysObject(retroZombiePrefab, (pos, rot) => SpawnRetroZombie(pos, rot),
                    new GPhysObject.Data { NickName = "Retro Zombie", ObjectType = "Xen" },
                    (pos, rot) => SpawnRetroZombie(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Retro%20Zombie.png"));
            allPrefabs.Add(CreateGPhysObject(IchthyosaurPrefab, (pos, rot) => SpawnIchthyosaur(pos + new Vector3(0, 5, 0), rot), new GPhysObject.Data { NickName = "Ichthyosaur", ObjectType = "Xen" }, (pos, rot) => SpawnIchthyosaur(pos + new Vector3(0, 5, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Ichy.png"));
            allPrefabs.Add(CreateGPhysObject(LeechPrefab, (pos, rot) => SpawnLeech(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Leech", ObjectType = "Xen" }, (pos, rot) => SpawnLeech(pos + new Vector3(0, 2, 0), rot).gameObject));
            allPrefabs.Add(CreateGPhysObject(TentaclePrefab, (pos, rot) => SpawnTentacle(pos, rot), new GPhysObject.Data { NickName = "Tentacle", ObjectType = "Xen" }, (pos, rot) => SpawnTentacle(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Tentacle.png"));
            allPrefabs.Add(CreateGPhysObject(Ep3BlobTemplate, (pos, rot) => SpawnEp3Blob(pos, rot), new GPhysObject.Data { NickName = "Blob (Episode 3)", ObjectType = "Alien" }, (pos, rot) => SpawnEp3Blob(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Blob%20(Episode%203).png"));
            allPrefabs.Add(CreateGPhysObject(GelSprayerTemplate, (pos, rot) => SpawnGelSprayer(pos, rot, PaintPowerType.Bounce), new GPhysObject.Data { NickName = "Bounce Gel Sprayer", ObjectType = "Phys Objects" }, (pos, rot) => SpawnGelSprayer(pos, rot, PaintPowerType.Bounce), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Bounce%20Gel%20Sprayer.png"));
            allPrefabs.Add(CreateGPhysObject(GelSprayerTemplate, (pos, rot) => SpawnGelSprayer(pos, rot, PaintPowerType.Speed), new GPhysObject.Data { NickName = "Speed Gel Sprayer", ObjectType = "Phys Objects" }, (pos, rot) => SpawnGelSprayer(pos, rot, PaintPowerType.Speed), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Speed%20Gel%20Sprayer.png"));
            allPrefabs.Add(CreateGPhysObject(GelSprayerTemplate, (pos, rot) => SpawnGelSprayer(pos, rot, PaintPowerType.Portal), new GPhysObject.Data { NickName = "Portal Gel Sprayer", ObjectType = "Phys Objects" }, (pos, rot) => SpawnGelSprayer(pos, rot, PaintPowerType.Portal), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Portal%20Gel%20Sprayer.png"));
            allPrefabs.Add(CreateGPhysObject(GelSprayerTemplate, (pos, rot) => SpawnGelEraser(pos, rot), new GPhysObject.Data { NickName = "Gel Eraser", ObjectType = "Phys Objects" }, (pos, rot) => SpawnGelEraser(pos, rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Gel%20Eraser.png"));
            allPrefabs.Add(CreateGPhysObject(SnarkPrefab, (pos, rot) => SpawnSnark(pos + new Vector3(0, 2, 0), rot, null), new GPhysObject.Data { NickName = "Snark", ObjectType = "Xen" }, (pos, rot) => SpawnSnark(pos + new Vector3(0, 2, 0), rot, null).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Snark.png"));
            allPrefabs.Add(CreateGPhysObject(SnarkNestPrefab, (pos, rot) => SpawnSnarkNest(pos + new Vector3(0, 0, 3), rot), new GPhysObject.Data { NickName = "Snark Nest", ObjectType = "Xen" }, (pos, rot) => SpawnSnarkNest(pos + new Vector3(0, 0, 3), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Snark%20Nest.png"));
            allPrefabs.Add(CreateGPhysObject(hassasinPrefab, (pos, rot) => SpawnHassasin(pos, rot),
                new GPhysObject.Data { NickName = "Assassin", ObjectType = "Black Ops" },
                (pos, rot) => SpawnHassasin(pos, rot)?.gameObject, textureURL: "https://quantumleapstudios.org/gt_bundles/spawnable/Assasin.png"));
            allPrefabs.Add(CreateGPhysObject(hGruntPrefab != null ? hGruntPrefab : humanGruntPrefab,
                (pos, rot) => SpawnHumanGrunt(pos, rot),
                new GPhysObject.Data { NickName = "Human Grunt", ObjectType = "HECU" },
                (pos, rot) => SpawnHumanGrunt(pos, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Human%20Grunt.png"));
            allPrefabs.Add(CreateGPhysObject(PitdronePrefab, (pos, rot) => SpawnPitdrone(pos, rot), new GPhysObject.Data { NickName = "Pitdrone", ObjectType = "Race-X" }, (pos, rot) => SpawnPitdrone(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Pit%20Drone.png"));
            allPrefabs.Add(CreateGPhysObject(ShockRoachPrefab, (pos, rot) => SpawnShockRoach(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Shock Roach", ObjectType = "Race-X" }, (pos, rot) => SpawnShockRoach(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Shock%20Roach.png"));
            allPrefabs.Add(CreateGPhysObject(VoltigorePrefab, (pos, rot) => SpawnVoltigore(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Voltigore", ObjectType = "Race-X" }, (pos, rot) => SpawnVoltigore(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Voltigore.png"));
            allPrefabs.Add(CreateGPhysObject(BabyVoltigorePrefab, (pos, rot) => SpawnBabyVoltigore(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Voltigore (Baby)", ObjectType = "Race-X" }, (pos, rot) => SpawnBabyVoltigore(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Baby%20Voltigore.png"));
            allPrefabs.Add(CreateGPhysObject(ShockTrooperPrefab, (pos, rot) => SpawnShockTrooper(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Shock Trooper", ObjectType = "Race-X" }, (pos, rot) => SpawnShockTrooper(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Shock%20Trooper.png"));
            allPrefabs.Add(CreateGPhysObject(PitwormPrefab, (pos, rot) => SpawnPitworm(pos, rot), new GPhysObject.Data { NickName = "Pitworm", ObjectType = "Race-X" }, (pos, rot) => SpawnPitworm(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Pitworm.png"));
            allPrefabs.Add(CreateGPhysObject(GenewormPrefab, (pos, rot) => SpawnGeneworm(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Geneworm", ObjectType = "Race-X" }, (pos, rot) => SpawnGeneworm(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Geneworm.png"));
            allPrefabs.Add(CreateGPhysObject(ArcherPrefab, (pos, rot) => SpawnArcher(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Archer", ObjectType = "Xen" }, (pos, rot) => SpawnArcher(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Archer.png"));
            // allPrefabs.Add(CreateGPhysObject(ApacheClassicPrefab, (pos, rot) => SpawnApache(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Apache", ObjectType = "Combine" }, (pos, rot) => SpawnApache(pos + new Vector3(0, 12, 0), rot).gameObject));
            //allPrefabs.Add(CreateGPhysObject(OspreyPrefab, (pos, rot) => SpawnOsprey(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Osprey", ObjectType = "Combine" }, (pos, rot) => SpawnOsprey(pos + new Vector3(0, 12, 0), rot).gameObject));
            allPrefabs.Add(CreateGPhysObject(AttackChopperPrefab, (pos, rot) => SpawnHunterChopper(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Hunter Chopper", ObjectType = "Combine" }, (pos, rot) => SpawnHunterChopper(pos + new Vector3(0, 12, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Hunter%20Chopper.png"));
            allPrefabs.Add(CreateGPhysObject(HunterPrefab, (pos, rot) => SpawnHunter(pos + new Vector3(0, 5, 0), rot), new GPhysObject.Data { NickName = "Hunter", ObjectType = "Combine" }, (pos, rot) => SpawnHunter(pos + new Vector3(0, 5, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Hunter.png"));
            allPrefabs.Add(CreateGPhysObject(MiniStriderPrefab, (pos, rot) => SpawnMiniStrider(pos + new Vector3(0, 5, 0), rot), new GPhysObject.Data { NickName = "Mini Strider", ObjectType = "Combine" }, (pos, rot) => SpawnMiniStrider(pos + new Vector3(0, 5, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Ministrider.png"));
            allPrefabs.Add(CreateGPhysObject(DropshipPrefab, (pos, rot) => SpawnDropship(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Dropship", ObjectType = "Combine" }, (pos, rot) => SpawnDropship(pos + new Vector3(0, 12, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Dropship.png"));
            allPrefabs.Add(CreateGPhysObject(OralDropshipPrefab, (pos, rot) => SpawnOralship(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Oral Dropship", ObjectType = "Combine" }, (pos, rot) => SpawnOralship(pos + new Vector3(0, 12, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Oral%20Dropship.png"));
            allPrefabs.Add(CreateGPhysObject(StalkerPrefab, (pos, rot) => SpawnStalker(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Stalker", ObjectType = "Combine" }, (pos, rot) => SpawnStalker(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Stalker.png"));
            allPrefabs.Add(CreateGPhysObject(Ka12Prefab, (pos, rot) => SpawnKa_12(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Ka-27", ObjectType = "Combine" }, (pos, rot) => SpawnKa_12(pos + new Vector3(0, 12, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Ka-27.png"));
            allPrefabs.Add(CreateGPhysObject(HopperMinePrefab, (pos, rot) => SpawnHopperMine(pos, rot), new GPhysObject.Data { NickName = "Hopper Mine", ObjectType = "Combine" }, (pos, rot) => SpawnHopperMine(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Hoppermine.png"));
            allPrefabs.Add(CreateGPhysObject(FloorTurretPrefab, (pos, rot) => SpawnFloorTurret(pos, rot), new GPhysObject.Data { NickName = "Combine Turret", ObjectType = "Combine" }, (pos, rot) => SpawnFloorTurret(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Combine%20Floor%20Turret.png"));
            allPrefabs.Add(CreateGPhysObject(CeilingTurretPrefab, (pos, rot) => SpawnCeilingTurret(pos, rot), new GPhysObject.Data { NickName = "Ceiling Turret", ObjectType = "Combine" }, (pos, rot) => SpawnCeilingTurret(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Ceiling%20Turret.png"));
            allPrefabs.Add(CreateGPhysObject(GroundTurretPrefab, (pos, rot) => SpawnGroundTurret(pos, rot), new GPhysObject.Data { NickName = "Ground Turret", ObjectType = "Combine" }, (pos, rot) => SpawnGroundTurret(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Ground%20Turret.png"));
            allPrefabs.Add(CreateGPhysObject(CombineCameraPrefab, (pos, rot) => SpawnCombineCamera(pos, rot), new GPhysObject.Data { NickName = "Combine Camera", ObjectType = "Combine" }, (pos, rot) => SpawnCombineCamera(pos, rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Combine%20Camera.png"));
            allPrefabs.Add(CreateGPhysObject(MissileDefensePrefab, (pos, rot) => SpawnMissileDefense(pos, rot), new GPhysObject.Data { NickName = "Missile Defense", ObjectType = "Combine" }, (pos, rot) => SpawnMissileDefense(pos, rot).gameObject, (p) => TrySpawnMissileDefense(p, Quaternion.identity), "https://quantumleapstudios.org/gt_bundles/spawnable/Missile%20Defense.png"));
            allPrefabs.Add(CreateGPhysObject(CrabSynthPrefab, (pos, rot) => SpawnCrabSynth(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Crab Synth", ObjectType = "Combine" }, (pos, rot) => SpawnCrabSynth(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Crab%20Synth.png"));
            allPrefabs.Add(CreateGPhysObject(BigMamaPrefab, (pos, rot) => SpawnBigMama(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Big Mama", ObjectType = "Xen" }, (pos, rot) => SpawnBigMama(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Big%20Mama.png"));
            allPrefabs.Add(CreateGPhysObject(MortarSynthPrefab, (pos, rot) => SpawnMortarSynth(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Mortar Synth", ObjectType = "Combine" }, (pos, rot) => SpawnMortarSynth(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Mortar%20Synth.png"));            // vroom

            allPrefabs.Add(CreateGPhysObject(AirboatPrefab, (pos, rot) => SpawnAirboat(pos, rot), new GPhysObject.Data { NickName = "Airboat", ObjectType = "Vehicles" }, (pos, rot) => SpawnAirboat(pos, rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Airboat.png"));
            allPrefabs.Add(CreateGPhysObject(ScoutCarPrefab, (pos, rot) => SpawnScoutCar(pos, rot), new GPhysObject.Data { NickName = "ScoutCar", ObjectType = "Vehicles" }, (pos, rot) => SpawnScoutCar(pos, rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Scout%20Car.png"));
            allPrefabs.Add(CreateGPhysObject(JalopyPrefab, (pos, rot) => SpawnJalopy(pos, rot), new GPhysObject.Data { NickName = "Jalopy", ObjectType = "Vehicles" }, (pos, rot) => SpawnJalopy(pos, rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Jalopy.png"));
            allPrefabs.Add(CreateGPhysObject(APCPrefab, (pos, rot) => SpawnAPC(pos, rot), new GPhysObject.Data { NickName = "APC", ObjectType = "Vehicles" }, (pos, rot) => SpawnAPC(pos, rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/APC.png"));
            allPrefabs.Add(CreateGPhysObject(ApachePrefab, (pos, rot) => SpawnApache(pos + new Vector3(0, 12, 0), rot), new GPhysObject.Data { NickName = "Apache", ObjectType = "Vehicles" }, (pos, rot) => SpawnApache(pos + new Vector3(0, 12, 0), rot), null, "https://quantumleapstudios.org/gt_bundles/spawnable/Apache.png"));

            // buddies
            allPrefabs.Add(CreateGPhysObject(ScientistPrefab, (pos, rot) => SpawnScientist(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Scientist", ObjectType = "Allies" }, (pos, rot) => SpawnScientist(pos + new Vector3(0, 2, 0), rot).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Scientist.png"));
            void AddCitizen(string template, string nick, Func<Vector3, Quaternion, Citizen> spawn, string iconUrl = null)
            {
                var entry = CreateGPhysObject(CitizenTemplate(template), (pos, rot) => spawn(pos + Vector3.up * .5f, rot),
                    new GPhysObject.Data { NickName = nick, ObjectType = "Allies" }, (pos, rot) => spawn(pos + Vector3.up * .5f, rot)?.gameObject, null, iconUrl);
                entry.Icon = Types.Studio.StudioAssets.Texture("CitizenIcon_" + nick);
                allPrefabs.Add(entry);
            }
            AddCitizen("Citizen_P", "Citizen", SpawnDowntrodden, SpawnIconUrl("Citizen"));
            AddCitizen("CitizenRebel_P", "Rebel", SpawnRebel, SpawnIconUrl("Rebel"));
            AddCitizen("CitizenMedic_P", "Medic", SpawnMedic, SpawnIconUrl("Medic"));
            AddCitizen("CitizenRefugee_P", "Refugee", SpawnRefugee);
            allPrefabs.Add(CreateGPhysObject(BarneyCalhounTemplate(), (pos, rot) => SpawnBarneyCalhounNpc(pos + Vector3.up * .5f, rot),
                new GPhysObject.Data { NickName = "Barney Calhoun", ObjectType = "Allies" },
                (pos, rot) => SpawnBarneyCalhounNpc(pos + Vector3.up * .5f, rot)?.gameObject, null,
                "https://quantumleapstudios.org/gt_bundles/spawnable/Barney%20Calhoun.png"));
            allPrefabs.Add(CreateGPhysObject(BarneyCalhounPrefab, (pos, rot) => SpawnBarney(pos + new Vector3(0, 2, 0), rot), new GPhysObject.Data { NickName = "Barney", ObjectType = "Allies" }, (pos, rot) => SpawnBarney(pos + new Vector3(0, 2, 0), rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Barney%20Calhoun.png"));
            allPrefabs.Add(CreateGPhysObject(AlyxVanceTemplate(), (pos, rot) => SpawnAlyxVanceNpc(pos + Vector3.up * .5f, rot),
                new GPhysObject.Data { NickName = "Alyx Vance", ObjectType = "Allies" },
                (pos, rot) => SpawnAlyxVanceNpc(pos + Vector3.up * .5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Alyx%20Vance.png"));
            allPrefabs.Add(CreateGPhysObject(EliVanceTemplate(), (pos, rot) => SpawnEliVanceNpc(pos + Vector3.up * .5f, rot),
                new GPhysObject.Data { NickName = "Eli Vance", ObjectType = "Allies" },
                (pos, rot) => SpawnEliVanceNpc(pos + Vector3.up * .5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Eli%20Vance.png"));
            allPrefabs.Add(CreateGPhysObject(IsaacKleinerTemplate(), (pos, rot) => SpawnIsaacKleinerNpc(pos + Vector3.up * .5f, rot),
                new GPhysObject.Data { NickName = "Isaac Kleiner", ObjectType = "Allies" },
                (pos, rot) => SpawnIsaacKleinerNpc(pos + Vector3.up * .5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Isaac%20Kleiner.png"));
            allPrefabs.Add(CreateGPhysObject(JudithMossmanTemplate(), (pos, rot) => SpawnJudithMossmanNpc(pos + Vector3.up * .5f, rot),
                new GPhysObject.Data { NickName = "Judith Mossman", ObjectType = "Allies" },
                (pos, rot) => SpawnJudithMossmanNpc(pos + Vector3.up * .5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Judith%20Mossman.png"));
            allPrefabs.Add(CreateGPhysObject(WallaceBreenTemplate(), (pos, rot) => SpawnWallaceBreenNpc(pos + Vector3.up * .5f, rot),
                new GPhysObject.Data { NickName = "Wallace Breen", ObjectType = "Allies" },
                (pos, rot) => SpawnWallaceBreenNpc(pos + Vector3.up * .5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Wallace%20Breen.png"));
            allPrefabs.Add(CreateGPhysObject(GManTemplate(), (pos, rot) => SpawnGManNpc(pos + Vector3.up * .5f, rot),
                new GPhysObject.Data { NickName = "G-Man", ObjectType = "Allies" },
                (pos, rot) => SpawnGManNpc(pos + Vector3.up * .5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/G-Man.png"));
            allPrefabs.Add(CreateGPhysObject(ArneMagnussonTemplate(), (pos, rot) => SpawnArneMagnussonNpc(pos + Vector3.up * .5f, rot),
                new GPhysObject.Data { NickName = "Arne Magnusson", ObjectType = "Allies" },
                (pos, rot) => SpawnArneMagnussonNpc(pos + Vector3.up * .5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Arne%20Magnusson.png"));
            allPrefabs.Add(CreateGPhysObject(OdessaCubbageTemplate(), (pos, rot) => SpawnOdessaCubbageNpc(pos + Vector3.up * .5f, rot),
                new GPhysObject.Data { NickName = "Odessa Cubbage", ObjectType = "Allies" },
                (pos, rot) => SpawnOdessaCubbageNpc(pos + Vector3.up * .5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Odessa%20Cubbage.png"));
            allPrefabs.Add(CreateGPhysObject(MonkTemplate(), (pos, rot) => SpawnMonkNpc(pos + Vector3.up * .5f, rot),
                new GPhysObject.Data { NickName = "Father Grigori", ObjectType = "Allies" },
                (pos, rot) => SpawnMonkNpc(pos + Vector3.up * .5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Father%20Grigori.png"));
            allPrefabs.Add(CreateGPhysObject(CrowTemplate(), (pos, rot) => SpawnCrowNpc(pos + Vector3.up * .5f, rot),
                new GPhysObject.Data { NickName = "Crow", ObjectType = "Allies" },
                (pos, rot) => SpawnCrowNpc(pos + Vector3.up * .5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Crow.png"));
            allPrefabs.Add(CreateGPhysObject(PigeonTemplate(), (pos, rot) => SpawnPigeonNpc(pos + Vector3.up * .5f, rot),
                new GPhysObject.Data { NickName = "Pigeon", ObjectType = "Allies" },
                (pos, rot) => SpawnPigeonNpc(pos + Vector3.up * .5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Pigeon.png"));
            allPrefabs.Add(CreateGPhysObject(SeagullTemplate(), (pos, rot) => SpawnSeagullNpc(pos + Vector3.up * .5f, rot),
                new GPhysObject.Data { NickName = "Seagull", ObjectType = "Allies" },
                (pos, rot) => SpawnSeagullNpc(pos + Vector3.up * .5f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Seagull.png"));
            allPrefabs.Add(CreateGPhysObject(MantaPrefab, (pos, rot) => SpawnManta(pos + new Vector3(0, 10, 0), rot, true), new GPhysObject.Data { NickName = "Manta (Passive)", ObjectType = "Allies" }, (pos, rot) => SpawnManta(pos + new Vector3(0, 10, 0), rot, true).gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Friendly%20Manta.png"));
            if (retroBoidPrefab)
                allPrefabs.Add(CreateGPhysObject(retroBoidPrefab, (pos, rot) => SpawnRetroBoid(pos + Vector3.up * 2f, rot),
                    new GPhysObject.Data { NickName = "Retro Boid", ObjectType = "Allies" },
                    (pos, rot) => SpawnRetroBoid(pos + Vector3.up * 2f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Retro%20Boid.png"));
            if (retroAFlockPrefab)
                allPrefabs.Add(CreateGPhysObject(retroAFlockPrefab, (pos, rot) => SpawnRetroAFlock(pos + Vector3.up * 2f, rot),
                    new GPhysObject.Data { NickName = "Retro AFlock", ObjectType = "Allies" },
                    (pos, rot) => SpawnRetroAFlock(pos + Vector3.up * 2f, rot)?.gameObject, null, "https://quantumleapstudios.org/gt_bundles/spawnable/Retro%20AFlock.png"));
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
            // nextbots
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
                    try { files = System.IO.Directory.GetFiles(botDir); } catch (Exception e) { Log.Error($"[Nextbot] Failed to get files in directory '{botDir}': {e}"); continue; }
                    if (files == null || files.Length == 0)
                    {
                        Log.Error($"[Nextbot] No files found in directory '{botDir}'.");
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
                        Log.Error($"[Nextbot] Missing required files for bot '{botName}' in '{botDir}': texture={texturePath}, loop={loopPath}, kill={killPath}");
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
                                Log.Error($"[Nextbot] Failed to read texture bytes for '{texturePath}' (bot '{botName}').");
                                continue;
                            }
                            tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                            tex.name = botName + "_texture";
                            if (!tex.LoadImage(texBytes))
                            {
                                Log.Error($"[Nextbot] Texture.LoadImage failed for '{texturePath}' (bot '{botName}').");
                                tex = null;
                            }
                        }
                        catch (Exception e) { Log.Error($"[Nextbot] Exception loading texture '{texturePath}' for bot '{botName}': {e}"); tex = null; System.Threading.Thread.Sleep(100); }
                    }
                    if (tex == null)
                    {
                        Log.Error($"[Nextbot] Could not load texture for bot '{botName}'.");
                        continue;
                    }
                    AudioClip loopClip = LoadAudio(loopPath, botName, "loop");
                    AudioClip killClip = LoadAudio(killPath, botName, "kill");
                    if (loopClip == null || killClip == null)
                    {
                        Log.Error(
                            $"[Nextbot] Failed to load audio for bot '{botName}'. " +
                            $"loop='{loopPath}', kill='{killPath}'"
                        );
                        continue;
                    }

                    GameObject prefab = null;
                    for (int attempt = 0; attempt < 3 && prefab == null; attempt++)
                    {
                        try { prefab = PrecacheAsset<GameObject>("NextBot_P"); } catch (Exception e) { Log.Error($"[Nextbot] Exception loading prefab for bot '{botName}': {e}"); System.Threading.Thread.Sleep(50); }
                    }
                    if (prefab == null)
                    {
                        Log.Error($"[Nextbot] Could not load NextBot_P prefab for bot '{botName}'.");
                        continue;
                    }

                    allPrefabs.Add(
                        CreateGPhysObject(
                            prefab,
                            (pos, rot) =>
                            {
                                try { SpawnNextbot(pos + new Vector3(0, 2, 0), tex, loopClip, killClip); }
                                catch (Exception e) { Log.Error($"[Nextbot] Exception spawning nextbot '{botName}': {e}"); }
                            },
                            new GPhysObject.Data
                            {
                                NickName = botName + " Nextbot",
                                ObjectType = "Nextbots"
                            },
                            (pos, rot) =>
                            {
                                try { return SpawnNextbot(pos + new Vector3(0, 2, 0), tex, loopClip, killClip)?.gameObject; }
                                catch (Exception e) { Log.Error($"[Nextbot] Exception spawning nextbot (return) '{botName}': {e}"); return null; }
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

        public GameObject GetPrefab(int index)
        {
            if (allPrefabs == null || allPrefabs.Count == 0)
            {
                Log.Error("Prefab list is empty. Cannot get prefab.");
                return null;
            }
            if (index < 0 || index >= allPrefabs.Count)
            {
                Log.Error(
                    $"Index {index} is out of range. Valid range: 0 to {allPrefabs.Count - 1}."
                );
                return null;
            }
            return allPrefabs[index].Prefab;
        }

    }
}