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

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GPhys.Types.Objects;
using GPhys.PhysNetwork;
using Photon.Pun;

namespace GPhys.Types
{
    [System.Serializable]
    public class CanisterStrike
    {
        public Vector3 targetPosition;
        public HeadcrabType headcrabType = HeadcrabType.Normal;
        public int headcrabCount = 4;
        public float delay = 0f;
        public HeadcrabCanisterFlags flags;
    }

    [System.Serializable]
    public class CanisterBarrage
    {
        public string barrageId;
        public List<CanisterStrike> strikes = new List<CanisterStrike>();
        public float strikeInterval = 2f;
        public bool randomizeOrder = false;
    }

    public class HeadcrabCanisterManager : MonoBehaviour
    {
        public static GameObject canisterPrefab;
        public static AudioClip sirenSound;
        public static AudioClip alarmSound;
        public static List<CanisterBarrage> predefinedBarrages = new List<CanisterBarrage>();

        // there is a perfectly good Singleton<T> in this project and this class has decided it is above that. respect. not fixing it
        public static HeadcrabCanisterManager Instance { get; private set; }

        private Dictionary<string, Coroutine> activeBarrages = new Dictionary<string, Coroutine>();
        private List<HeadcrabCanister> managedCanisters = new List<HeadcrabCanister>();

        public event System.Action<CanisterStrike> OnStrikeInitiated;
        public event System.Action<CanisterBarrage> OnBarrageStarted;
        public event System.Action<CanisterBarrage> OnBarrageCompleted;

        public static void InitializeManagerResources(
            GameObject canisterPrefab = null,
            AudioClip siren = null,
            AudioClip alarm = null,
            List<CanisterBarrage> barrages = null)
        {
            if (canisterPrefab != null) HeadcrabCanisterManager.canisterPrefab = canisterPrefab;
            if (siren != null) sirenSound = siren;
            if (alarm != null) alarmSound = alarm;
            if (barrages != null) predefinedBarrages = barrages;

            Log.Info("HeadcrabCanisterManager static resources initialized");
        }

        void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        public HeadcrabCanister LaunchSingleStrike(Vector3 targetPosition, HeadcrabType headcrabType = HeadcrabType.Normal, int headcrabCount = 4)
        {
            CanisterStrike strike = new CanisterStrike
            {
                targetPosition = targetPosition,
                headcrabType = headcrabType,
                headcrabCount = headcrabCount,
                delay = 0f
            };

            return ExecuteStrike(strike, true);
        }

        public HeadcrabCanister LaunchStrike(CanisterStrike strike)
        {
            if (strike.delay > 0)
            {
                StartCoroutine(DelayedStrike(strike));
                return null;
            }
            else
            {
                return ExecuteStrike(strike, true);
            }
        }

        public bool LaunchBarrage(string barrageId)
        {
            CanisterBarrage barrage = predefinedBarrages.Find(b => b.barrageId == barrageId);
            if (barrage != null)
            {
                return LaunchBarrage(barrage);
            }
            else
            {
                Log.Warn($"Barrage with ID '{barrageId}' not found!");
                return false;
            }
        }

        public bool LaunchBarrage(CanisterBarrage barrage)
        {
            if (activeBarrages.ContainsKey(barrage.barrageId))
            {
                Log.Warn($"Barrage '{barrage.barrageId}' is already active!");
                return false;
            }

            barrage = OrderedBarrage(barrage);
            SendCanisterBarrageEvent(barrage);

            Coroutine barrageCoroutine = StartCoroutine(ExecuteBarrage(barrage));
            activeBarrages[barrage.barrageId] = barrageCoroutine;
            return true;
        }

        public bool CancelBarrage(string barrageId)
        {
            if (activeBarrages.TryGetValue(barrageId, out Coroutine barrage))
            {
                StopCoroutine(barrage);
                activeBarrages.Remove(barrageId);
                return true;
            }
            return false;
        }

        public void LaunchRandomStrikes(Vector3 centerPosition, float radius, int strikeCount, HeadcrabType headcrabType = HeadcrabType.Normal)
        {
            for (int i = 0; i < strikeCount; i++)
            {
                Vector2 randomCircle = UnityEngine.Random.insideUnitCircle * radius;
                Vector3 targetPos = centerPosition + new Vector3(randomCircle.x, 0, randomCircle.y);

                RaycastHit hit;
                if (Physics.Raycast(targetPos + Vector3.up * 100f, Vector3.down, out hit, 200f, LayerMask.GetMask("Gorilla Object", "Default", "NoMirror")))
                {
                    targetPos.y = hit.point.y;
                }

                CanisterStrike strike = new CanisterStrike
                {
                    targetPosition = targetPos,
                    headcrabType = headcrabType,
                    headcrabCount = UnityEngine.Random.Range(2, 6),
                    delay = i * UnityEngine.Random.Range(0.5f, 2f)
                };

                LaunchStrike(strike);
            }
        }

