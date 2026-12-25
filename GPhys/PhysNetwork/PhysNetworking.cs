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
using UnityEngine;
using UnityEngine.AI;
using Sprite = GPhys.Types.Objects.RaceX.ShockFamily.Sprite;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking : IGPhysPlugin
    {
        #region Init

        public string PluginName => "GPhysNetworking";

        public string Version => "0.1";

        public void Cleanup()
        {
            StopBlobulatorNetworking();
            StopWeaponNetworking();
        }

        public void OnMessageReceived(string msg)
        {
            Log.Info("[NETW] Received: " + msg);
        }

        public static List<Type> gnpcTypes = new List<Type>();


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

            StartWeaponNetworking();
            StartBlobulatorNetworking();

            daHood = new Dictionary<string, Func<string, string[], bool>>()
{
    { "allroommessage", (senderID, args) =>
        {
            if (!admins.Contains(senderID))
                return false;

            bool isNotification = bool.Parse(args[0]);
            string message = args[1];

            // did they send a colour
            Color captionColor = Color.orange; // nope, have this one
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
                    Log.Info("[NETW] Admin list updated. Admins: " + string.Join(", ", admins));
                }
                else
                {
                    Log.Error("[NETW] Failed to fetch admin list: " + task.Exception?.Message);
                }
            });

            InitSharedTargets();
            InitSync();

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
                    Log.Error("[NETW] [ERR] Failed to modify AI state: " + e.Message);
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
                Log.Error("[NETW] [ERR] Field 'currentState' not found");
                return;
            }

            Type stateEnum = npcType.GetNestedType(
                "State",
                BindingFlags.NonPublic
            );

            if (stateEnum == null)
            {
                Log.Error("[NETW] [ERR] Nested enum 'State' not found");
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

        public static Vector3 ParseVector3(string vecStr) => TryReadWorldVector(vecStr, out var point)
            ? point : throw new FormatException("Invalid network position.");

        public static string Vector3ToString(Vector3 vec)
        {
            return vec.x.ToString() + ";" + vec.y.ToString() + ";" + vec.z.ToString();
        }

        public static string QuaternionToString(Quaternion quat)
        {
            return quat.x.ToString() + ";" + quat.y.ToString() + ";" + quat.z.ToString() + ";" + quat.w.ToString();
        }

        public static Quaternion ParseQuaternion(string quatStr) => TryReadWorldRotation(quatStr, out var rotation)
            ? rotation : throw new FormatException("Invalid network rotation.");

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
            if (string.IsNullOrEmpty(msg)) return;
            string[] args = msg.Split("[/]");
            string command = args[0];
            if (ReceivePossessionPacket(args) || ReceiveGameModePacket(args) || ReceivePlayerGrabPacket(args) || ReceiveMapPropPacket(args) || ReceiveGibPacket(args) || ReceiveMonsterPacket(args) || ReceiveSyncPacket(args)) return;
            if (ReceiveObjectLifetime(args) || ReceiveObjectExplosion(args) || ReceiveVehiclePacket(args) || ReceiveNpcEffect(args) || ReceiveBlobulatorPacket(args)) return;
            if (WeaponNetworkMessage.IsWeaponCommand(command))
            {
                ReceiveWeaponMessage(args);
                return;
            }

            try
            {
                if (PhotonNetwork.InRoom || ignoreInRoomChecks)
                {
                    switch (command)
                    {
                        case "delete":
                            if (args.Length != 2 || args[1].Length is < 1 or > 128 ||
                                !SpendCommandBudget("legacy", "delete", 96f, 32f)) break;

                            #region delete command

                            foreach (GameObject obj in gpInst.createdObjects)
                            {
                                if (!obj || obj.name != args[1] ||
                                    !obj.TryGetComponent<NetworkedObject>(out var state) || state.isMine || state.HasIdUpdates)
                                    continue;
                                gpInst.createdObjects.Remove(obj);
                                GameObject.Destroy(obj);
                                Console.WriteLine("[NETWORKING] deleted object " + (string)args[1] + ".");
                                break;
                            }
                            #endregion delete command

                            break;

                        case "GunShipSpawned":
                            string gunshipID = (string)args[1];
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
                            ReceiveLegacyVehicleAction(args);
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

                        // example: AddonMain.SendNetworkEvent("objectevent", "shootgrenade", "objectID123", "playerID456");
                        case "objectevent":
                            if (args.Length < 3 || (string)args[1] != "shootgrenade") break;
                            string grenadeSender = args.Length > 3 ? (string)args[3] : "";
                            if (grenadeSender == PossessionLocalId) break;
                            foreach (GameObject obj in gpInst.createdObjects)
                            {
                                if (!obj || !obj.TryGetComponent<NetworkedObject>(out var ownership) || ownership.isMine ||
                                    !SpawnedObjectAndIDs.TryGetValue(obj, out var grenadeId) || grenadeId != (string)args[2]) continue;
                                if (obj.TryGetComponent<SMG>(out var smg)) smg.ReplayLaunch(grenadeSender, default);
                                break;
                            }
                            break;

                        case "canisterstrike":
                            if (args.Length != 6 || !SpendCommandBudget("legacy", command, 8f, 2f)) break;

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
                            if (args.Length != 5 || !SpendCommandBudget("legacy", command, 3f, .5f)) break;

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
                            if (args.Length == 5 && SpendCommandBudget("legacy", command, 30f, 24f))
                                FlameManager.HandleFlameSpawnReceived(args[1], args[2], args[3], args[4]);
                            break;
                        case "flamesspawn":
                            if (AcceptFlamePacket(args, 6))
                                FlameManager.HandleFlamesSpawnReceived(args[1], args[2], args[3], args[4], args[5],
                                    args.Length > 6 ? args[6] : null);
                            break;
                        case "flameexplosion":
                            if (AcceptFlamePacket(args, 7))
                                FlameManager.HandleFlameExplosionReceived(args[1], args[2], args[3], args[4], args[5], args[6],
                                    args.Length > 7 ? args[7] : null);
                            break;
                        case "igniteentity":
                            ReceiveIgniteEntity(args);
                            break;
                        case "igniteplayer":
                            ReceiveIgnitePlayer(args);
                            break;

                        case "create":

                            #region create command

                            if (args.Length is < 4 or > 8 || args[1].Length is < 1 or > 128 ||
                                (args.Length > 7 && args[7] != ObjectSceneKey())) break;
                            string createSender = args.Length > 5 ? args[5] : "";
                            if (createSender == LocalNetworkId ||
                                (createSender.Length != 0 && (createSender.Length > 128 || FindRoomPlayer(createSender) == null)) ||
                                !SpendCommandBudget(createSender.Length == 0 ? "legacy" : createSender, "create", 96f, 40f)) break;
                            string id = args.Length > 4 ? args[4] : null;
                            if (KnowsSpawnId(id) || (id != null && objectTombstones.Contains(id))) break;
                            bool monsterMatchObject = args.Length > 6 && args[6] == "monster";
                            if (monsterMatchObject && (GPhys.Types.GameModes.BeTheMonster.Active is not { } monsterMode ||
                                !monsterMode.AcceptsMonsterReplica(args[5], id))) break;
                            string type = (string)args[1];
                            string typeNoClone = type.Replace("(Clone)", "");
                            string cleanedUpType = typeNoClone.Trim();
                            Console.WriteLine("[NETWORKING] create event for " + type + ".");
                            Console.WriteLine($"[NETWORKING] aka {typeNoClone}");
                            if (!TryReadWorldVector(args[2], out var pos) || !TryReadWorldRotation(args[3], out var rot)) break;

                            bool created = true;
                            GameObject tuff = null;
                            tuff = SpawnReplica(() => Plugin.Instance.SpawnObjectWithName(cleanedUpType, pos, rot, allowApproximateName: false));

                            /*gpInst.allPrefabs.ToList().ForEach(prefab =>
                            {
                                if (prefab.Prefab.name.Contains(typeNoClone))
                                {
                                    Log.Info("[NETWORKING] spawning from prefab list: " + prefab.Prefab.name);
                                    tuff = prefab.SpawnFunc(pos, rot);
                                    created = true;
                                }
                            });*/
                            created = tuff != null;
                            if (created)
                            {
                                Log.Info("[NETWORKING] spawning from prefab list: " + cleanedUpType);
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

                                    case "HealthKit_P(Clone)":
                                        gpInst.SpawnHealthKit(pos, rot);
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

                                    case "Barnacle_P(Clone)":
                                        gpInst.SpawnBarnacle(pos, rot);
                                        break;

                                    case "Zombie_P(Clone)":
                                        gpInst.SpawnZombie(pos, rot);
                                        break;

                                    case "ZombieTorso_P(Clone)":
                                        gpInst.SpawnZombie(pos, rot, true);
                                        break;

                                    case "PoisonZombie_P(Clone)":
                                        gpInst.SpawnPoisonZombie(pos, rot);
                                        break;

                                    case "FastZombie_P(Clone)":
                                        gpInst.SpawnFastZombie(pos, rot);
                                        break;

                                    case "FastZombieTorso_P(Clone)":
                                        gpInst.SpawnFastZombie(pos, rot, true);
                                        break;

                                    case "Zombine_P(Clone)":
                                        gpInst.SpawnZombine(pos, rot);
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

                                    case "Advisor_P(Clone)":
                                        gpInst.SpawnAdvisor(pos, rot);
                                        break;

                                    case "Gonarch_P(Clone)":
                                        gpInst.SpawnGonarch(pos, rot);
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

                                    case "AntlionGuardian_P(Clone)":
                                        gpInst.SpawnAntlionGuardian(pos, rot);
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

                                    case "Vortigaunt(Clone)":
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

                                    case "Scientist_P(Clone)":
                                        gpInst.SpawnScientist(pos, rot);
                                        break;

                                    case "BarneyCalhoun_P(Clone)":
                                    case "Barney_P(Clone)":
                                        gpInst.SpawnBarneyCalhoun(pos, rot);
                                        break;

                                    case "AlyxVance_P(Clone)":
                                        gpInst.SpawnAlyxVanceNpc(pos, rot);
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
                            RegisterRemoteObject(newObj, id);
                            var replicaOwnership = newObj.GetComponent<NetworkedObject>();
                            if (args.Length > 5 && FindRoomPlayer(args[5]) != null) replicaOwnership.OwnerId = args[5];
                            replicaOwnership.MonsterMatchObject = monsterMatchObject;
                            replicaOwnership.SpawnPrefab = cleanedUpType;
                            replicaOwnership.PublishedRoom = weaponRoom;
                            replicaOwnership.SceneKey = args.Length > 7 ? args[7] : ObjectSceneKey();
                            if (!newObj.GetComponent<ReplicaBodyGuard>()) newObj.AddComponent<ReplicaBodyGuard>();

                            #endregion create command

                            break;

                        case "areyouusinggphys":
                            string senderID = args[1];
                            string recipientID = args[2];
                            SendNetwEvent("iamusinggphys", recipientID);
                            break;

                        case "update":

                            #region update command

                            if (args.Length == 2) ApplyObjectUpdates(args[1]);

                            #endregion update command

                            break;

                        case "harm":
                            ApplyLegacyNpcDamage(args);
                            break;

                        case PoisonCommand:
                            ApplyPoison(args);
                            break;

                        // example to send: AddonMain.SendNetwEvent("harmplayer", PhotonNetwork.LocalPlayer.UserId, "10", "networked event");
                        case "harmplayer":
                            if (args.Length is < 3 or > 5 || args[1] != LocalNetworkId || !GTHealth.Instance ||
                                !TryReadPlayerDamage(args[2], out float damage2)) break;
                            string harmSender = args.Length == 5 ? args[4] : "legacy";
                            if (args.Length == 5 && (harmSender.Length is < 1 or > 128 || harmSender == LocalNetworkId ||
                                FindRoomPlayer(harmSender) == null)) break;
                            if (SpendCommandBudget(harmSender, "harmplayer", 20f, 12f))
                                GTHealth.Instance.Damage(damage2, SafeDamageSource(args.Length > 3 ? args[3] : null));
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
            catch (Exception swallowed) { Log.Chatty($"PhysNetworking.NetwEventReceived shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
        }
        public static Dictionary<string, object> GetNetworkedValues(GameObject obj)
        {
            var dict = new Dictionary<string, object>();
            foreach (var comp in obj.GetComponents<MonoBehaviour>())
            {
                if (comp == null) continue;
                var type = comp.GetType();

                // fields
                foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    if (Attribute.IsDefined(field, typeof(NetworkedValueAttribute)))
                    {
                        dict[type.FullName + "." + field.Name] = field.GetValue(comp);
                    }
                }
                // properties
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

        private static readonly List<GameObject> deadSpawnKeys = new();

        public static void CL_()
        {
            deadSpawnKeys.Clear();
            foreach (var pair in SpawnedObjectAndIDs)
                if (pair.Key == null) deadSpawnKeys.Add(pair.Key);
            foreach (var key in deadSpawnKeys) SpawnedObjectAndIDs.Remove(key);
            deadSpawnKeys.Clear();
        }

        private static void ApplyObjectUpdates(string payload)
        {
            if (payload.Length > 262144 || gpInst == null) return;
            var replicasById = new Dictionary<string, GameObject>();
            foreach (var entry in SpawnedObjectAndIDs)
                if (entry.Key && IsLegacySpawnId(entry.Value)) replicasById[entry.Value] = entry.Key;
            string scene = ObjectSceneKey();
            foreach (string entry in payload.Split("&;;&"))
            {
                string[] parts = entry.Split(";");
                if (parts.Length == 4 && parts[0] == "npcbody")
                {
                    if (parts[2].Length is > 0 and <= 128 && FindRoomPlayer(parts[2]) != null)
                        ReceiveNpcBody(parts[1], parts[2], parts[3]);
                    continue;
                }
                if (parts.Length < 9 || parts[0].Length == 0) continue;
                if (!TryGetObjectUpdateMetadata(parts, out var id, out var sender, out var data)) continue;
                if (id != null && data.Contains(GPhys.Types.PropertyState.EncodedKey) && replicasById.TryGetValue(id, out var changed))
                    ApplyPropertyState(changed, sender, scene, data);
                if (id != null && replicasById.TryGetValue(id, out var obj) && CanApplyObjectUpdate(obj, out var state) &&
                    state.SceneKey == scene && CurrentObjectOwner(obj, state) == sender && FindRoomPlayer(sender) != null)
                {
                    state.HasIdUpdates = true;
                    try { ApplyObjectUpdate(obj, parts, data); }
                    catch (Exception ex) { Log.Warn($"[NETW] Object update for {id} failed: {ex.Message}"); }
                }
            }
        }

        private static bool IsFlyingNpc(GameObject obj) =>
            obj.TryGetComponent<GNPC>(out var npc) && NpcPossession.GetMovement(npc.GetType()) == NpcPossession.Movement.Fly;

        private static bool CanApplyObjectUpdate(GameObject obj, out NetworkedObject owner)
        {
            owner = null;
            return obj && obj.TryGetComponent(out owner) && !owner.isMine &&
                !(obj.TryGetComponent<RemotePossessionView>(out var view) && view.Following) &&
                !(obj.TryGetComponent<NetPropSync>(out var streamed) && streamed.Streaming);
        }

        private static void ApplyObjectUpdate(GameObject obj, string[] parts, string observables = null)
        {
            if (!ReadProjectileVector(parts, 1, out var newPos) ||
                !TryParseNetworkFloat(parts[4], out float x) || !TryParseNetworkFloat(parts[5], out float y) ||
                !TryParseNetworkFloat(parts[6], out float z) || !TryParseNetworkFloat(parts[7], out float w)) return;
            var newRot = new Quaternion(x, y, z, w);
            if (!Valid(newRot)) return;
            string objectType = parts[8];

            if (IsFlyingNpc(obj))
                (obj.GetComponent<RemoteFlightPose>() ?? obj.AddComponent<RemoteFlightPose>()).Receive(newPos, newRot);
            else
                (obj.GetComponent<LegacyPoseMover>() ?? obj.AddComponent<LegacyPoseMover>()).MoveTo(newPos, newRot);

            if (observables != null || (parts.Length > 11 && !string.IsNullOrEmpty(parts[11])))
            {
                var data = observables != null ? DecodeObservables(observables) : DeserializeDictionary(parts[11]);
                if (data.TryGetValue("npcPose", out var pose) && pose is byte[] bytes && obj.TryGetComponent<GNPC>(out var actor))
                    ReceiveNpcPose(actor, bytes);
                foreach (var obs in obj.GetComponents<IGPhysObservable>())
                {
                    obs.OnGPhysDeserializeView(data);
                }
            }

            var animator = obj.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                int networkClipHash = -1;
                AnimatorControllerParameter[] parameters = null;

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

                    parameters ??= animator.parameters;
                    var param = parameters.FirstOrDefault(p => p.name == paramName);
                    if (param == null) continue;

                    if (!IsNetworkMovementParameter(param.name))
                        continue;

                    switch (param.type)
                    {
                        case AnimatorControllerParameterType.Float:
                            if (TryParseNetworkFloat(paramValue, out float fval))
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

            if (objectType != "1") return;
            if (parts.Length < 10 || !TryParseNetworkFloat(parts[9], out float hp) ||
                !obj.TryGetComponent<GNPC>(out var npc)) return;
            npc.SetHealth(hp);

            if (observables == null && parts.Length > 10 && parts[10].Length != 0)
            {
                #region ai handler

                string stateStr = parts[10];
                npc.ForceChangeState(stateStr);

                #endregion ai handler
            }
        }

        #endregion Received

        public static void SendNetwEvent(string type, params string[] stuff)
        {
            if (type == "harmplayer" && stuff.Length >= 2 && TryReadPlayerDamage(stuff[1], out float damage) &&
                GhostPlayers.TryDamageLocal(stuff[0], damage, stuff.Length > 2 ? stuff[2] : "unknown")) return;
            if (NetworkSystem.Instance?.InRoom != true || ignoreInRoomChecks || !server) return;
            if (type == "harmplayer" && stuff.Length == 3 && !string.IsNullOrEmpty(LocalNetworkId))
                stuff = stuff.Append(LocalNetworkId).ToArray();
            string[] data = new string[] { type }.Concat(stuff).ToArray();
            if (type == "update")
            {
                server.TrySendSnapshot(data.Join("[/]"));
                return;
            }
            CL_();
            server.SendMessage(data.Join("[/]"));
        }

        private static bool TryReadPlayerDamage(string value, out float damage)
        {
            if (!TryParseNetworkFloat(value, out damage) || damage <= 0f) return false;
            damage = Mathf.Min(damage, 500f);
            return true;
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
            SendPlayerShots();
            UpdateWeaponNetworking();
            UpdateBlobulatorNetworking();
            UpdatePlayerGrabNetworking();
            UpdateGameModeNetworking();
            UpdateGibNetworking();
            UpdateMonsterNetworking();
            UpdateSyncNetworking();
            UpdateMapPropNetworking();
            UpdatePossessionNetworking();
            UpdateObjectLifetime();
            if (!PhotonNetwork.InRoom || ignoreInRoomChecks)
                return;

            #region Object Creation and Deletion

            gpInst.createdObjects.RemoveAll(o => o == null);

            int spawnBudget = NetworkSystem.Instance?.InRoom == true && server && weaponRoom != null ? 8 : 0;

            for (int i = 0; i < gpInst.createdObjects.Count; i++)
            {
                GameObject obj = gpInst.createdObjects[i];
                obj.TryGetComponent<NetworkedObject>(out var netwObj);
                if (spawnBudget > 0 && TryPrepareLegacySpawn(obj, ref netwObj, out var id))
                {
                    netwObj.PublishedRoom = weaponRoom;
                    netwObj.SceneKey = ObjectSceneKey();
                    SendNetwEvent("create", LegacyCreateFields(obj, netwObj, id));
                    netwObj.LegacyPublished = true;
                    spawnBudget--;
                }
            }

            #endregion Object Creation and Deletion

            #region Object Updating

            if (Time.time < lastDataSentTime)
                return;
            List<string> dataToSend = new List<string>();
            string updateScene = ObjectSceneKey();
            for (int i = 0; i < gpInst.createdObjects.Count; i++)
            {
                try
                {
                    GameObject obj = gpInst.createdObjects[i];
                    if (IsBlobulatorObject(obj) || IsLocalOnlyObject(obj)) continue;
                    if (obj.TryGetComponent<NetworkedObject>(out var netwObj))
                    {
                        if (!netwObj.isMine || !netwObj.LegacyPublished) continue;
                        if (!SpawnedObjectAndIDs.TryGetValue(obj, out var updateId) || !IsLegacySpawnId(updateId) ||
                            netwObj.PublishedRoom != weaponRoom || netwObj.SceneKey != updateScene) continue;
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

                        dataToSend[dataToSend.Count - 1] += ";" + SerializeDictionary(data);

                        #region anims
                        if (obj.GetComponentInChildren<Animator>() != null)
                        {
                            Animator anim = obj.GetComponentInChildren<Animator>();
                            AnimatorControllerParameter[] parameters = anim.parameters;
                            for(int j = 0; j < parameters.Length; j++)
                            {
                                AnimatorControllerParameter param = parameters[j];
                                // just the movement ones
                                if(!IsNetworkMovementParameter(param.name))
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
                            // and the clip name
                            AnimatorStateInfo stateInfo = anim.GetCurrentAnimatorStateInfo(0);
                            dataToSend[dataToSend.Count - 1] += $";currentclip:{stateInfo.shortNameHash}";
                        }
                        else
                        {
                            dataToSend[dataToSend.Count - 1] += ";";
                        }
                        string encoded = EncodeObservables(data);
                        if (npc && CaptureNpcPose(npc) is byte[] pose)
                        {
                            data["npcPose"] = pose;
                            string withPose = EncodeObservables(data);
                            if (withPose.Length <= 4096) encoded = withPose;
                        }
                        dataToSend[dataToSend.Count - 1] += $";gphysobject:{updateId}|{LocalNetworkId}|{encoded}";

                        #endregion
                    }
                }
                catch (Exception swallowed) { Log.Chatty($"PhysNetworking.Update shrugged off {swallowed.GetType().Name}: {swallowed.Message}"); }
            }
            AppendNpcBodies(dataToSend, LocalNetworkId);
            if (dataToSend.Count > 0) SendNetwEvent("update", string.Join("&;;&", dataToSend));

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

    internal sealed class LegacyPoseMover : MonoBehaviour
    {
        private Vector3 startPos, endPos;
        private Quaternion startRot, endRot;
        private float elapsed = 1f;
        private const float Duration = .05f;

        internal void MoveTo(Vector3 position, Quaternion rotation)
        {
            startPos = transform.position;
            startRot = transform.rotation;
            endPos = position;
            endRot = rotation;
            elapsed = 0f;
            enabled = true;
        }

        private void Update()
        {
            if (elapsed >= Duration)
            {
                enabled = false;
                return;
            }
            elapsed += Time.deltaTime;
            float t = Mathf.Min(elapsed / Duration, 1f);
            transform.SetPositionAndRotation(Vector3.Lerp(startPos, endPos, t), Quaternion.Slerp(startRot, endRot, t));
        }
    }

    public interface IGPhysObservable
    {
        void OnGPhysSerializeView(Dictionary<string, object> data);

        void OnGPhysDeserializeView(Dictionary<string, object> data);
    }

}
