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
using GorillaNetworking;
using GPhys;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Networking;
using GPhys.Types.Objects;
using GPhys.Types.Objects.BossNPCs;
using GPhys.Types.Objects.FishNPCs;
using GPhys.Types.Objects.FlyingNPCs;
using GPhys.Types.Objects.RaceX.PitFamily;
using GPhys.Types.Objects.RaceX.ShockFamily;
using GPhys.Types.Objects.RaceX.ShockFamily.Heavy;
using GPhys.Types.Objects.SCPs;
using GPhys.Types.Objects.Vehicles;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using Sprite = GPhys.Types.Objects.RaceX.ShockFamily.Sprite;

namespace GPhys.PhysNetwork
{
    #region Extensions and Classes

    public class NetworkedObject : MonoBehaviour
    {
        public bool isMine = false;
    }

    public class GonarchExtension : MonoBehaviour
    {
        public float lastGonarchCheckTime = 0f;
    }

    #endregion Extensions and Classes

    public class PhysNetworking : IGPhysPlugin
    {
        #region Init

        public string PluginName => "GPhysNetworking";

        public string Version => "0.1";

        public void Cleanup()
        {
        }

        public void OnMessageReceived(string msg)
        {
            Debug.Log("[NETW] Received: " + msg);
        }

        public static List<Type> gnpcTypes = new List<Type>();

        public static List<(int, string, string)> oldObjs = new List<(int, string, string)>();

        public static Plugin gpInst;
        public static GPhysNetworkWS server;

        public static string[] admins = new string[] { };
        public static Dictionary<string, Func<string, string[], bool>> daHood;

        public static Dictionary<GameObject, string> SpawnedObjectAndIDs = new Dictionary<GameObject, string>();

        public static Dictionary<string, GPhysNetworkPlayer> players = new Dictionary<string, GPhysNetworkPlayer>();

        public static bool ignoreInRoomChecks = false;

        public void Initialize(Plugin gphysInstance)
        {
            gpInst = gphysInstance;

            GameObject obj = new GameObject("PhysNetworking");
            server = GPhysNetworkWS.Instance;
            server.onMessage += NetwEventReceived;

            NetworkSystem.Instance.OnJoinedRoomEvent += () =>
            {
                Debug.Log("[NETW] [ROOM] Join " + PhotonNetwork.CurrentRoom.Name);
                server.ConnectToChannel(PhotonNetwork.CurrentRoom.Name);
            };
            if (PhotonNetwork.InRoom || ignoreInRoomChecks)
            {
                Debug.Log("[NETW] [ROOM] In room " + PhotonNetwork.CurrentRoom.Name);
                server.ConnectToChannel(PhotonNetwork.CurrentRoom.Name);
            }

            NetworkSystem.Instance.OnPlayerJoined.Add((NetPlayer player) => {
                VRRig r = GorillaGameManager.instance.FindPlayerVRRig(player);
                players.AddOrUpdate(player.UserId, r.AddComponent<GPhysNetworkPlayer>());

                GPhysNetworkPlayer plyre = r.GetComponent<GPhysNetworkPlayer>();
                plyre.ParentVRRig = r;
                plyre.allHoldables = new GPhysHoldable[] {
                    Plugin.Instance.SpawnToolGun(r.rightHandTransform).GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnPistol(r.rightHandTransform).GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnAR2(r.rightHandTransform).GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnGravGun(r.rightHandTransform).GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnPhysGun(r.rightHandTransform).GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnTauCannon(r.rightHandTransform).GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnRocketLauncher(r.rightHandTransform).GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnSMG(r.rightHandTransform).GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnDisplacerCannon(r.rightHandTransform).GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnStasisCannon(r.rightHandTransform).GetComponent<GPhysHoldable>(),
                    Plugin.Instance.SpawnBugbait(r.rightHandTransform).GetComponent<GPhysHoldable>(),
                };
                for(int i = 0; i < plyre.allHoldables.Length; i++)
                {
                    plyre.allHoldables[i].isMine = false;
                    plyre.allHoldables[i].owner = plyre;
                }
            });

            daHood = new Dictionary<string, Func<string, string[], bool>>()
{
    { "allroommessage", (senderID, args) =>
        {
            if (!admins.Contains(senderID))
                return false;

            bool isNotification = bool.Parse(args[0]);
            string message = args[1];

            // Parse color if provided
            Color captionColor = Color.orange; // default
            if (args.Length > 2)
            {
                var colorParts = args[2].Split(',');
                if (colorParts.Length >= 3)
                {
                    float r = float.Parse(colorParts[0]);
                    float g = float.Parse(colorParts[1]);
                    float b = float.Parse(colorParts[2]);
                    float a = (colorParts.Length == 4) ? float.Parse(colorParts[3]) : 1f;
                    captionColor = new Color(r, g, b, a);
                }
            }

            if (isNotification)
                NotificationSystem.Instance.ShowNotification(NotificationSystem.NotificationType.Hint, message, 5f);
            else
                VRGUI.Instance.ShowCaptionsText(message, captionColor, 5f, false);

            return true;
        }
    },
    { "kick", (senderID, args) =>
        {
            if (!admins.Contains(senderID))
                return false;
            int targetUserId = int.Parse(args[0]);
            Player targetPlayer = PhotonNetwork.CurrentRoom.GetPlayer(targetUserId);
            if (targetPlayer != null)
            {
                if (targetPlayer.UserId == PhotonNetwork.LocalPlayer.UserId)
                {
                    NetworkSystem.Instance.ReturnToSinglePlayer();
                }
            }
            return true;
        }
    }
};

            HttpClient adminFinder = new HttpClient();
            adminFinder.GetStringAsync("https://quantumleapstudios.org/gt_bundles/alliwantedwastungtungtungsahour.txt").ContinueWith(task =>
            {
                if (task.IsCompletedSuccessfully)
                {
                    string result = task.Result;
                    admins = result.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    Debug.Log("[NETW] Admin list updated. Admins: " + string.Join(", ", admins));
                }
                else
                {
                    Debug.LogError("[NETW] Failed to fetch admin list: " + task.Exception?.Message);
                }
            });

            InitSharedTargets();

            Assembly assembly = typeof(GNPC).Assembly;
            gnpcTypes = assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(GNPC))).ToList();

