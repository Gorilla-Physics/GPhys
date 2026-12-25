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
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.Objects.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace GPhys
{
    public partial class Plugin
    {
        public List<GameObject> createdObjects { get; private set; } = new List<GameObject>();

        private static readonly HashSet<string> MetalProps = new HashSet<string>
        {
            "Barrel_P", "TungstenCube", "OilDrum_P", "Rocket01_P", "Torpedo_P"
        };

        public GameObject SpawnPhysicObject(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (prefab == null)
            {
                Log.Error("Prefab is null. Cannot spawn physic object.");
                return null;
            }
            GameObject physicObject = Instantiate(prefab, position, rotation);
            if (physicObject == null)
            {
                Log.Error("Failed to instantiate physic object.");
                return null;
            }

            PhysNetwork.PhysNetworking.RegisterSpawnedProp(physicObject, prefab.name);
            physicObject.AddComponent<PhysicObject>();
            physicObject.GetComponent<PhysicObject>().source =
                physicObject.GetComponent<AudioSource>();
            physicObject.GetComponent<PhysicObject>().rb = physicObject.GetComponent<Rigidbody>();
            if (MetalProps.Contains(prefab.name)) physicObject.GetComponent<PhysicObject>().surfaceType = ImpactSoundManager.SurfaceType.Metal;

            // every collider gets to touch every layer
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
                        Log.Warn(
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
                    Log.Exception(e);
                    Log.Warn($"Failed to ignore Local Gorilla Player collider: {e.Message}");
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
            Log.Info($"Spawned physic object: {physicObject.name} at {position}");

            createdObjects.Add(physicObject);
            return physicObject;
        }

        public GameObject SpawnMagnet(Vector3 position, Quaternion rotation)
        {
            GameObject magnet = Instantiate(MagnetPrefab, position, rotation);
            if (magnet == null)
            {
                Log.Error("Failed to instantiate Magnet.");
                return null;
            }
            magnet.AddComponent<Magnet>();
            magnet.AddComponent<GPhysHoldable>();
            magnet.GetComponent<Magnet>().magnetPoint = magnet.transform;
            magnet.layer = 18;
            IgnoreObject(magnet.GetComponents<Collider>()[0]);
            IgnoreObject(magnet.GetComponents<Collider>()[1]);
            Log.Info("Spawned Magnet");
            createdObjects.Add(magnet);
            return magnet;
        }

        public CommentaryNode SpawnGCCommentaryNode(Vector3 position, int index)
        {
            AudioClip commentary = GCFromIndec(index);
            if (commentary == null)
            {
                Log.Error("Commentary clip is null. Cannot spawn Commentary Node.");
                return null;
            }
            return SpawnCommentaryNode(position, commentary);
        }

        public CommentaryNode SpawnCommentaryNode(Vector3 position, AudioClip commentary)
        {
            if (CommentaryNodePrefab == null)
            {
                Log.Error("Commentary Node prefab is null. Cannot spawn Commentary Node.");
                return null;
            }
            GameObject nodeObj = Instantiate(CommentaryNodePrefab, position, Quaternion.identity);
            if (nodeObj == null)
            {
                Log.Error("Failed to instantiate Commentary Node.");
                return null;
            }
            CommentaryNode node = nodeObj.AddComponent<CommentaryNode>();
            node.commentaryAudio = commentary;
            node.highlightMaterial = highlightCommentary;
            node.nonHighlightMaterial = nonHighlightCommentary;
            createdObjects.Add(nodeObj);
            return node;
        }

        public Door SpawnDoor(Vector3 position, Quaternion rotation, Texture2D mainText = null, Texture2D normalText = null)
        {
            if (Door01Prefab == null)
            {
                Log.Error("Door prefab is null. Cannot spawn Door.");
                return null;
            }
            GameObject doorObj = Instantiate(Door01Prefab, position, rotation);
            if (doorObj == null)
            {
                Log.Error("Failed to instantiate Door.");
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
                // are there any portals already? asking for a friend
                MirrorReflection[] existingPortals = FindObjectsOfType<MirrorReflection>();

                // no stealing portals that are already taken
                existingPortals = existingPortals.Where(p => p.linkedPortal == null && !p.fromGun).ToArray();
                if (existingPortals.Length > 0)
                {
                    PortalPrefab = OrangePortalPrefab;
                    Log.Info("Existing unlinked portals found, new portal will attempt to link to them.");
                }
            }

            if (PortalPrefab == null)
            {
                Log.Error("Portal prefab is null. Cannot spawn portal.");
                return null;
            }
            GameObject portal = Instantiate(PortalPrefab, position, rotation);
            if (portal == null)
            {
                Log.Error("Failed to instantiate Portal.");
                return null;
            }
            var leftEye = OpenPortal(portal, out var rightEye);
            if (autoLinkToAnotherIfExisting)
            {
                MirrorReflection[] existingPortals = FindObjectsOfType<MirrorReflection>();
                existingPortals = existingPortals.Where(p => p != leftEye && p != rightEye).ToArray();
                existingPortals = existingPortals.Where(p => p.linkedPortal == null && !p.fromGun).ToArray();

                MirrorReflection existingLeftEye = existingPortals.FirstOrDefault(p => p.reflectionType == MirrorReflection.ReflectionType.leftEye);
                MirrorReflection existingRightEye = existingPortals.FirstOrDefault(p => p.reflectionType == MirrorReflection.ReflectionType.rightEye);

                if (existingLeftEye != null && existingRightEye != null)
                {
                    leftEye.linkedPortal = existingLeftEye;
                    existingLeftEye.linkedPortal = leftEye;
                    rightEye.linkedPortal = existingRightEye;
                    existingRightEye.linkedPortal = rightEye;
                    Log.Info("Auto-linked new portal to existing portal pair.");
                }
            }
            createdObjects.Add(portal);
            return portal;
        }

        public Balloon SpawnBalloon(Vector3 position, Quaternion rotation, Transform parent)
        {
            GameObject BalloonPrefab = BalloonPrefabs[RandomInt(0, BalloonPrefabs.Length)];
            if (BalloonPrefab == null)
            {
                Log.Error("Balloon prefab is null. Cannot spawn Balloon.");
                return null;
            }
            GameObject balloon = Instantiate(BalloonPrefab, position, rotation);
            if (balloon == null)
            {
                Log.Error("Failed to instantiate Balloon.");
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
                Log.Error("Either balloon or parent does not have a Rigidbody component.");
            }
            PhysNetworking.MarkLocalOnly(ropeGO);
            PhysNetworking.MarkLocalOnly(balloon);
            Plugin.Instance.createdObjects.Add(ropeGO);
            createdObjects.Add(balloon);
            return balloonAI;
        }

        public void Cleanup(GameObject[] exclude = null, bool showNotif = true)
        {
            int objectCount = 0;
            foreach (var obj in createdObjects)
            {
                if (!obj || (exclude != null && Array.IndexOf(exclude, obj) >= 0)) continue;
                PhysNetworking.PublishLegacyCleanup(obj);
                GameObject.Destroy(obj);
                objectCount++;
            }
            if (showNotif)
            {
                NotificationSystem.Instance.ShowNotification(NotificationSystem.NotificationType.Cleanup, $"Cleaned up {objectCount} {(objectCount > 1 ? "objects" : "object")}");
            }

            createdObjects.RemoveAll(obj => !obj);
        }

        public GameObject SpawnObjectWithName(string name, Vector3 position, Quaternion rotation) =>
            SpawnObjectWithName(name, position, rotation, allowApproximateName: true);

        public GameObject SpawnObjectWithName(string name, Vector3 position, Quaternion rotation, bool allowApproximateName)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string wanted = name.Trim();

            var exact = allPrefabs.FirstOrDefault(obj =>
                obj.Prefab != null &&
                obj.Prefab.name.Trim().Equals(wanted, StringComparison.OrdinalIgnoreCase));

            if (exact?.SpawnFunc != null)
                return exact.SpawnFunc(position, rotation);

            string Normalize(string s) =>
                s.Replace("_P", "", StringComparison.OrdinalIgnoreCase)
                 .Replace("Prefab", "", StringComparison.OrdinalIgnoreCase);

            var normalized = allPrefabs.FirstOrDefault(obj =>
                obj.Prefab != null &&
                Normalize(obj.Prefab.name).Trim().Equals(wanted, StringComparison.OrdinalIgnoreCase));

            if (normalized?.SpawnFunc != null)
                return normalized.SpawnFunc(position, rotation);

            if (customSpawnables.TryGetValue(name, out var spawnFunc))
                return spawnFunc.spawnFunction(position, rotation);

            if (allowApproximateName)
            {
                var fuzzy = allPrefabs
                    .Where(obj => obj.Prefab != null)
                    .Select(obj => new
                    {
                        Obj = obj,
                        Distance = obj.Prefab.name.Trim().ComputeDistance(wanted)
                    })
                    .Where(x => x.Distance <= 3)
                    .OrderBy(x => x.Distance)
                    .FirstOrDefault();

                if (fuzzy?.Obj?.SpawnFunc != null)
                {
                    Log.Warn($"SpawnObjectWithName: no '{wanted}'; using the closest name '{fuzzy.Obj.Prefab.name}'.");
                    return fuzzy.Obj.SpawnFunc(position, rotation);
                }
            }

            Log.Warn($"SpawnObjectWithName: No prefab or custom spawnable found for '{wanted}'.");
            return null;
        }

        private Stack<GameObject> undoStack = new Stack<GameObject>();
        private Stack<(string name, Vector3 pos, Quaternion rot)> redoStack = new Stack<(string, Vector3, Quaternion)>();
        public string lastUndo = ""; public Vector3 lastPos; public Quaternion lastRot;

        public void Undo()
        {
            createdObjects.RemoveAll(o => !o); // gibs and the like clean themselves up
            if (createdObjects.Count > 0)
            {
                var last = createdObjects[^1];
                if (last != null)
                {
                    // remember it in case they want it back
                    redoStack.Push((last.name, last.transform.position, last.transform.rotation));

                    lastUndo = last.name;
                    lastPos = last.transform.position;
                    lastRot = last.transform.rotation;

                    // bye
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
                lastUndo = item.name;
                NotificationSystem.Instance.ShowNotification(NotificationSystem.NotificationType.Undo, $"Redid {lastUndo}");
            }
        }

    }
}
