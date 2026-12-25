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
using GPhys.Types.Objects;
using GPhys.Types.Objects.FlyingNPCs;
using GPhys.Types.Objects.NPCForks;
using System;
using UnityEngine;

namespace GPhys
{
    public partial class Plugin
    {
        static string SoldierTemplateName(CombineSoldier.Variant variant) =>
            variant == CombineSoldier.Variant.StandardSoldier ? "CombineSoldier_P" : $"CombineSoldier{variant}_P";

        static string MetrocopTemplateName(Metropolice.WeaponType weapon) => $"Metrocop{weapon}_P";

        public Metropolice SpawnMetrocop(Vector3 position, Quaternion rotation, Metropolice.WeaponType weapon = Metropolice.WeaponType.Pistol)
        {
            var obj = new GameObject(MetrocopTemplateName(weapon) + "(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            obj.SetActive(false);
            var ai = obj.AddComponent<Metropolice>();
            ai.StartWeapon = weapon;
            createdObjects.Add(obj);
            obj.SetActive(true);
            return ai;
        }

        public CombineSniper SpawnCombineSniper(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("CombineSniper_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<CombineSniper>();
            createdObjects.Add(obj);
            return ai;
        }

        public Types.Objects.Advisor SpawnAdvisor(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("Advisor_P(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            var ai = obj.AddComponent<Types.Objects.Advisor>();
            createdObjects.Add(obj);
            return ai;
        }

        public CombineSoldier SpawnCombineSoldier(Vector3 position, Quaternion rotation) =>
            SpawnCombineSoldier(position, rotation, CombineSoldier.Variant.StandardSoldier);

        public CombineSoldier SpawnCombineSoldier(Vector3 position, Quaternion rotation, CombineSoldier.Variant variant)
        {
            var obj = new GameObject(SoldierTemplateName(variant) + "(Clone)");
            obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
            obj.SetActive(false);
            var ai = obj.AddComponent<CombineSoldier>();
            ai.ApplyVariant(variant);
            createdObjects.Add(obj);
            obj.SetActive(true);
            return ai;
        }

        public GNPC SpawnCrabSynth(Vector3 position, Quaternion rotation)
        {
            if (CrabSynthPrefab == null)
            {
                Log.Error("Crab Synth prefab is null. Cannot spawn Crab Synth.");
                return null;
            }
            GameObject crabSynthObj = Instantiate(CrabSynthPrefab, position, rotation);
            if (crabSynthObj == null)
            {
                Log.Error("Failed to instantiate Crab Synth.");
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
                Log.Error("Mortar Synth prefab is null. Cannot spawn Mortar Synth.");
                return null;
            }
            GameObject mortarSynthObj = Instantiate(MortarSynthPrefab, position, rotation);
            if (mortarSynthObj == null)
            {
                Log.Error("Failed to instantiate Mortar Synth.");
                return null;
            }
            var mortarSynth = mortarSynthObj.AddComponent<MortarSynth>();
            createdObjects.Add(mortarSynthObj);
            return mortarSynth;
        }

        public GNPC SpawnMissileDefense(Vector3 position, Quaternion rotation)
        {
            if (MissileDefensePrefab == null)
            {
                Log.Error("Missile Defense prefab is null. Cannot spawn Missile Defense.");
                return null;
            }
            GameObject missileDefenseObj = Instantiate(MissileDefensePrefab, position, rotation);
            if (missileDefenseObj == null)
            {
                Log.Error("Failed to instantiate Missile Defense.");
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
                Log.Warn(
                    "No suitable ground found for Missile Defense. Spawning at default height."
                );
            }
            return SpawnMissileDefense(spawnPosition, rotation);
        }

        public GNPC SpawnGunship(Vector3 position, Quaternion rotation, bool noMusic = false, bool isLiveEventShip = false)
        {
            if (GunShipPrefab == null)
            {
                Log.Error("Gunship prefab is null. Cannot spawn Gunship.");
                return null;
            }
            GameObject gunship = Instantiate(GunShipPrefab, position, rotation);
            if (gunship == null)
            {
                Log.Error("Failed to instantiate Gunship.");
                return null;
            }
            GunShip gunshipAI = gunship.AddComponent<GunShip>();
            gunshipAI.dontPlayMusic = noMusic;
            gunshipAI.engineSounds =
                GunShip.GSengineSounds != null ? (AudioClip[])GunShip.GSengineSounds.Clone() : new AudioClip[0];
            gunshipAI.machineGunSounds =
                GunShip.GSmachineGunSounds != null
                    ? (AudioClip[])GunShip.GSmachineGunSounds.Clone()
                    : new AudioClip[0];
            gunshipAI.alertSounds =
                GunShip.GSalertSounds != null ? (AudioClip[])GunShip.GSalertSounds.Clone() : new AudioClip[0];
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
                Log.Error("Gunship prefab is null. Cannot spawn Gunship.");
                return null;
            }
            GameObject gunship = Instantiate(PlasmaGunShipPrefab, position, rotation);
            if (gunship == null)
            {
                Log.Error("Failed to instantiate Gunship.");
                return null;
            }
            GunShip gunshipAI = gunship.AddComponent<GunShip>();
            gunshipAI.dontPlayMusic = noMusic;
            gunshipAI.engineSounds =
                GunShip.GSengineSounds != null ? (AudioClip[])GunShip.GSengineSounds.Clone() : new AudioClip[0];
            gunshipAI.machineGunSounds = new AudioClip[] { PrecacheAsset<AudioClip>("strider_vox_ping_02"), PrecacheAsset<AudioClip>("plasmaship_attack_stop1") };
            gunshipAI.alertSounds =
                GunShip.GSalertSounds != null ? (AudioClip[])GunShip.GSalertSounds.Clone() : new AudioClip[0];
            gunshipAI.chargeUp_belly = PrecacheAsset<AudioClip>("warning_short_dry");
            gunshipAI.attack_belly = PrecacheAsset<AudioClip>("land_core");
            gunshipAI.isLiveEventShip = isLiveEventShip;
            gunshipAI.isPlasmaGunship = true;

            createdObjects.Add(gunship);

            return gunshipAI;
        }

        public GNPC SpawnHunter(Vector3 position, Quaternion rotation)
        {
            if (HunterPrefab == null)
            {
                Log.Error("Hunter prefab is null. Cannot spawn Hunter.");
                return null;
            }
            GameObject hunter = Instantiate(HunterPrefab, position, rotation);
            if (hunter == null)
            {
                Log.Error("Failed to instantiate Hunter.");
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
                Log.Error("MS prefab is null. Cannot spawn MS.");
                return null;
            }
            GameObject hunter = Instantiate(MiniStriderPrefab, position, rotation);
            if (hunter == null)
            {
                Log.Error("Failed to instantiate MS.");
                return null;
            }
            Hunter hunterAI = hunter.AddComponent<Hunter>();
            hunterAI.isMiniStrider = true;
            createdObjects.Add(hunter);
            return hunterAI;
        }

        public GNPC SpawnDropship(Vector3 position, Quaternion rotation)
        {
            if (DropshipPrefab == null)
            {
                Log.Error("Dropship prefab is null. Cannot spawn Dropship.");
                return null;
            }
            GameObject dropship = Instantiate(DropshipPrefab, position, rotation);
            if (dropship == null)
            {
                Log.Error("Failed to instantiate Dropship.");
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
                Log.Error("Dropship prefab is null. Cannot spawn Dropship.");
                return null;
            }
            GameObject dropship = Instantiate(OralDropshipPrefab, position, rotation);
            if (dropship == null)
            {
                Log.Error("Failed to instantiate Dropship.");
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
                Log.Error("Stalker prefab is null. Cannot spawn Stalker.");
                return null;
            }
            GameObject stalker = Instantiate(StalkerPrefab, position, rotation);
            if (stalker == null)
            {
                Log.Error("Failed to instantiate Stalker.");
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
                Log.Error("Hunter Chopper prefab is null. Cannot spawn Hunter Chopper.");
                return null;
            }
            GameObject hunterChopper = Instantiate(AttackChopperPrefab, position, rotation);
            if (hunterChopper == null)
            {
                Log.Error("Failed to instantiate Hunter Chopper.");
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

        public GNPC SpawnDog(Vector3 position, Quaternion rotation)
        {
            if (DogPrefab == null)
            {
                Log.Error("Dog prefab is null. Cannot spawn Dog.");
                return null;
            }
            GameObject dog = Instantiate(DogPrefab, position, rotation);
            if (dog == null)
            {
                Log.Error("Failed to instantiate Dog.");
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
                Log.Error("Hunter Chopper prefab is null. Cannot spawn Hunter Chopper.");
                return null;
            }
            GameObject hunterChopper = Instantiate(FriendlyAttackChopperPrefab, position, rotation);
            if (hunterChopper == null)
            {
                Log.Error("Failed to instantiate Hunter Chopper.");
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
                Log.Error("Hopper Mine prefab is null. Cannot spawn Hopper Mine.");
                return null;
            }
            GameObject hopperMine = Instantiate(HopperMinePrefab, position, rotation);
            if (hopperMine == null)
            {
                Log.Error("Failed to instantiate Hopper Mine.");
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
                Log.Error("Floor Turret prefab is null. Cannot spawn Floor Turret.");
                return null;
            }
            GameObject FloorTurret = Instantiate(FloorTurretPrefab, positon, rotation);
            if (FloorTurret == null)
            {
                Log.Error("Failed to instantiate Floor Turret.");
                return null;
            }
            FloorTurret floorTurret = FloorTurret.AddComponent<FloorTurret>();
            createdObjects.Add(FloorTurret);
            return floorTurret;
        }

        static Vector3 CeilingMount(Vector3 position)
        {
            var mask = ~LayerMask.GetMask("Ignore Raycast", "Gorilla Trigger");
            return Physics.Raycast(position + Vector3.up * 0.1f, Vector3.up, out var hit, 10f, mask, QueryTriggerInteraction.Ignore)
                ? hit.point : position + Vector3.up * 2.5f;
        }

        static Quaternion Upright(Quaternion rotation)
        {
            var fwd = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up);
            return fwd.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(fwd, Vector3.up) : Quaternion.identity;
        }

        GNPC SpawnTurretKind<T>(GameObject prefab, string label, Vector3 position, Quaternion rotation) where T : GNPC
        {
            if (prefab == null)
            {
                Log.Error($"{label} prefab is null. cannot spawn {label}.");
                return null;
            }
            GameObject go = Instantiate(prefab, position, rotation);
            if (go == null)
            {
                Log.Error($"failed to instantiate {label}.");
                return null;
            }
            T npc = go.AddComponent<T>();
            createdObjects.Add(go);
            return npc;
        }

        public GNPC SpawnCeilingTurret(Vector3 position, Quaternion rotation, bool mount = true) =>
            SpawnTurretKind<CeilingTurret>(CeilingTurretPrefab, "Ceiling Turret", mount ? CeilingMount(position) : position, Upright(rotation));

        public GNPC SpawnGroundTurret(Vector3 position, Quaternion rotation) =>
            SpawnTurretKind<GroundTurret>(GroundTurretPrefab, "Ground Turret", position + Vector3.up * (26f * GPhys.Types.HL2Props.HU), Upright(rotation));

        public GNPC SpawnCombineCamera(Vector3 position, Quaternion rotation, bool mount = true) =>
            SpawnTurretKind<CombineCamera>(CombineCameraPrefab, "Combine Camera", mount ? CeilingMount(position) : position, Upright(rotation));

        public GNPC SpawnKa_12(Vector3 position, Quaternion rotation)
        {
            if (Ka12Prefab == null)
            {
                Log.Error("Hunter Chopper prefab is null. Cannot spawn Hunter Chopper.");
                return null;
            }
            GameObject hunterChopper = Instantiate(Ka12Prefab, position, rotation);
            if (hunterChopper == null)
            {
                Log.Error("Failed to instantiate Hunter Chopper.");
                return null;
            }
            Ka_27 hunterChopperAI = hunterChopper.AddComponent<Ka_27>();
            hunterChopperAI.chargeUp = Ka_27.Ka12Charge;
            hunterChopperAI.gunSound = Ka_27.Ka12GunSound;
            hunterChopperAI.alertSounds =
                Ka_27.Ka12AlertAndDeath != null
                    ? (AudioClip[])Ka_27.Ka12AlertAndDeath.Clone()
                    : new AudioClip[0];
            hunterChopperAI.deathSounds =
                Ka_27.Ka12AlertAndDeath != null
                    ? (AudioClip[])Ka_27.Ka12AlertAndDeath.Clone()
                    : new AudioClip[0];
            createdObjects.Add(hunterChopper);
            return hunterChopperAI;
        }

        public GNPC SpawnRollerMine(Vector3 position, Quaternion rotation)
        {
            if (RollerMinePrefab == null)
            {
                Log.Error("Roller Mine prefab is null. Cannot spawn Roller Mine.");
                return null;
            }
            GameObject rollerMine = Instantiate(RollerMinePrefab, position, rotation);
            if (rollerMine == null)
            {
                Log.Error("Failed to instantiate Roller Mine.");
                return null;
            }
            RollerMine rollerMineAI = rollerMine.AddComponent<RollerMine>();
            createdObjects.Add(rollerMine);
            return rollerMineAI;
        }

        public GNPC SpawnBuriedRollerMine(Vector3 position, Quaternion rotation)
        {
            var mine = SpawnRollerMine(position, rotation) as RollerMine;
            if (mine) mine.m_bStartBuried = true;
            return mine;
        }

        public GNPC SpawnHackedRollerMine(Vector3 position, Quaternion rotation)
        {
            var mine = SpawnRollerMine(position, rotation) as RollerMine;
            if (mine) GPhys.Types.ComponentExtensions.DelayedAction(mine, 0.1f, mine.Hack);
            return mine;
        }

        public GNPC SpawnClassicStrider(Vector3 position, Quaternion rotation)
        {
            if (Classic_StriderPrefab == null)
            {
                Log.Error("Strider prefab is null. Cannot spawn Strider.");
                return null;
            }
            GameObject strider = Instantiate(Classic_StriderPrefab, position, rotation);
            if (strider == null)
            {
                Log.Error("Failed to instantiate Strider.");
                return null;
            }
            ClassicStrider striderAI = strider.AddComponent<ClassicStrider>();
            striderAI.walkSounds = ClassicStrider.Classic_StriderwalkSounds;
            striderAI.alertSounds = ClassicStrider.Classic_StrideralertSounds;
            striderAI.cannonSounds = ClassicStrider.Classic_StridercannonSounds;
            striderAI.damageSounds = ClassicStrider.Classic_StriderdamageSounds;
            striderAI.deathSounds = ClassicStrider.Classic_StriderdeathSounds;
            striderAI.ShootWarningLayerSounds = ClassicStrider.Classic_StriderShootWarningLayerSounds;
            striderAI.animator = strider.GetComponentInChildren<Animator>();

            createdObjects.Add(strider);

            return striderAI;
        }

        public GNPC SpawnStrider(Vector3 position, Quaternion rotation, bool isAgressive = false)
        {
            if (StriderPrefab == null)
            {
                Log.Error("Strider prefab is null. Cannot spawn Strider.");
                return null;
            }
            GameObject strider = Instantiate(StriderPrefab, position, rotation);
            if (strider == null)
            {
                Log.Error("Failed to instantiate Strider.");
                return null;
            }
            Strider striderAI = strider.AddComponent<Strider>();
            striderAI.isAgressive = isAgressive;
            striderAI.striderFootstepSound = Strider.FootstepSound;
            striderAI.striderSkewerSound = Strider.SkewerSound;
            striderAI.striderMinigun = Strider.Minigun;
            striderAI.gunship_belly_chargeUp = gunship_belly_chargeUp;
            striderAI.gunship_belly_attack = gunship_belly_attack;
            striderAI.striderAlert = Strider.Alert;
            striderAI.striderPain = Strider.Pain;
            striderAI.striderDeath = Strider.Death;

            createdObjects.Add(strider);

            return striderAI;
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
                Log.Error("CityScanner prefab is null. Cannot spawn City Scanner.");
                return null;
            }
            GameObject cityScanner = Instantiate(prefab, position, rotation);
            if (cityScanner == null)
            {
                Log.Error("Failed to instantiate City Scanner.");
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
                Log.Error("CityScanner prefab is null. Cannot spawn City Scanner.");
                return null;
            }
            GameObject cityScanner = Instantiate(CityScannerPrefab, position, rotation);
            if (cityScanner == null)
            {
                Log.Error("Failed to instantiate City Scanner.");
                return null;
            }
            ClassicCityScanner ai = cityScanner.AddComponent<ClassicCityScanner>();
            ai.alertSounds =
                ClassicCityScanner.AlertSounds != null
                    ? (AudioClip[])ClassicCityScanner.AlertSounds.Clone()
                    : new AudioClip[0];
            ai.deathSounds =
                ClassicCityScanner.DeathSounds != null
                    ? (AudioClip[])ClassicCityScanner.DeathSounds.Clone()
                    : new AudioClip[0];
            ai.idleSounds =
                ClassicCityScanner.IdleSounds != null
                    ? (AudioClip[])ClassicCityScanner.IdleSounds.Clone()
                    : new AudioClip[0];
            ai.flashSounds =
                ClassicCityScanner.FlashSounds != null
                    ? (AudioClip[])ClassicCityScanner.FlashSounds.Clone()
                    : new AudioClip[0];

            createdObjects.Add(cityScanner);
            return ai;
        }

        public GNPC SpawnManHack(Vector3 position, Quaternion rotation)
        {
            if (ManHackPrefab == null)
            {
                Log.Error("ManHack prefab is null. Cannot spawn ManHack.");
                return null;
            }
            GameObject manHack = Instantiate(ManHackPrefab, position, rotation);
            if (manHack == null)
            {
                Log.Error("Failed to instantiate ManHack.");
                return null;
            }
            ManHack ai = manHack.AddComponent<ManHack>();
            createdObjects.Add(manHack);
            return ai;
        }
    }
}