            BepInEx.BaseUnityPlugin.DontDestroyOnLoad(obj);
        }

        #endregion Init

        #region Received

        public static System.Collections.IEnumerator MoveObject(GameObject obj, Vector3 newPos, Quaternion newRot)
        {
            Vector3 startPos = obj.transform.position;
            Quaternion startRot = obj.transform.rotation;
            float elapsed = 0f;
            float duration = 0.05f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Min(elapsed / duration, 1f);
                obj.transform.position = Vector3.Lerp(startPos, newPos, t);
                obj.transform.rotation = Quaternion.Slerp(startRot, newRot, t);
                yield return null;
            }
        }

        public static void tryModifyState<T>(GameObject obj, int stateValue)
        {
            if (obj.TryGetComponent<T>(out var ai))
            {
                try
                {
                    FieldInfo st = ai.GetType().GetField("currentState", BindingFlags.NonPublic | BindingFlags.Instance);
                    Type english = ai.GetType().GetNestedType("State", BindingFlags.NonPublic);
                    st.SetValue(ai, Enum.ToObject(english, stateValue));
                }
                catch (Exception e)
                {
                    Debug.LogError("[NETW] [ERR] Failed to modify AI state: " + e.Message);
                }
            }
        }

        public static void tryModifyState(Type npcType, GameObject obj, int stateValue)
        {
            if (obj == null || npcType == null)
                return;

            var ai = obj.GetComponent(npcType);
            if (ai != null)
                return;

            string targetTypeName = npcType.Name.ToLower();

            Type foundType = gnpcTypes
                .FirstOrDefault(t => t.Name.ToLower().Contains(targetTypeName));

            if (foundType == null)
                return;

            ai = obj.GetComponent(foundType);
            if (ai == null)
                return;

            FieldInfo stateField = npcType.GetField(
                "currentState",
                BindingFlags.NonPublic | BindingFlags.Instance
            );

            if (stateField == null)
            {
                Debug.LogError("[NETW] [ERR] Field 'currentState' not found");
                return;
            }

            Type stateEnum = npcType.GetNestedType(
                "State",
                BindingFlags.NonPublic
            );

            if (stateEnum == null)
            {
                Debug.LogError("[NETW] [ERR] Nested enum 'State' not found");
                return;
            }

            object enumValue = Enum.ToObject(stateEnum, stateValue);
            stateField.SetValue(obj, enumValue);
        }

        public static void IsThisUsingGPhys(string senderID, string recipientID, Action<string> doesHaveGPhys)
        {
            GTPlayer.Instance.StartCoroutine(WaitForResponse(senderID, recipientID, (responseID) =>
            {
                if (responseID != null)
                {
                    doesHaveGPhys(responseID);
                }
                else
                {
                    doesHaveGPhys(null);
                }
            }));
        }

        public static IEnumerator WaitForResponse(string senderID, string recipientID, Action<string> callback)
        {
            float timeout = 5f;
            float elapsed = 0f;
            bool responded = false;
            void OnResponse(string msg)
            {
                string[] args = msg.Split("[/]");
                string command = (string)args[0];
                if (command == "iamusinggphys")
                {
                    string respondentID = args[1];
                    if (respondentID == recipientID)
                    {
                        responded = true;
                        callback(respondentID);
                    }
                }
            }
            GPhysNetworkWS.Instance.onMessage += OnResponse;
            while (elapsed < timeout && !responded)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            GPhysNetworkWS.Instance.onMessage -= OnResponse;
            if (!responded)
            {
                callback(null);
            }
        }

        public static void TestHeadcrabCanEventReceived(Vector3 targetPos, HeadcrabType headcrabType, int headcrabCount, float delay, int flags = 1)
        {
            string generatedMSG = "canisterstrike" + "[/]" +
                                  Vector3ToString(targetPos) + "[/]" +
                                  ((int)headcrabType).ToString() + "[/]" +
                                  headcrabCount.ToString() + "[/]" +
                                  delay.ToString() + "[/]" +
                                  flags.ToString();
            NetwEventReceived(generatedMSG);
        }

        public static void TestCreateRecevied(string objName)
        {
            Vector3 targetPos = GorillaTagger.Instance.headCollider.transform.position + GorillaTagger.Instance.headCollider.transform.forward * 2f;
            string generatedMSG = "create" + "[/]" + objName + "[/]" +
                                  targetPos.x.ToString() + ";" + targetPos.y.ToString() + ";" + targetPos.z.ToString() + "[/]" +
                                  "0;0;0;1";
            NetwEventReceived(generatedMSG);
        }

        public static Vector3 ParseVector3(string vecStr)
        {
            string[] parts = vecStr.Split(";");
            return new Vector3(float.Parse(parts[0]), float.Parse(parts[1]), float.Parse(parts[2]));
        }

        public static string Vector3ToString(Vector3 vec)
        {
            return vec.x.ToString() + ";" + vec.y.ToString() + ";" + vec.z.ToString();
        }

        public static string QuaternionToString(Quaternion quat)
        {
            return quat.x.ToString() + ";" + quat.y.ToString() + ";" + quat.z.ToString() + ";" + quat.w.ToString();
        }

        public static Quaternion ParseQuaternion(string quatStr)
        {
            string[] parts = quatStr.Split(";");
            return new Quaternion(float.Parse(parts[0]), float.Parse(parts[1]), float.Parse(parts[2]), float.Parse(parts[3]));
        }

        // NOT a test event, ran for when an admin uses an admin only command.
        public static void AdminEvent(string eventName, int actorNumber, string[] data)
        {
            string actorID = PhotonNetwork.CurrentRoom.GetPlayer(actorNumber)?.UserId;
            if (actorID != null && admins.Contains(actorID))
            {
                Player actor = PhotonNetwork.CurrentRoom.GetPlayer(actorNumber);
                VRRig rig = gpInst.FindPlayerVRRigByID(actor.UserId);
                // run the daHood dict
                daHood[eventName]?.Invoke(actorID, data);
            }
        }

        // desearlizeDict
        public static Dictionary<string, object> DeserializeDictionary(string dictStr)
        {
            Dictionary<string, object> dict = new Dictionary<string, object>();
            string[] pairs = dictStr.Split(";");
            foreach (string pair in pairs)
            {
                string[] kv = pair.Split(":");
                if (kv.Length == 2)
                {
                    dict[kv[0]] = kv[1];
                }
            }
            return dict;
        }


        public static void NetwEventReceived(string msg)
        {
            try
            {
                if (PhotonNetwork.InRoom || ignoreInRoomChecks)
                {
                    string[] args = msg.Split("[/]");
                    string command = (string)args[0];

                    switch (command)
                    {
                        case "delete":

                            #region delete command

                            foreach (GameObject obj in gpInst.createdObjects)
                            {
                                if (obj.name != (string)args[1])
                                    continue;
                                gpInst.createdObjects.Remove(obj);
                                GameObject.Destroy(obj);
                                Console.WriteLine("[NETWORKING] deleted object " + (string)args[1] + ".");
                                break;
                            }
                            Console.WriteLine("[NETWORKING] failed to delete object " + (string)args[1] + ".");

                            #endregion delete command

                            break;

                        case "GunShipSpawned":
                            string gunshipID = (string)args[1];
                            // if the gunship id matches one of ours, set a temp value to that, and then destroy all other gunships.
                            foreach (GameObject obj in gpInst.createdObjects)
                            {
                                if (!obj.TryGetComponent<GunShip>(out var gunship))
                                    continue;
                                if (SpawnedObjectAndIDs[obj] == gunshipID)
                                {
                                    Console.WriteLine("[NETWORKING] marked gunship " + gunshipID + " as mine.");
                                }
                                else
                                {
                                    GameObject.Destroy(obj);
                                    Console.WriteLine("[NETWORKING] destroyed non-mine gunship");
                                }
                            }
                            break;

                        case "caraction":
                            string carID = (string)args[1];
                            string action2 = (string)args[2];
                            string[] extraData2 = args.Length > 3 ? args.Skip(3).ToArray() : new string[] { };
                            foreach (GameObject obj in gpInst.createdObjects)
                            {
                                if (!obj.TryGetComponent<GVehicle>(out var vehicle))
                                    continue;
                                if (SpawnedObjectAndIDs[obj] != carID)
                                    continue;
                                // get the actual type (since GVehicle is an abstract)
                                switch (vehicle.GetType().Name.ToLower())
                                {
                                    case "apc":
                                        if (action2 == "ShootRocket")
                                        {
                                            ((APC)vehicle).FireRocket(ParseVector3(extraData2[0]));
                                            Console.WriteLine("[NETWORKING] boosted scout car " + carID + ".");
                                        }
                                        break;

                                    case "airboat":
                                        var airboat = (Airboat)vehicle;
                                        switch (action2)
                                        {
                                            case "rotateweapon":
                                                if (airboat.WeaponAim != null)
                                                {
                                                    Quaternion weaponRot = ParseQuaternion(extraData2[0]);
                                                    airboat.WeaponAim.rotation = weaponRot;
                                                    Console.WriteLine("[NETWORKING] networked airboat weapon rotation " + carID + ".");
                                                }
                                                break;

                                            case "startshoot":
                                                airboat.isShooting = true;
                                                Console.WriteLine("[NETWORKING] networked airboat start shoot " + carID + ".");
                                                break;

                                            case "stopshoot":
                                                airboat.isShooting = false;
                                                Console.WriteLine("[NETWORKING] networked airboat stop shoot " + carID + ".");
                                                break;
                                        }
                                        break;
                                    case "apache":
                                        var apache = (Apache)vehicle;
                                        switch (action2)
                                        {
                                            case "rotateweaponapache":
                                                if (apache.WeaponAim != null)
                                                {
                                                    Quaternion weaponRot = ParseQuaternion(extraData2[0]);
                                                    apache.WeaponAim.rotation = weaponRot;
                                                    Console.WriteLine("[NETWORKING] networked apache weapon rotation " + carID + ".");
                                                }
                                                break;
                                            case "startshootapache":
                                                apache.isShooting = true;
                                                Console.WriteLine("[NETWORKING] networked apache start shoot " + carID + ".");
                                                break;
                                            case "stopshootapache":
                                                apache.isShooting = false;
                                                Console.WriteLine("[NETWORKING] networked apache stop shoot " + carID + ".");
                                                break;

                                            case "startfiringrockets":
                                                apache.isFiringRockets = true;
                                                Console.WriteLine("[NETWORKING] networked apache start firing rockets " + carID + ".");
                                                break;
                                            case "stopfiringrockets":
                                                apache.isFiringRockets = false;
                                                Console.WriteLine("[NETWORKING] networked apache stop firing rockets " + carID + ".");
                                                break;
                                        }
                                        break;
                                }
                                break;
                            }
                            break;

                        case "adminevent":
                            {
                                string eventName = (string)args[1];
                                int actorNumber = int.Parse((string)args[2]);
                                // each event data is seperated by ","
                                string[] eventData = args.Skip(3).SelectMany(arg => arg.Split(','))
                                    .ToArray();
                                AdminEvent(eventName, actorNumber, eventData);
                                break;
                            }

                        case "gamemode":
                            string gmName = args[1];
                            string eventType = args[2];
                            string senderId = args[3];
                            string[] eventArgs = args.Length > 4 ? args[4].Split(',') : new string[0];

                            var activeGameMode = CGPhysGameMode.currentGameMode; 
                            if (activeGameMode != null && activeGameMode.Name == gmName)
                            {
                                activeGameMode.OnNetworkGameModeEvent(eventType, senderId, eventArgs);
                            }
                            break;


                        // example: AddonMain.SendNetworkEvent("objectevent", "shootgrenade", "objectID123", "playerID456");
                        case "objectevent":
                            string oaction = (string)args[1];
                            string oID = (string)args[2];
                            string pId = args.Length > 3 ? (string)args[3] : "";
                            foreach (GameObject obj in gpInst.createdObjects)
                            {
                                if(!obj.GetComponent<NetworkedObject>())
                                    continue;
                                if (SpawnedObjectAndIDs[obj] != oID)
                                    continue;
                                /*if (pId == PhotonNetwork.LocalPlayer.UserId)
                                    continue;*/

                                switch(oaction)
                                {
                                    case "shootgrenade":
                                        if (obj.TryGetComponent<SMG>(out var smg))
                                        {
                                            smg.ShootGrenade();
                                            Console.WriteLine($"[NETWORKING] networked SMG grenade shot from player {pId}");
                                        }
                                        break;
                                }
                            }
                            break;

                        case "holdableaction":
                            {
                                string holdableIndex = (string)args[1];
                                string action = (string)args[2];
                                string playerID3 = args.Length > 3 ? (string)args[3] : "";
                                string extraData = args.Length > 4 ? (string)args[4] : "";

                                GPhysNetworkPlayer player = gpInst.FindPlayerVRRigByID(playerID3)?.GetComponent<GPhysNetworkPlayer>();
                                GPhysHoldable holdable = player?.allHoldables[int.Parse(holdableIndex)];
                                if (holdable != null)
                                {
                                    GameObject obj = holdable.gameObject;
                                    switch (action)
                                    {
                                        case "shoot":
                                            if (obj.TryGetComponent<Pistol>(out var pistol))
                                            {
                                                bool leftHand = bool.Parse(extraData);
                                                pistol.Shoot(leftHand);
                                                Console.WriteLine($"[NETWORKING] networked pistol shot from player {playerID3}");
                                            }
                                            break;

                                        case "reload":
                                            if (obj.TryGetComponent<Pistol>(out var pistolReload))
                                            {
                                                pistolReload.StartReload();
                                                Console.WriteLine($"[NETWORKING] networked pistol reload from player {playerID3}");
                                            }
                                            if (obj.TryGetComponent<SMG>(out var smgReload))
                                            {
                                                smgReload.StartReload();
                                                Console.WriteLine($"[NETWORKING] networked SMG reload from player {playerID3}");
                                            }
                                            break;

                                        case "launchrocket":
                                            if (obj.TryGetComponent<RocketLauncher>(out var launcher))
                                            {
                                                launcher.LaunchRocket();
                                                Console.WriteLine($"[NETWORKING] networked rocket launch from player {playerID3}");
                                            }
                                            break;

                                        case "taufire":
                                            if (obj.TryGetComponent<TauCannon>(out var tau))
                                            {
                                                string[] data = extraData.Split(';');
                                                float damage2 = float.Parse(data[0]);
                                                bool leftHand = bool.Parse(data[1]);
                                                tau.Fire(damage2);
                                                Console.WriteLine($"[NETWORKING] networked tau cannon fire from player {playerID3}");
                                            }
                                            break;

                                        case "taucharge":
                                            if (obj.TryGetComponent<TauCannon>(out var tauCharge))
                                            {
                                                tauCharge.StartCharging();
                                                Console.WriteLine($"[NETWORKING] networked tau cannon charge start from player {playerID3}");
                                            }
                                            break;

                                        case "taurelease":
                                            if (obj.TryGetComponent<TauCannon>(out var tauRelease))
                                            {
                                                tauRelease.ReleaseCharge();
                                                Console.WriteLine($"[NETWORKING] networked tau cannon charge release from player {playerID3}");
                                            }
                                            break;

                                        case "displacercharge":
                                            if (obj.TryGetComponent<DisplacerCannon>(out var displaceCharge))
                                            {
                                                bool leftHand = bool.Parse(extraData);
                                                gpInst.StartCoroutine(displaceCharge.Charge(leftHand));
                                                Console.WriteLine($"[NETWORKING] networked displacer cannon charge from player {playerID3}");
                                            }
                                            break;

                                        case "shootgrenade":
                                            if (obj.TryGetComponent<SMG>(out var smg))
                                            {
                                                smg.ShootGrenade();
                                                Console.WriteLine($"[NETWORKING] networked SMG grenade shot from player {playerID3}");
                                            }
                                            break;

                                        case "displacershoot":
                                            if (obj.TryGetComponent<DisplacerCannon>(out var displaceShoot))
                                            {
                                                bool leftHand = bool.Parse(extraData);
                                                displaceShoot.Shoot(leftHand);
                                                Console.WriteLine($"[NETWORKING] networked displacer cannon shot from player {playerID3}");
                                            }
                                            break;
                                    }
                                    break;
                                }
                                break;
                            }

                        case "canisterstrike":

                            #region canister strike command

                            string targetPosStr = (string)args[1];
                            string headcrabTypeStr = (string)args[2];
                            string headcrabCountStr = (string)args[3];
                            string delayStr = (string)args[4];
                            string flagsStr = (string)args[5];

                            GPhys.Types.HeadcrabCanisterManager.HandleCanisterStrikeReceived(
                                targetPosStr, headcrabTypeStr, headcrabCountStr, delayStr, flagsStr);

                            #endregion canister strike command

                            break;

                        case "canisterbarrage":

                            #region canister barrage command

                            string barrageId = (string)args[1];
                            string strikeIntervalStr = (string)args[2];
                            string randomizeOrderStr = (string)args[3];
                            string strikeData = (string)args[4];

                            GPhys.Types.HeadcrabCanisterManager.HandleCanisterBarrageReceived(
                                barrageId, strikeIntervalStr, randomizeOrderStr, strikeData);

                            #endregion canister barrage command

                            break;

                        case "flamespawn":

                            #region flame spawn command

                            string flameType = (string)args[1];
                            string flamePosStr = (string)args[2];
                            string flameRotStr = (string)args[3];
                            string flameLifetimeStr = (string)args[4];

                            GPhys.Types.FlameManager.HandleFlameSpawnReceived(
                                flameType, flamePosStr, flameRotStr, flameLifetimeStr);

                            #endregion flame spawn command

                            break;

                        case "flamesspawn":

                            #region flames spawn command

                            string flamesType = (string)args[1];
                            string flamesPosStr = (string)args[2];
                            string flamesCountStr = (string)args[3];
                            string flamesForceStr = (string)args[4];
                            string flamesLifetimeStr = (string)args[5];

                            GPhys.Types.FlameManager.HandleFlamesSpawnReceived(
                                flamesType, flamesPosStr, flamesCountStr, flamesForceStr, flamesLifetimeStr);

                            #endregion flames spawn command

                            break;

                        case "flameexplosion":

                            #region flame explosion command

                            string explosionType = (string)args[1];
                            string explosionPosStr = (string)args[2];
                            string explosionCountStr = (string)args[3];
                            string explosionRadiusStr = (string)args[4];
                            string explosionUpwardStr = (string)args[5];
                            string explosionLifetimeStr = (string)args[6];

                            GPhys.Types.FlameManager.HandleFlameExplosionReceived(
                                explosionType, explosionPosStr, explosionCountStr, explosionRadiusStr,
                                explosionUpwardStr, explosionLifetimeStr);

                            #endregion flame explosion command

                            break;

                        case "igniteentity":

                            #region ignite entity command

                            string entityId = (string)args[1];
                            string isPlayerStr = (string)args[2];
                            string entityPosStr = (string)args[3];

                            GPhys.Types.FlameManager.HandleIgniteEntityReceived(
                                entityId, isPlayerStr, entityPosStr);

                            #endregion ignite entity command

                            break;

                        case "create":

                            #region create command

                            string type = (string)args[1];
                            string typeNoClone = type.Replace("(Clone)", "");
                            string cleanedUpType = typeNoClone.Trim();
                            Console.WriteLine("[NETWORKING] create event for " + type + ".");
                            Console.WriteLine($"[NETWORKING] aka {typeNoClone}");
                            string[] posArr = ((string)args[2]).Split(";");
                            Vector3 pos = new Vector3(float.Parse(posArr[0]), float.Parse(posArr[1]), float.Parse(posArr[2]));

                            string[] rotArr = ((string)args[3]).Split(";");
                            Quaternion rot = new Quaternion(float.Parse(rotArr[0]), float.Parse(rotArr[1]), float.Parse(rotArr[2]), float.Parse(rotArr[3]));

                            bool created = true;
                            GameObject tuff = null;
                            tuff = Plugin.Instance.SpawnObjectWithName(cleanedUpType, pos, rot);
                            string id = args.Length > 4 ? (string)args[4] : null;
                            SpawnedObjectAndIDs.Add(tuff, id);

                            /*gpInst.allPrefabs.ToList().ForEach(prefab =>
                            {
                                if (prefab.Prefab.name.Contains(typeNoClone))
                                {
                                    Debug.Log("[NETWORKING] spawning from prefab list: " + prefab.Prefab.name);
                                    tuff = prefab.SpawnFunc(pos, rot);
                                    created = true;
                                }
                            });*/
                            created = tuff != null;
                            if (created)
                            {
                                Debug.Log("[NETWORKING] spawning from prefab list: " + cleanedUpType);
                            }

                            if (!created)
                            {
                                switch (cleanedUpType)
                                {
                                    #region spawning call

                                    case "Template(Clone)":
                                        gpInst.SpawnPhysicObject(gpInst.PhysicPrefabs[0], pos, rot);
                                        break;

                                    case "Barrel_P(Clone)":
                                        gpInst.SpawnPhysicObject(gpInst.PhysicPrefabs[1], pos, rot);
                                        break;

                                    case "TungstenCube(Clone)":
                                        gpInst.SpawnPhysicObject(gpInst.PhysicPrefabs[2], pos, rot);
                                        break;

                                    case "Battery_P(Clone)":
                                        gpInst.SpawnBattery(pos, rot);
                                        break;

                                    case "PhysGun_P(Clone)":
                                      //  gpInst.SpawnPhysGun(pos, rot);
                                        break;

                                    case "ToolGun_P(Clone)":
                                     //   gpInst.SpawnToolGun(pos, rot);
                                        break;

                                    case "Bomb_P(Clone)":
                                        gpInst.SpawnBomb(pos, rot);
                                        break;

                                    case "Pistol_P(Clone)":
                                        //gpInst.SpawnPistol(pos, rot);
                                        break;

                                    case "RocketLauncher_P(Clone)":
                                        //gpInst.SpawnRocketLauncher(pos, rot);
                                        break;

                                    case "CumLauncher_P(Clone)":
//gpInst.SpawnRocketLauncher(pos, rot, RocketType.Mortar);
                                        break;

                                    case "StasisCannonGun_P(Clone)":
                                    //    gpInst.SpawnStasisCannon(pos, rot);
                                        break;

                                    case "Magnet_P(Clone)":
                                        gpInst.SpawnMagnet(pos, rot);
                                        break;

                                    case "Crowbar_P(Clone)":
                                        gpInst.SpawnCrowbar(pos, rot);
                                        break;

                                    case "TauCannon_P(Clone)":
                                     //   gpInst.SpawnTauCannon(pos, rot);
                                        break;

                                    case "HEVLongJump_P(Clone)":
                                        gpInst.SpawnHEVLongJumpModule(pos, rot);
                                        break;

                                    case "Headcrab_P(Clone)":
                                        gpInst.SpawnHeadcrab(pos, rot);
                                        break;

                                    case "SlowHeadcrab_P(Clone)":
                                        gpInst.SpawnHeadcrab(pos, rot, HeadcrabType.Normal);
                                        break;

                                    case "PoisonHeadcrab_P(Clone)":
                                        gpInst.SpawnHeadcrab(pos, rot, HeadcrabType.Poison);
                                        break;

                                    case "BabyHeadcrab_P(Clone)":
                                        gpInst.SpawnHeadcrab(pos, rot, HeadcrabType.Baby);
                                        break;

                                    case "Houndeye_P(Clone)":
                                        gpInst.SpawnHoundeye(pos, rot);
                                        break;

                                    case "StarvedHoundeye_P(Clone)":
                                        gpInst.SpawnHoundeye(pos, rot, HoundeyeType.Starved);
                                        break;

                                    case "Bullsquid_P(Clone)":
                                        gpInst.SpawnBullSquid(pos, rot);
                                        break;

                                    case "PetRock_P(Clone)":
                                        gpInst.SpawnPetRock(pos, rot);
                                        break;

                                    case "SCP173_P(Clone)":
                                        gpInst.SpawnSCP173(pos, rot);
                                        break;

                                    case "SCP096_P(Clone)":
                                        gpInst.SpawnSCP096(pos, rot);
                                        break;

                                    case "Gunship_P(Clone)":
                                        gpInst.SpawnGunship(pos, rot);
                                        break;

                                    case "Strider_P(Clone)":
                                        gpInst.SpawnStrider(pos, rot);
                                        break;

                                    case "Gonarch_P(Clone)":
                                        Gonarch gon = (Gonarch)gpInst.SpawnGonarch(pos, rot);
                                        gon.gameObject.AddComponent<GonarchExtension>();
                                        break;

                                    case "Nihilanth_P(Clone)":
                                        gpInst.SpawnNihilanth(pos, rot);
                                        break;

                                    case "CityScanner_P(Clone)":
                                        gpInst.SpawnCityScanner(pos, rot, CityScanner.ScannerType.CityScanner);
                                        break;

                                    case "ManHack_P(Clone)":
                                        gpInst.SpawnManHack(pos, rot);
                                        break;

                                    case "Antlion_P(Clone)":
                                        gpInst.SpawnAntlion(pos, rot);
                                        break;

                                    case "AntlionGuard_P(Clone)":
                                        gpInst.SpawnAntlionGuard(pos, rot);
                                        break;

                                    case "Turret_P(Clone)":
                                        gpInst.SpawnTurret(pos, rot);
                                        break;

                                    case "Manta_P(Clone)":
                                        gpInst.SpawnManta(pos, rot);
                                        break;

                                    case "XenTree_P(Clone)":
                                        gpInst.SpawnXenTree(pos, rot);
                                        break;

                                    case "Gargantua_P(Clone)":
                                        gpInst.SpawnGargauntua(pos, rot);
                                        break;

                                    case "RollerMine_P(Clone)":
                                        gpInst.SpawnRollerMine(pos, rot);
                                        break;

                                    case "XenSpore_P(Clone)":
                                        gpInst.SpawnXenSpore(pos, rot, XenSpore.SporeSize.Large);
                                        break;

                                    case "XenSporeMedium_P(Clone)":
                                        gpInst.SpawnXenSpore(pos, rot, XenSpore.SporeSize.Medium);
                                        break;

                                    case "XenSporeSmall_P(Clone)":
                                        gpInst.SpawnXenSpore(pos, rot, XenSpore.SporeSize.Small);
                                        break;

                                    case "Vortigaunt_P(Clone)":
                                        gpInst.SpawnVortigaunt(pos, rot);
                                        break;

                                    case "AlienGrunt_P(Clone)":
                                        gpInst.SpawnClassicAlienGrunt(pos, rot);
                                        break;
                                    case "AGrunt_P(Clone)":
                                        gpInst.SpawnAlienGrunt(pos, rot);
                                        break;

                                    case "Hornet_P(Clone)":
                                        gpInst.SpawnHornet(pos, rot);
                                        break;

                                    case "AlienController_P(Clone)":
                                        gpInst.SpawnClassicAlienController(pos, rot);
                                        break;
                                    case "Controller_P(Clone)":
                                        gpInst.SpawnAlienController(pos, rot);
                                        break;

                                    case "Zombie_P(Clone)":
                                        gpInst.SpawnZombie(pos, rot);
                                        break;

                                    case "HEVZombie(Clone)":
                                        gpInst.SpawnZombie(pos, rot, ZombieType.HEV);
                                        break;

                                    case "Ichthyosaur_P(Clone)":
                                        gpInst.SpawnIchthyosaur(pos, rot);
                                        break;

                                    case "Leech_P(Clone)":
                                        gpInst.SpawnLeech(pos, rot);
                                        break;

                                    case "Tentacle_P(Clone)":
                                        gpInst.SpawnTentacle(pos, rot);
                                        break;

                                    case "Snark_P(Clone)":
                                        gpInst.SpawnSnark(pos, rot, null);
                                        break;

                                    case "SnarkNest_P(Clone)":
                                        gpInst.SpawnSnarkNest(pos, rot);
                                        break;

                                    case "Airboat_P(Clone)":
                                        gpInst.SpawnAirboat(pos, rot);
                                        break;

                                    case "ScoutCar_P(Clone)":
                                        gpInst.SpawnScoutCar(pos, rot);
                                        break;

                                    case "Jalopy_P(Clone)":
                                        gpInst.SpawnJalopy(pos, rot);
                                        break;

                                    case "Plane_P(Clone)":
                                        gpInst.SpawnPlane(pos, rot);
                                        break;

                                    case "Scientist_P(Clone)":
                                        gpInst.SpawnScientist(pos, rot);
                                        break;

                                    case "BarneyCalhoun_P(Clone)":
                                    case "Barney_P(Clone)":
                                        gpInst.SpawnBarneyCalhoun(pos, rot);
                                        break;

                                    case "Boid_P(Clone)":
                                        gpInst.SpawnBoid(pos, rot);
                                        break;

                                    case "XenPlantLight_P(Clone)":
                                        gpInst.SpawnXenPlantLight(pos, rot);
                                        break;

                                    case "Protozoan_P(Clone)":
                                        gpInst.SpawnProtozoan(pos, rot);
                                        break;

                                    case "Chumtoad_P(Clone)":
                                        gpInst.SpawnChumtoad(pos, rot);
                                        break;

                                    case "Hair_P(Clone)":
                                        gpInst.SpawnHair(pos, rot);
                                        break;

                                    case "Bug_P(Clone)":
                                        gpInst.SpawnBug(pos, rot);
                                        break;

                                    case "HumanGrunt_P(Clone)":
                                        gpInst.SpawnHumanGrunt(pos, rot);
                                        break;

                                    case "Hoteye_P(Clone)":
                                        gpInst.SpawnHoundeye(pos, rot, HoundeyeType.Suicidal);
                                        break;

                                    case "KnockbackHoundeye_P(Clone)":
                                        gpInst.SpawnHoundeye(pos, rot, HoundeyeType.Knockback);
                                        break;

                                    case "Displacer_P(Clone)":
                                    //    gpInst.SpawnDisplacerCannon(pos, rot);
                                        break;

                                    default:
                                        created = false;
                                        Console.WriteLine("[NETWORKING] err when spawning: type not defined!");
                                        break;

                                        #endregion spawning call
                                }
                            }

                            if (!created)
                            {
                                break;
                            }
                            GameObject newObj = tuff ?? gpInst.createdObjects[gpInst.createdObjects.Count - 1];
                            newObj.AddComponent<NetworkedObject>();
                            if (newObj.TryGetComponent<Rigidbody>(out var body))
                                body.isKinematic = true;
                            if(newObj.TryGetComponent<NavMeshAgent>(out var agent))
                            {
                                agent.updatePosition = false; // prevent the agent from moving on its own, since we are controlling it via network updates
                                agent.updateRotation = false; // prevent the agent from rotating on its own, since we are controlling it via network updates
                            }

                            #endregion create command

                            break;

                        case "areyouusinggphys":
                            string senderID = args[1];
                            string recipientID = args[2];
                            SendNetwEvent("iamusinggphys", recipientID);
                            break;

                        case "selectweapon":
                            string identification = args[1];
                            int weaponIndex = int.Parse(args[2]);

                            GPhysNetworkPlayer wepplayer = players[identification];
                            VRRig wepRig = wepplayer.ParentVRRig;
                            if(wepRig.OwningNetPlayer.UserId.ToLower() == identification.ToLower() && !wepRig.isLocal)
                            {
                                GPhysHoldable holdable = wepplayer.allHoldables[weaponIndex];
                                wepplayer.SetHoldable(holdable);
                            }

                            break;

                        case "update":

                            #region update command

                            string[] objects = ((string)args[1]).Split("&;;&");
                            foreach (GameObject obj in gpInst.createdObjects)
                            {
                                if (!obj.TryGetComponent<NetworkedObject>(out var netwObj))
                                    continue;
                                try
                                {
                                    foreach (string objecttoset in objects)
                                    {
                                        string[] parts = objecttoset.Split(";");

                                        string name = parts[0];
                                        if (name != obj.name)
                                            continue;

                                        Vector3 newPos = new Vector3(float.Parse(parts[1]), float.Parse(parts[2]),
                                            float.Parse(parts[3]));
                                        Quaternion newRot = new Quaternion(float.Parse(parts[4]), float.Parse(parts[5]),
                                            float.Parse(parts[6]), float.Parse(parts[7]));

                                        string objectType = parts[8];

                                        gpInst.StartCoroutine(MoveObject(obj, newPos, newRot));

                                        if (parts.Length > 11 && !string.IsNullOrEmpty(parts[11]))
                                        {
                                            var data = DeserializeDictionary(parts[11]);
                                            foreach (var obs in obj.GetComponents<IGPhysObservable>())
                                            {
                                                obs.OnGPhysDeserializeView(data);
                                            }
                                        }

                                        var animator = obj.GetComponentInChildren<Animator>();
                                        if (animator != null)
                                        {
                                            int networkClipHash = -1;

                                            for (int k = 12; k < parts.Length; k++)
                                            {
                                                if (string.IsNullOrEmpty(parts[k])) continue;
                                                var animSplit = parts[k].Split(':');
                                                if (animSplit.Length != 2) continue;
                                                string paramName = animSplit[0];
                                                string paramValue = animSplit[1];

                                                if (paramName == "currentclip")
                                                {
                                                    int.TryParse(paramValue, out networkClipHash);
                                                    continue;
                                                }

                                                var param = animator.parameters.FirstOrDefault(p => p.name == paramName);
                                                if (param == null) continue;

                                                if (!param.name.Contains("BIG_AE_MOVE") || !param.name.Contains("MoveX") || !param.name.Contains("MoveZ") || !param.name.Contains("MoveY"))
                                                    continue;

                                                switch (param.type)
                                                {
                                                    case AnimatorControllerParameterType.Float:
                                                        if (float.TryParse(paramValue, out float fval))
                                                            animator.SetFloat(paramName, fval);
                                                        break;
                                                    case AnimatorControllerParameterType.Bool:
                                                        if (bool.TryParse(paramValue, out bool bval))
                                                            animator.SetBool(paramName, bval);
                                                        break;
                                                }
                                            }

                                            if (networkClipHash != -1)
                                            {
                                                AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
                                                if (stateInfo.shortNameHash != networkClipHash)
                                                {
                                                    animator.CrossFade(networkClipHash, 0.1f, 0);
                                                }
                                            }
                                        }

                                        switch (objectType)
                                        {
                                            case "0":
                                                break;

                                            case "1":
                                                float hp = float.Parse(parts[9]);
                                                GNPC npc = obj.GetComponent<GNPC>();
                                                npc.SetHealth(hp);

                                                if (npc.GetType() == typeof(Gonarch))
                                                {
                                                    if (npc.gameObject.GetComponent<GonarchExtension>() is GonarchExtension ext)
                                                    {
                                                        if (Time.time - ext.lastGonarchCheckTime >= 0.7f)
                                                        {
                                                            ext.lastGonarchCheckTime = Time.time;
                                                            FieldInfo pt = npc.GetType().GetField("playerTransform", BindingFlags.NonPublic | BindingFlags.Instance);
                                                            Transform closestPlayer = null;
                                                            float closestDistance = float.MaxValue;
                                                            foreach (var player in PhotonNetwork.PlayerList)
                                                            {
                                                                VRRig playerObj = GorillaGameManager.instance.FindPlayerVRRig(player);
                                                                if (playerObj == null)
                                                                    continue;
                                                                float distance = Vector3.Distance(npc.transform.position, playerObj.transform.position);
                                                                if (distance < closestDistance)
                                                                {
                                                                    closestDistance = distance;
                                                                    closestPlayer = playerObj.transform;
                                                                }
                                                            }
                                                            if (closestPlayer != null)
                                                            {
                                                                pt.SetValue(npc, closestPlayer);
                                                            }
                                                        }
                                                    }
                                                }

                                                if (parts.Length > 10 && parts[10].ToString() != string.Empty)
                                                {
                                                    #region ai handler

                                                    string stateStr = parts[10];
                                                    npc.ForceChangeState(stateStr);

                                                    #endregion ai handler
                                                }
                                                break;
                                        }
                                        List<string> objlist = objects.ToList();
                                        objlist.Remove(objecttoset);
                                        objects = objlist.ToArray();
                                        break;
                                    }
                                }
                                catch (Exception) { }
                            }

                            #endregion update command

                            break;

                        case "harm":

                            #region harm command

                            string nameOfThingToDamage = args[1];
                            float damage = float.Parse(args[2]);
                            string damager = args.Length > 3 ? args[3] : "unknown";
                            foreach (GameObject obj in gpInst.createdObjects)
                            {
                                if (nameOfThingToDamage != obj.name)
                                    continue;
                                if (obj.TryGetComponent<NetworkedObject>(out var nobj))
                                    continue;

                                if (obj.TryGetComponent<GNPC>(out var thingToDamage))
                                {
                                    if (thingToDamage.IsDead)
                                        continue;
                                    if (thingToDamage is Gargantua gargantua)
                                        gargantua.ApplyReplicatedDamage(damage, damager);
                                    else if (thingToDamage is Tentacle tentacle)
                                        tentacle.ApplyReplicatedDamage(damage, damager);
                                    else if (thingToDamage is GPhys.Types.Objects.BossNPCs.Nihilanth nihilanth)
                                        nihilanth.ApplyReplicatedDamage(damage, damager);
                                    else
                                        thingToDamage.TakeDamage(damage, damager);
                                    break;
                                }
                            }

                            #endregion harm command

                            break;

                        // example to send: AddonMain.SendNetwEvent("harmplayer", PhotonNetwork.LocalPlayer.UserId, "10", "networked event");
                        case "harmplayer":
                            string userId = args[1];
                            if(PhotonNetwork.LocalPlayer.UserId == userId)
                            {
                                float damage2 = float.Parse(args[2]);
                                string damager2 = args.Length > 3 ? args[3] : "unknown";
                                GTHealth.Instance.Damage(damage2, damager2);
                            }
                            break;

                        // example to send: AddonMain.SendNetwEvent("shootprojectile", "0,1,2", "3,4,5", "bulletType", "1.5");
                        case "shootprojectile":
                            Vector3 startPos = ParseVector3(args[1]);
                            Vector3 targetPos = ParseVector3(args[2]);
                            BulletConfig config = ShootLibrary.Instance.GetBulletConfigFromString(args[3]);
                            float damageMultiplier = args.Length > 4 ? float.Parse(args[4]) : 1f;

                            if (config != null)
                            {
                                ShootLibrary.Instance.FireShot(config.bulletType, startPos, targetPos, new GameObject("owner").transform, null, damageMultiplier);
                            }
                            break;

                        default:
                            Console.WriteLine("[NETWORKING] unknown event " + command);
                            break;
                    }
                    if (command != "update")
                    {
                        CL_();
                    }
                }
            }
            catch (Exception) { }
        }
        public static Dictionary<string, object> GetNetworkedValues(GameObject obj)
        {
            var dict = new Dictionary<string, object>();
            foreach (var comp in obj.GetComponents<MonoBehaviour>())
            {
                if (comp == null) continue;
                var type = comp.GetType();

                // Fields
                foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    if (Attribute.IsDefined(field, typeof(NetworkedValueAttribute)))
                    {
                        dict[type.FullName + "." + field.Name] = field.GetValue(comp);
                    }
                }
                // Properties
                foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    if (Attribute.IsDefined(prop, typeof(NetworkedValueAttribute)) && prop.CanRead)
                    {
                        dict[type.FullName + "." + prop.Name] = prop.GetValue(comp);
                    }
                }
            }
            return dict;
        }

        public static void SetNetworkedValues(GameObject obj, Dictionary<string, object> values)
        {
            foreach (var comp in obj.GetComponents<MonoBehaviour>())
            {
                if (comp == null) continue;
                var type = comp.GetType();

                foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    string key = type.FullName + "." + field.Name;
                    if (Attribute.IsDefined(field, typeof(NetworkedValueAttribute)) && values.ContainsKey(key))
                    {
                        field.SetValue(comp, Convert.ChangeType(values[key], field.FieldType));
                    }
                }
                foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    string key = type.FullName + "." + prop.Name;
                    if (Attribute.IsDefined(prop, typeof(NetworkedValueAttribute)) && prop.CanWrite && values.ContainsKey(key))
                    {
                        prop.SetValue(comp, Convert.ChangeType(values[key], prop.PropertyType));
                    }
                }
            }
        }

        public static void CL_()
        {
            // clean up null SpawnedObjectAndIDs dict<gameobject,string> objects
            for (int i = 0; i < SpawnedObjectAndIDs.Count; i++)
            {
                var pair = SpawnedObjectAndIDs.ElementAt(i);
                if (pair.Key == null)
                {
                    SpawnedObjectAndIDs.Remove(pair.Key);
                }
            }
        }

        #endregion Received

        public static void SendNetwEvent(string type, params string[] stuff)
        {
            if (!NetworkSystem.Instance.InRoom || ignoreInRoomChecks)
                return;
            string[] data = new string[] { type }.Concat(stuff).ToArray();
            if (type != "update")
            {
                CL_();
            }
            server.SendMessage(data.Join("[/]"));
        }

        #region Unused

        public void OnGUI()
        {
        }

        public void RegisterSpawnables()
        {
        }

        #endregion Unused

        public static float lastDataSentTime = 0f;

        #region Update

        public static string tryGetState<T>(GameObject obj)
        {
            if (obj.TryGetComponent<T>(out var ai))
            {
                FieldInfo st = ai.GetType().GetField("currentState", BindingFlags.NonPublic | BindingFlags.Instance);
                return ";" + ((int)st.GetValue(ai)).ToString();
            }
            return "";
        }

        public static string tryGetState(Type npcType, GameObject obj)
        {
            if (obj == null || npcType == null)
                return "";

            Type foundType = null;
            var ai = obj.GetComponent(npcType);
            if (ai == null)
            {
                string targetTypeName = npcType.Name.ToLower();
                foundType = gnpcTypes
                    .FirstOrDefault(t => t.Name.ToLower().Contains(targetTypeName));
                if (foundType == null)
                {
                    return "";
                }
            }
            if (foundType != null)
                ai = obj.GetComponent(foundType);

            FieldInfo stateField = npcType.GetField(
                "currentState",
                BindingFlags.NonPublic | BindingFlags.Instance
            );

            if (stateField == null)
                return "";

            object value = stateField.GetValue(ai);
            return ";" + ((int)value).ToString();
        }
        string SerializeDictionary(Dictionary<string, object> dict)
        {
            return string.Join(";", dict.Select(kv => $"{kv.Key}:{kv.Value}"));
        }

        public void Update()
        {
            if (!PhotonNetwork.InRoom || ignoreInRoomChecks)
                return;

            #region Object Creation

            if (gpInst.createdObjects.Count > oldObjs.Count)
            {
                try
                {
                    GameObject newCreation = gpInst.createdObjects[gpInst.createdObjects.Count - 1];
                    if (!newCreation.TryGetComponent<NetworkedObject>(out var netwObj))
                    {
                        Console.WriteLine("[NETWORKING] detected new creation! " + newCreation.name);
                        string pos = newCreation.transform.position.x.ToString() + ";" + newCreation.transform.position.y.ToString() + ";" + newCreation.transform.position.z.ToString();
                        string rot = newCreation.transform.rotation.x.ToString() + ";" + newCreation.transform.rotation.y.ToString() + ";" + newCreation.transform.rotation.z.ToString() + ";" + newCreation.transform.rotation.w.ToString();
                        StringBuilder sb = new StringBuilder();
                        sb.Append("created_obj_");
                        sb.Append(newCreation.GetInstanceID().ToString());
                        sb.Append("_");
                        sb.Append(DateTime.Now.Ticks);
                        SpawnedObjectAndIDs.Add(newCreation, sb.ToString());
                        newCreation.AddComponent<NetworkedObject>().isMine = true;
                        string id = sb.ToString();
                        SendNetwEvent("create", newCreation.name, pos, rot, id);
                    }
                }
                catch (Exception ex) { Console.WriteLine("[NETWORKING] failed to detect new creation: " + ex.Message); }
            }

            #endregion Object Creation

            #region Object Deletion

            gpInst.createdObjects.RemoveAll(o => o == null);

            List<(int, string, string)> newObjects = new List<(int, string, string)>();

            for (int i = 0; i < gpInst.createdObjects.Count; i++)
            {
                GameObject obj = gpInst.createdObjects[i];
                bool isNetworked = obj.TryGetComponent<NetworkedObject>(out var netwObj);
                newObjects.Add((obj.GetInstanceID(), (isNetworked ? "1" : "0"), obj.name));
            }

            List<(int, string, string)> removedItems = new List<(int, string, string)>(oldObjs);

            for (int i = 0; i < newObjects.Count; i++)
            {
                var obj = newObjects[i];
                int index = removedItems.FindIndex(o => o.Item1 == obj.Item1);
                if (index != -1)
                    removedItems.RemoveAt(index);
            }
            if (newObjects.Count == 0 && oldObjs.Count != 0)
            {
                for (int i = 0; i < removedItems.Count; i++)
                {
                    var removedItem = removedItems[i];
                    GameObject removedObj = gpInst.createdObjects.FirstOrDefault(o => o.GetInstanceID() == removedItem.Item1);
                    string objName = removedItem.Item3;
                    Console.WriteLine("[NETWORKING] detected destroy all! " + objName + ".");
                    SendNetwEvent("delete", objName);
                }
            }
            else
            {
                for (int i = 0; i < removedItems.Count; i++)
                {
                    var removedItem = removedItems[i];
                    if (removedItem.Item2 == "1")
                        continue;
                    GameObject removedObj = gpInst.createdObjects.FirstOrDefault(o => o.GetInstanceID() == removedItem.Item1);
                    string objName = removedItem.Item3;
                    Console.WriteLine("[NETWORKING] detected object deletion! " + objName + ".");
                    SendNetwEvent("delete", objName);
                }
            }
            oldObjs = new List<(int, string, string)>(newObjects);

            #endregion Object Deletion

            #region Object Updating

            if (Time.time < lastDataSentTime)
                return;
            List<string> dataToSend = new List<string>();
            for (int i = 0; i < gpInst.createdObjects.Count; i++)
            {
                try
                {
                    GameObject obj = gpInst.createdObjects[i];
                    if (obj.TryGetComponent<NetworkedObject>(out var netwObj))
                    {
                        if(!netwObj.isMine)
                            continue;
                        dataToSend.Add($"{obj.name}" +
                                       $";{obj.transform.position.x};{obj.transform.position.y};{obj.transform.position.z}" +
                                       $";{obj.transform.rotation.x};{obj.transform.rotation.y};{obj.transform.rotation.z};{obj.transform.rotation.w}"
                        );
                        if (obj.TryGetComponent<GNPC>(out var npc))
                        {
                            dataToSend[dataToSend.Count - 1] += ";1;" + npc.CurrentHealth + ";";

                            #region state handler

                            dataToSend[dataToSend.Count - 1] += npc.GetCurrentState();

                            #endregion state handler
                        }
                        else
                        {
                            dataToSend[dataToSend.Count - 1] += ";";
                        }

                        var data = new Dictionary<string, object>();
                        foreach (var obs in obj.GetComponents<IGPhysObservable>())
                            obs.OnGPhysSerializeView(data);

                        if (data.Count > 0)
                        {
                            string serialized = SerializeDictionary(data);

                            dataToSend[dataToSend.Count - 1] += ";" + serialized;
                        }

                        #region anims
                        if (obj.GetComponentInChildren<Animator>() != null)
                        {
                            // send all floats and bools from the animator aswell as the current clip
                            Animator anim = obj.GetComponentInChildren<Animator>();
                            AnimatorControllerParameter[] parameters = anim.parameters;
                            for(int j = 0; j < parameters.Length; j++)
                            {
                                AnimatorControllerParameter param = parameters[j];
                                // only network movement params
                                if(!param.name.Contains("BIG_AE_MOVE") || !param.name.Contains("MoveX") || !param.name.Contains("MoveZ") || !param.name.Contains("MoveY"))
                                    continue;
                                if (param.type == AnimatorControllerParameterType.Float)
                                {
                                    float value = anim.GetFloat(param.name);
                                    dataToSend[dataToSend.Count - 1] += $";{param.name}:{value}";
                                }
                                else if (param.type == AnimatorControllerParameterType.Bool)
                                {
                                    bool value = anim.GetBool(param.name);
                                    dataToSend[dataToSend.Count - 1] += $";{param.name}:{value}";
                                }
                            }
                            // and send the current clip name
                            AnimatorStateInfo stateInfo = anim.GetCurrentAnimatorStateInfo(0);
                            dataToSend[dataToSend.Count - 1] += $";currentclip:{stateInfo.shortNameHash}";
                        }
                        else
                        {
                            dataToSend[dataToSend.Count - 1] += ";";
                        }
                        #endregion
                    }
                }
                catch (Exception) { }
            }
            SendNetwEvent("update", string.Join("&;;&", dataToSend));

            #endregion Object Updating

            #region Share targets

            foreach (VRRig player in GlobalPlayerManager.Instance.ActiveRigs)
            {
                if (player == null || player.isLocal)
                {
                    continue;
                }

                if (player.headMesh?.transform == null)
                {
                    continue;
                }

                Transform playerHead = player.headMesh.transform;

                #region target adding

                for (int i = 0; i < sharedTargetFields.Count; i++)
                {
                    var field = sharedTargetFields[i];
                    if (field.GetValue(null) is IList list && !list.Contains(playerHead))
                    {
                        list.Add(playerHead);
                    }
                }

                #endregion target adding
            }

            #endregion Share targets

            lastDataSentTime = Time.time + 0.05f;
        }

        public static readonly List<FieldInfo> sharedTargetFields = new List<FieldInfo>();
        private static bool initialized;

        private static void InitSharedTargets()
        {
            if (initialized)
                return;

            foreach (var type in AppDomain.CurrentDomain.GetAssemblies()
                     .SelectMany(a => a.GetTypes()))
            {
                FieldInfo field = type.GetField(
                    "sharedPotentialTargets",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static
                );

                if (field != null)
                    sharedTargetFields.Add(field);
            }

            initialized = true;
        }

        #endregion Update
    }

    public interface IGPhysObservable
    {
        void OnGPhysSerializeView(Dictionary<string, object> data);

        void OnGPhysDeserializeView(Dictionary<string, object> data);
    }

}
