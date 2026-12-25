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

using GorillaLocomotion;
using GPhys.Types;
using GPhys.Types.Objects.Extensions;
using GPhys.Types.Objects.Vehicles;
using System;
using System.Collections.Generic;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace GPhys
{
    public partial class Plugin
    {
        public GameObject SpawnAirboat(Vector3 position, Quaternion rotation)
        {
            if (AirboatPrefab == null)
            {
                Log.Error("Airboat prefab is null. Cannot spawn Airboat.");
                return null;
            }

            GameObject airboat = Instantiate(AirboatPrefab, position, rotation);
            if (airboat == null)
            {
                Log.Error("Failed to instantiate Airboat.");
                return null;
            }

            var airboatController = airboat.AddComponent<Airboat>();
            airboatController.rb = airboat.GetComponent<Rigidbody>();
            airboatController.engineAudio = airboat.GetComponent<AudioSource>();
            if (airboatController.engineAudio == null)
                airboatController.engineAudio = airboat.AddComponent<AudioSource>();
            airboatController.shootLoop = Airboat.ShootLoop;
            airboatController.lastShoot = Airboat.LastShoot;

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

            airboatController.seatTransform = airboat.transform.FindBone("Seat");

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
                    Log.Warn(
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
                Log.Exception(e);
                Log.Warn($"Failed to ignore Local Gorilla Player collider: {e.Message}");
            }

            IgnoreAllPlayerColliders(
                GameObject.Find("Local Gorilla Player"),
                airboat.GetComponent<Collider>()
            );
            IgnoreAllPlayerColliders(
                GTPlayer.Instance.gameObject,
                airboat.GetComponent<Collider>()
            );

            Log.Info($"Spawned Airboat at {position}");
            createdObjects.Add(airboat);
            return airboat;
        }

        public GameObject SpawnScoutCar(Vector3 position, Quaternion rotation)
        {
            if (ScoutCarPrefab == null)
            {
                Log.Error("scoutcar prefab is null. Cannot spawn scoutcar.");
                return null;
            }

            GameObject scoutcar = Instantiate(ScoutCarPrefab, position, rotation);
            if (scoutcar == null)
            {
                Log.Error("Failed to instantiate scoutcar.");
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

            WheelCollider[] scoutWheels = scoutcar.GetComponentsInChildren<WheelCollider>(true);
            WheelCollider FindScoutWheel(string wheelName)
            {
                for (int i = 0; i < scoutWheels.Length; i++)
                    if (scoutWheels[i].gameObject.name == wheelName) return scoutWheels[i];
                return null;
            }
            scoutcarController.frontLeftWheel = FindScoutWheel("WheelFL") ?? FindScoutWheel("LColF") ?? (scoutWheels.Length > 0 ? scoutWheels[0] : null);
            scoutcarController.frontRightWheel = FindScoutWheel("WheelFR") ?? FindScoutWheel("RColF") ?? (scoutWheels.Length > 1 ? scoutWheels[1] : null);
            scoutcarController.rearLeftWheel = FindScoutWheel("WheelRL") ?? FindScoutWheel("LCol") ?? (scoutWheels.Length > 2 ? scoutWheels[2] : null);
            scoutcarController.rearRightWheel = FindScoutWheel("WheelRR") ?? FindScoutWheel("RCol") ?? (scoutWheels.Length > 3 ? scoutWheels[3] : null);
            WheelCollider[] scoutWheelList = { scoutcarController.frontLeftWheel, scoutcarController.frontRightWheel, scoutcarController.rearLeftWheel, scoutcarController.rearRightWheel };
            for (int i = 0; i < scoutWheelList.Length; i++)
            {
                WheelCollider wheel = scoutWheelList[i];
                if (wheel == null) continue;
                wheel.includeLayers = LayerMask.GetMask(
                    "Gorilla Object",
                    "Default",
                    "NoMirror"
                );
                wheel.excludeLayers = LayerMask.GetMask(
                    "Gorilla Head",
                    "GorillaEquipmentContainer"
                );
            }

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

            if (scoutcarController.frontLeftWheel != null) scoutcarController.frontLeftWheelTransform = scoutcarController.frontLeftWheel.transform;
            if (scoutcarController.frontRightWheel != null) scoutcarController.frontRightWheelTransform = scoutcarController.frontRightWheel.transform;
            if (scoutcarController.rearLeftWheel != null) scoutcarController.rearLeftWheelTransform = scoutcarController.rearLeftWheel.transform;
            if (scoutcarController.rearRightWheel != null) scoutcarController.rearRightWheelTransform = scoutcarController.rearRightWheel.transform;

            scoutcarController.engineAudio = scoutcar.GetComponent<AudioSource>();

            scoutcarController.seatTransform = scoutcar.transform.FindBone("Seat");

            for (int i = 0; i < scoutWheelList.Length; i++)
            {
                WheelCollider wheel = scoutWheelList[i];
                if (wheel == null) continue;
                IgnoreObject(scoutcar.GetComponent<Collider>(), wheel);
                scoutcarController.SetupWheelCollider(wheel);
            }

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
                    Log.Warn(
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
                Log.Exception(e);
                Log.Warn($"Failed to ignore Local Gorilla Player collider: {e.Message}");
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

            Log.Info($"Spawned scoutcar at {position}");
            createdObjects.Add(scoutcar);
            return scoutcar;
        }

        public GameObject SpawnAPC(Vector3 position, Quaternion rotation)
        {
            if (APCPrefab == null)
            {
                Log.Error("APC prefab is null. Cannot spawn jalopy.");
                return null;
            }

            GameObject jalopy = Instantiate(APCPrefab, position, rotation);
            if (jalopy == null)
            {
                Log.Error("Failed to instantiate APC.");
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
                    Log.Warn(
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
                Log.Exception(e);
                Log.Warn($"Failed to ignore Local Gorilla Player collider: {e.Message}");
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

            Log.Info($"Spawned jalopy at {position}");
            createdObjects.Add(jalopy);
            return jalopy;
        }
        public GameObject SpawnApache(Vector3 position, Quaternion rotation)
        {
            if (ApachePrefab == null)
            {
                Log.Error("APC prefab is null. Cannot spawn jalopy.");
                return null;
            }

            GameObject jalopy = Instantiate(ApachePrefab, position, rotation);
            if (jalopy == null)
            {
                Log.Error("Failed to instantiate .");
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
                        Log.Warn($"Failed to ignore Local Gorilla Player collider: {ex.Message}");
                    }

                    IgnoreObject(jalopyCol, jalopyCol, jalopy.transform);
                }
            }
            catch (Exception e)
            {
                Log.Exception(e);
                Log.Warn($"Failed to ignore Local Gorilla Player collider: {e.Message}");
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

            Log.Info($"Spawned jalopy at {position}");
            createdObjects.Add(jalopy);
            return jalopy;
        }

        public GameObject SpawnJalopy(Vector3 position, Quaternion rotation)
        {
            if (JalopyPrefab == null)
            {
                Log.Error("JalopyPrefab prefab is null. Cannot spawn jalopy.");
                return null;
            }

            GameObject jalopy = Instantiate(JalopyPrefab, position, rotation);
            if (jalopy == null)
            {
                Log.Error("Failed to instantiate JalopyPrefab.");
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

            WheelCollider[] jalopyWheels = jalopy.GetComponentsInChildren<WheelCollider>(true);
            WheelCollider FindJalopyWheel(string wheelName)
            {
                for (int i = 0; i < jalopyWheels.Length; i++)
                    if (jalopyWheels[i].gameObject.name == wheelName) return jalopyWheels[i];
                return null;
            }
            jalopyController.frontLeftWheel = FindJalopyWheel("LColF") ?? (jalopyWheels.Length > 0 ? jalopyWheels[0] : null);
            jalopyController.frontRightWheel = FindJalopyWheel("RColF") ?? (jalopyWheels.Length > 1 ? jalopyWheels[1] : null);
            jalopyController.rearLeftWheel = FindJalopyWheel("LCol") ?? (jalopyWheels.Length > 2 ? jalopyWheels[2] : null);
            jalopyController.rearRightWheel = FindJalopyWheel("RCol") ?? (jalopyWheels.Length > 3 ? jalopyWheels[3] : null);
            WheelCollider[] jalopyWheelList = { jalopyController.frontLeftWheel, jalopyController.frontRightWheel, jalopyController.rearLeftWheel, jalopyController.rearRightWheel };
            for (int i = 0; i < jalopyWheelList.Length; i++)
            {
                WheelCollider wheel = jalopyWheelList[i];
                if (wheel == null) continue;
                wheel.includeLayers = LayerMask.GetMask(
                    "Gorilla Object",
                    "Default",
                    "NoMirror"
                );
                wheel.excludeLayers = LayerMask.GetMask(
                    "Gorilla Head",
                    "GorillaEquipmentContainer"
                );
            }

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

            jalopyController.frontLeftWheelTransform = jalopyController.findBone("Rig_Buggy.Wheel_FL_Rotate") ?? (jalopyController.frontLeftWheel != null ? jalopyController.frontLeftWheel.transform : null);
            jalopyController.frontRightWheelTransform = jalopyController.findBone("Rig_Buggy.Wheel_FR_Rotate") ?? (jalopyController.frontRightWheel != null ? jalopyController.frontRightWheel.transform : null);
            jalopyController.rearLeftWheelTransform = jalopyController.findBone("Rig_Buggy.Wheel_RL") ?? (jalopyController.rearLeftWheel != null ? jalopyController.rearLeftWheel.transform : null);
            jalopyController.rearRightWheelTransform = jalopyController.findBone("Rig_Buggy.Wheel_RR") ?? (jalopyController.rearRightWheel != null ? jalopyController.rearRightWheel.transform : null);

            jalopyController.engineAudio = jalopy.GetComponent<AudioSource>();

            jalopyController.seatTransform = jalopyController.findBone("Seat");

            for (int i = 0; i < jalopyWheelList.Length; i++)
            {
                WheelCollider wheel = jalopyWheelList[i];
                if (wheel == null) continue;
                IgnoreObject(jalopy.GetComponent<Collider>(), wheel);
                jalopyController.SetupWheelCollider(wheel);
            }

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
                    Log.Warn(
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
                Log.Exception(e);
                Log.Warn($"Failed to ignore Local Gorilla Player collider: {e.Message}");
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

            Log.Info($"Spawned jalopy at {position}");
            createdObjects.Add(jalopy);
            return jalopy;
        }

    }
}