        public CanisterBarrage CreateCircularBarrage(Vector3 center, float radius, int strikeCount, string barrageId = null)
        {
            if (string.IsNullOrEmpty(barrageId))
            {
                barrageId = $"CircularBarrage_{Time.time}";
            }

            CanisterBarrage barrage = new CanisterBarrage
            {
                barrageId = barrageId,
                strikeInterval = 1f,
                strikes = new List<CanisterStrike>()
            };

            float angleStep = 360f / strikeCount;
            for (int i = 0; i < strikeCount; i++)
            {
                float angle = i * angleStep * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
                Vector3 targetPos = center + offset;

                RaycastHit hit;
                if (Physics.Raycast(targetPos + Vector3.up * 100f, Vector3.down, out hit, 200f, LayerMask.GetMask("Gorilla Object", "Default", "NoMirror")))
                {
                    targetPos.y = hit.point.y;
                }

                barrage.strikes.Add(new CanisterStrike
                {
                    targetPosition = targetPos,
                    headcrabType = HeadcrabType.Normal,
                    headcrabCount = 4,
                    delay = 0f
                });
            }

            return barrage;
        }

        public List<HeadcrabCanister> GetActiveCanisters()
        {
            managedCanisters.RemoveAll(c => c == null);
            return new List<HeadcrabCanister>(managedCanisters);
        }

        public void EmergencyStop()
        {
            foreach (var barrage in activeBarrages.Values)
            {
                StopCoroutine(barrage);
            }
            activeBarrages.Clear();

            foreach (var canister in managedCanisters)
            {
                if (canister != null)
                {
                    Destroy(canister.gameObject);
                }
            }
            managedCanisters.Clear();

            Log.Info("HeadcrabCanisterManager: Emergency stop executed");
        }

        private IEnumerator DelayedStrike(CanisterStrike strike)
        {
            yield return new WaitForSeconds(strike.delay);
            ExecuteStrike(strike, true);
        }

        private HeadcrabCanister ExecuteStrike(CanisterStrike strike, bool sendNetworkEvent = false, bool isMyStrike = true)
        {
            if (canisterPrefab == null)
            {
                Log.Error("HeadcrabCanisterManager: No canister prefab assigned!");
                return null;
            }

            managedCanisters.RemoveAll(canister => !canister);
            if (managedCanisters.Count >= 48) return null;
            GameObject canisterObj = Instantiate(canisterPrefab, strike.targetPosition, Quaternion.identity);
            HeadcrabCanister canister = canisterObj.GetComponent<HeadcrabCanister>();

            if (canister == null)
            {
                //return null;
                // instead of freakign out, just add the component. Its normally not there anyway due to this being a bepinex mod
                canister = canisterObj.AddComponent<HeadcrabCanister>();
                canister.InitializeCanister();
            }

            try
            {
                canister.headcrabType = strike.headcrabType;
                canister.headcrabCount = isMyStrike ? strike.headcrabCount : 0;
                canister.HasImpactAuthority = isMyStrike;
                canister.RemoveAfterLanding = true;
                canister.canisterFlags = strike.flags;
                canister.impactPosition = strike.targetPosition;
            }
            catch (Exception ex)
            {
                Log.Error($"HeadcrabCanisterManager: Error configuring canister - {ex.Message}");
                Destroy(canisterObj);
                return null;
            }

            canister.LaunchCanister();

            managedCanisters.Add(canister);
            // undo and cleanup should still find it, but the strike event is what tells everyone else.
            PhysNetworking.MarkLocalOnly(canisterObj);
            Plugin.Instance.createdObjects.Add(canisterObj);

            if (sendNetworkEvent)
            {
                SendCanisterStrikeEvent(strike);
            }

            OnStrikeInitiated?.Invoke(strike);

            Log.Info($"HeadcrabCanisterManager: Launched {strike.headcrabType} canister strike at {strike.targetPosition}");

            return canister;
        }

        private static CanisterBarrage OrderedBarrage(CanisterBarrage barrage)
        {
            if (!barrage.randomizeOrder) return barrage;
            var ordered = new CanisterBarrage
            {
                barrageId = barrage.barrageId,
                strikeInterval = barrage.strikeInterval,
                strikes = new List<CanisterStrike>(barrage.strikes)
            };
            for (int i = 0; i < ordered.strikes.Count; i++)
            {
                int swap = UnityEngine.Random.Range(i, ordered.strikes.Count);
                (ordered.strikes[i], ordered.strikes[swap]) = (ordered.strikes[swap], ordered.strikes[i]);
            }
            return ordered;
        }

        private IEnumerator ExecuteBarrage(CanisterBarrage barrage, bool isMyBarage = true)
        {
            OnBarrageStarted?.Invoke(barrage);

            foreach (CanisterStrike strike in barrage.strikes)
            {
                if (strike.delay > 0) yield return new WaitForSeconds(strike.delay);
                ExecuteStrike(strike, false, isMyBarage);
                yield return new WaitForSeconds(barrage.strikeInterval);
            }

            activeBarrages.Remove(barrage.barrageId);
            OnBarrageCompleted?.Invoke(barrage);

            Log.Info($"HeadcrabCanisterManager: Barrage '{barrage.barrageId}' completed");
        }

        public void PlayWarningSound(float duration = 5f)
        {
            StartCoroutine(PlayWarningSoundCoroutine(duration));
        }

