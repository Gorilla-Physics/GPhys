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
using GPhys.Types.Objects;
using GPhys.Types.Objects.Nextbots;
using GPhys.Types.Objects.SCPs;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys
{
    public partial class Plugin
    {
        public static List<string> SpawnedGNPCs = new List<string>() { };

        public static List<GNPC> SpawnedGNPCs_GNPCType = new List<GNPC>() { };

        public Bullseye SpawnBullseye(Vector3 position, Quaternion rotation)
        {
            var obj = new GameObject("npc_bullseye");
            obj.transform.SetPositionAndRotation(position, rotation);
            obj.AddComponent<BoxCollider>().size = Vector3.one * Bullseye.HullSize;
            var ai = obj.AddComponent<Bullseye>();
            ai.maxHealth = Bullseye.DefaultHealth;
            createdObjects.Add(obj);
            return ai;
        }

        public Thumper SpawnThumper(Vector3 positon, Quaternion rotation)
        {
            if (ThumperPrefab == null)
            {
                Log.Error("Thumper prefab is null. Cannot spawn Thumper.");
                return null;
            }
            GameObject thumperObj = Instantiate(ThumperPrefab, positon, rotation);
            if (thumperObj == null)
            {
                Log.Error("Failed to instantiate Thumper.");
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
                Log.Warn(
                    "No suitable ground found for Xen Plant Light. Spawning at default height."
                );
            }
            return SpawnThumper(spawnPosition, rotation);
        }

        public GNPC SpawnControlSphere(Vector3 position, Quaternion rotation)
        {
            if (ControlSpherePrefab == null)
            {
                Log.Error("Control Sphere prefab is null. Cannot spawn Control Sphere.");
                return null;
            }

            GameObject controlSphereObj = Instantiate(ControlSpherePrefab, position, rotation);
            if (controlSphereObj == null)
            {
                Log.Error("Failed to instantiate Control Sphere.");
                return null;
            }

            ControlSphere ai = controlSphereObj.AddComponent<ControlSphere>();

            ai.idleSounds =
                ControlSphere.IdleSounds != null
                ? (AudioClip[])ControlSphere.IdleSounds.Clone()
                : new AudioClip[0];

            ai.alertSounds =
                ControlSphere.AlertSounds != null
                ? (AudioClip[])ControlSphere.AlertSounds.Clone()
                : new AudioClip[0];

            ai.attackSounds =
                ControlSphereattackSounds != null
                ? (AudioClip[])ControlSphereattackSounds.Clone()
                : new AudioClip[0];

            ai.painSounds =
                ControlSphere.PainSounds != null
                ? (AudioClip[])ControlSphere.PainSounds.Clone()
                : new AudioClip[0];

            ai.deathSounds =
                ControlSpheredeathSounds != null
                ? (AudioClip[])ControlSpheredeathSounds.Clone()
                : new AudioClip[0];

            ai.motorSound = ControlSphere.MotorSound;

            Log.Info($"Spawned Control Sphere at {position}");
            createdObjects.Add(controlSphereObj);
            return ai;
        }

        public GNPC SpawnPetRock(Vector3 position, Quaternion rotation)
        {
            if (petRockPrefab == null)
            {
                Log.Error("Pet Rock prefab is null. Cannot spawn Pet Rock.");
                return null;
            }
            GameObject petRock = Instantiate(petRockPrefab, position, rotation);
            if (petRock == null)
            {
                Log.Error("Failed to instantiate Pet Rock.");
                return null;
            }
            petRock.AddComponent<PetRock>();

            petRock.GetComponent<PetRock>().player = GorillaTagger.Instance.bodyCollider.transform;

            Log.Info($"Spawned Pet Rock: {petRock.name} at {position}");
            createdObjects.Add(petRock);
            return petRock.GetComponent<PetRock>();
        }

        public GameObject SpawnSCP096(Vector3 position, Quaternion rotation)
        {
            if (SCP096Prefab == null)
            {
                Log.Error("SCP-096 prefab is null. Cannot spawn SCP-096.");
                return null;
            }
            GameObject scp096 = Instantiate(SCP096Prefab, position, rotation);
            if (scp096 == null)
            {
                Log.Error("Failed to instantiate SCP-096.");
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
                Log.Error("SCP-173 prefab is null. Cannot spawn SCP-173.");
                return null;
            }
            GameObject scp173 = Instantiate(SCP173Prefab, position, rotation);
            if (scp173 == null)
            {
                Log.Error("Failed to instantiate SCP-173.");
                return null;
            }
            SCP173 scp173AI = scp173.AddComponent<SCP173>();
            scp173AI.target = Camera.main.transform;

            createdObjects.Add(scp173);
            return scp173;
        }

        private T SpawnRetroFlyer<T>(GameObject prefab, Vector3 position, Quaternion rotation) where T : RetroFlockingFlyer
        {
            if (!prefab) return null;
            var obj = Instantiate(prefab, position, rotation);
            createdObjects.Add(obj);
            return obj.AddComponent<T>();
        }

        public GNPC SpawnOsprey(Vector3 position, Quaternion rotation)
        {
            if (OspreyPrefab == null)
            {
                Log.Error("Osprey prefab is null. Cannot spawn Osprey.");
                return null;
            }
            GameObject osprey = Instantiate(OspreyPrefab, position, rotation);
            if (osprey == null)
            {
                Log.Error("Failed to instantiate Osprey.");
                return null;
            }
            Osprey ospreyAI = osprey.AddComponent<Osprey>();
            createdObjects.Add(osprey);
            return ospreyAI;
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

        public RetroOsprey SpawnRetroOsprey(Vector3 position, Quaternion rotation)
        {
            if (!retroOspreyPrefab) return null;
            var instance = Instantiate(retroOspreyPrefab, position, rotation);
            var osprey = instance.AddComponent<RetroOsprey>();
            createdObjects.Add(instance);
            return osprey;
        }

        public RetroApache SpawnRetroApache(Vector3 position, Quaternion rotation)
        {
            if (!retroApachePrefab) return null;
            var instance = Instantiate(retroApachePrefab, position, rotation);
            var apache = instance.AddComponent<RetroApache>();
            createdObjects.Add(instance);
            return apache;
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

            Log.Warn("No valid NPC prefab found to spawn after multiple attempts.");
            return null;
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
                Log.Error("Turret prefab is null. Cannot spawn Turret.");
                return null;
            }

            GameObject turret = Instantiate(prefab, position, rotation);
            if (turret == null)
            {
                Log.Error("Failed to instantiate Turret.");
                return null;
            }

            Turret ai = turret.AddComponent<Turret>();
            ai.Kind = kind;
            ai.ceilingMounted = Vector3.Dot(rotation * Vector3.up, Vector3.down) > .5f;

            createdObjects.Add(turret);
            return ai;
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
    }
}