        private IEnumerator PlayWarningSoundCoroutine(float duration)
        {
            AudioSource audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }

            if (sirenSound != null)
            {
                audioSource.clip = sirenSound;
                audioSource.loop = true;
                audioSource.Play();

                yield return new WaitForSeconds(duration);

                audioSource.Stop();
            }
        }

        void OnDestroy()
        {
            EmergencyStop();
        }

        #region Networking

        private void SendCanisterStrikeEvent(CanisterStrike strike)
        {
            if (!PhotonNetwork.InRoom) return;

            string targetPosStr = GPhys.PhysNetwork.PhysNetworking.Vector3ToString(strike.targetPosition);
            string headcrabTypeStr = ((int)strike.headcrabType).ToString();
            string headcrabCountStr = strike.headcrabCount.ToString();
            string delayStr = "0";
            string flagsStr = ((int)strike.flags).ToString();

            GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("canisterstrike", targetPosStr, headcrabTypeStr, headcrabCountStr, delayStr, flagsStr);
            Log.Info($"[NETWORKING] Sent canister strike event to {strike.targetPosition}");
        }

        private void SendCanisterBarrageEvent(CanisterBarrage barrage)
        {
            if (!PhotonNetwork.InRoom) return;

            string strikeData = "";
            for (int i = 0; i < barrage.strikes.Count; i++)
            {
                var strike = barrage.strikes[i];
                string targetPosStr = GPhys.PhysNetwork.PhysNetworking.Vector3ToString(strike.targetPosition);
                string strikeInfo = $"{targetPosStr}|{(int)strike.headcrabType}|{strike.headcrabCount}|{strike.delay}|{(int)strike.flags}";

                if (i > 0) strikeData += "&";
                strikeData += strikeInfo;
            }

            GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("canisterbarrage", barrage.barrageId, barrage.strikeInterval.ToString(), barrage.randomizeOrder.ToString(), strikeData);
            Log.Info($"[NETWORKING] Sent canister barrage event '{barrage.barrageId}'");
        }

        public static void HandleCanisterStrikeReceived(string targetPos, string type, string count, string delay, string flags)
        {
            if (!Instance || !TryReadStrike(new[] { targetPos, type, count, delay, flags }, out var strike)) return;
            if (strike.delay > 0) Instance.StartCoroutine(Instance.DelayedNetworkedStrike(strike, false));
            else Instance.ExecuteStrike(strike, false, false);
        }

        private static bool TryReadStrike(string[] fields, out CanisterStrike strike)
        {
            strike = null;
            if (fields.Length != 5 || !PhysNetworking.TryReadWorldVector(fields[0], out var point) ||
                !int.TryParse(fields[1], out int type) || !System.Enum.IsDefined(typeof(HeadcrabType), type) ||
                !int.TryParse(fields[2], out int count) || !PhysNetworking.TryParseNetworkFloat(fields[3], out float delay) ||
                !int.TryParse(fields[4], out int flags)) return false;
            strike = new CanisterStrike
            {
                targetPosition = point,
                headcrabType = (HeadcrabType)type,
                headcrabCount = Mathf.Clamp(count, 0, 16),
                delay = Mathf.Clamp(delay, 0f, 60f),
                flags = (HeadcrabCanisterFlags)flags
            };
            return true;
        }

        public static void HandleCanisterBarrageReceived(string id, string interval, string randomize, string strikeData)
        {
            if (!Instance || id.Length is < 1 or > 128 || strikeData.Length > 8192 ||
                Instance.activeBarrages.Count >= 8 || Instance.activeBarrages.ContainsKey(id) ||
                !PhysNetworking.TryParseNetworkFloat(interval, out float seconds) || !bool.TryParse(randomize, out bool shuffled)) return;
            var entries = strikeData.Split('&');
            if (entries.Length > 24) return;
            var barrage = new CanisterBarrage { barrageId = id, strikeInterval = Mathf.Clamp(seconds, .1f, 30f), randomizeOrder = shuffled };
            foreach (string entry in entries)
                if (TryReadStrike(entry.Split('|'), out var strike)) barrage.strikes.Add(strike);
            if (barrage.strikes.Count == 0) return;
            Instance.activeBarrages[id] = Instance.StartCoroutine(Instance.ExecuteBarrage(OrderedBarrage(barrage), false));
        }

        private IEnumerator DelayedNetworkedStrike(CanisterStrike strike, bool wasMine = true)
        {
            yield return new WaitForSeconds(strike.delay);
            ExecuteStrike(strike, false, wasMine); // dont send it a second time or it never ends
        }

        #endregion

        #region Public API for external scripts

        public static void LaunchStrikeAt(Vector3 position, HeadcrabType type = HeadcrabType.Normal, int count = 4)
        {
            Instance?.LaunchSingleStrike(position, type, count);
        }

        public static void LaunchBarrageById(string id)
        {
            Instance?.LaunchBarrage(id);
        }

        public static void CreateRandomAttack(Vector3 center, float radius, int strikes)
        {
            Instance?.LaunchRandomStrikes(center, radius, strikes);
        }

        #endregion
    }
}
