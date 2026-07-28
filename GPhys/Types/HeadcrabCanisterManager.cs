// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
        public HeadcrabCanisterFlags flags = HeadcrabCanisterFlags.NoImpactSound;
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
        public static Transform defaultLaunchPosition;
        public static float defaultFlightTime = 90f;
        public static float defaultFlightSpeed = 50f;
        public static AudioClip sirenSound;
        public static AudioClip alarmSound;
        public static List<CanisterBarrage> predefinedBarrages = new List<CanisterBarrage>();

        public static HeadcrabCanisterManager Instance { get; private set; }

        private Dictionary<string, Coroutine> activeBarrages = new Dictionary<string, Coroutine>();
        private List<HeadcrabCanister> managedCanisters = new List<HeadcrabCanister>();

        public event System.Action<CanisterStrike> OnStrikeInitiated;
        public event System.Action<CanisterBarrage> OnBarrageStarted;
        public event System.Action<CanisterBarrage> OnBarrageCompleted;

        public static void InitializeManagerResources(
            GameObject canisterPrefab = null,
            Transform launchPosition = null,
            float flightTime = 8f,
            float flightSpeed = 50f,
            AudioClip siren = null,
            AudioClip alarm = null,
            List<CanisterBarrage> barrages = null)
        {
            if (canisterPrefab != null) HeadcrabCanisterManager.canisterPrefab = canisterPrefab;
            if (launchPosition != null) defaultLaunchPosition = launchPosition;
            defaultFlightTime = flightTime;
            defaultFlightSpeed = flightSpeed;
            if (siren != null) sirenSound = siren;
            if (alarm != null) alarmSound = alarm;
            if (barrages != null) predefinedBarrages = barrages;

            Debug.Log("HeadcrabCanisterManager static resources initialized");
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

        void Start()
        {
            if (defaultLaunchPosition == null)
            {
                GameObject launchPosObj = new GameObject("DefaultCanisterLaunchPosition");
                launchPosObj.transform.SetParent(transform);
                launchPosObj.transform.position = new Vector3(0, 2000f, 0);
                defaultLaunchPosition = launchPosObj.transform;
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
                Debug.LogWarning($"Barrage with ID '{barrageId}' not found!");
                return false;
            }
        }

        public bool LaunchBarrage(CanisterBarrage barrage)
        {
            if (activeBarrages.ContainsKey(barrage.barrageId))
            {
                Debug.LogWarning($"Barrage '{barrage.barrageId}' is already active!");
                return false;
            }

            // Send networked barrage event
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

            Debug.Log("HeadcrabCanisterManager: Emergency stop executed");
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
                Debug.LogError("HeadcrabCanisterManager: No canister prefab assigned!");
                return null;
            }

            GameObject canisterObj = Instantiate(canisterPrefab, defaultLaunchPosition.position, Quaternion.identity);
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
                canister.headcrabCount = isMyStrike ? strike.headcrabCount : 0; // owner spawns headcrabs
                canister.canisterFlags = strike.flags;
                canister.impactPosition = strike.targetPosition;
                canister.launchPosition = defaultLaunchPosition;
                canister.flightTime = defaultFlightTime;
                canister.flightSpeed = defaultFlightSpeed;
            }
            catch (Exception ex)
            {
                Debug.LogError($"HeadcrabCanisterManager: Error configuring canister - {ex.Message}");
                Destroy(canisterObj);
                return null;
            }

            canister.LaunchCanister();

            managedCanisters.Add(canister);

            // Send network event if this is the originating client
            if (sendNetworkEvent)
            {
                SendCanisterStrikeEvent(strike);
            }

            OnStrikeInitiated?.Invoke(strike);

            Debug.Log($"HeadcrabCanisterManager: Launched {strike.headcrabType} canister strike at {strike.targetPosition}");

            return canister;
        }

        private IEnumerator ExecuteBarrage(CanisterBarrage barrage, bool isMyBarage = true)
        {
            OnBarrageStarted?.Invoke(barrage);

            List<CanisterStrike> strikesToExecute = new List<CanisterStrike>(barrage.strikes);

            if (barrage.randomizeOrder)
            {
                for (int i = 0; i < strikesToExecute.Count; i++)
                {
                    CanisterStrike temp = strikesToExecute[i];
                    int randomIndex = UnityEngine.Random.Range(i, strikesToExecute.Count);
                    strikesToExecute[i] = strikesToExecute[randomIndex];
                    strikesToExecute[randomIndex] = temp;
                }
            }

            foreach (CanisterStrike strike in strikesToExecute)
            {
                ExecuteStrike(strike, false, isMyBarage); // Don't send individual network events for barrage strikes
                yield return new WaitForSeconds(barrage.strikeInterval);
            }

            activeBarrages.Remove(barrage.barrageId);
            OnBarrageCompleted?.Invoke(barrage);

            Debug.Log($"HeadcrabCanisterManager: Barrage '{barrage.barrageId}' completed");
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
            string delayStr = strike.delay.ToString();
            string flagsStr = ((int)strike.flags).ToString();

            GPhys.PhysNetwork.PhysNetworking.SendNetwEvent("canisterstrike", targetPosStr, headcrabTypeStr, headcrabCountStr, delayStr, flagsStr);
            Debug.Log($"[NETWORKING] Sent canister strike event to {strike.targetPosition}");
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
            Debug.Log($"[NETWORKING] Sent canister barrage event '{barrage.barrageId}'");
        }

        public static void HandleCanisterStrikeReceived(string targetPosStr, string headcrabTypeStr, string headcrabCountStr, string delayStr, string flagsStr)
        {
            if (Instance == null) return;

            try
            {
                Vector3 targetPos = GPhys.PhysNetwork.PhysNetworking.ParseVector3(targetPosStr);
                HeadcrabType headcrabType = (HeadcrabType)int.Parse(headcrabTypeStr);
                int headcrabCount = int.Parse(headcrabCountStr);
                float delay = float.Parse(delayStr);
                HeadcrabCanisterFlags flags = (HeadcrabCanisterFlags)int.Parse(flagsStr);

                CanisterStrike strike = new CanisterStrike
                {
                    targetPosition = targetPos,
                    headcrabType = headcrabType,
                    headcrabCount = headcrabCount,
                    delay = delay,
                    flags = flags
                };

                if (delay > 0)
                {
                    Instance.StartCoroutine(Instance.DelayedNetworkedStrike(strike, false));
                }
                else
                {
                    Instance.ExecuteStrike(strike, false, false); // Don't send network event again
                }

                Debug.Log($"[NETWORKING] Received and executed canister strike at {targetPos}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[NETWORKING] Failed to handle canister strike: {ex.Message}");
            }
        }

        public static void HandleCanisterBarrageReceived(string barrageId, string strikeIntervalStr, string randomizeOrderStr, string strikeData)
        {
            if (Instance == null) return;

            try
            {
                float strikeInterval = float.Parse(strikeIntervalStr);
                bool randomizeOrder = bool.Parse(randomizeOrderStr);

                List<CanisterStrike> strikes = new List<CanisterStrike>();
                string[] strikeInfos = strikeData.Split('&');

                foreach (string strikeInfo in strikeInfos)
                {
                    string[] parts = strikeInfo.Split('|');
                    Vector3 targetPos = GPhys.PhysNetwork.PhysNetworking.ParseVector3(parts[0]);
                    HeadcrabType headcrabType = (HeadcrabType)int.Parse(parts[1]);
                    int headcrabCount = int.Parse(parts[2]);
                    float delay = float.Parse(parts[3]);
                    HeadcrabCanisterFlags flags = (HeadcrabCanisterFlags)int.Parse(parts[4]);

                    strikes.Add(new CanisterStrike
                    {
                        targetPosition = targetPos,
                        headcrabType = headcrabType,
                        headcrabCount = headcrabCount,
                        delay = delay,
                        flags = flags
                    });
                }

                CanisterBarrage barrage = new CanisterBarrage
                {
                    barrageId = barrageId,
                    strikeInterval = strikeInterval,
                    randomizeOrder = randomizeOrder,
                    strikes = strikes
                };

                // Execute barrage without sending network event
                if (!Instance.activeBarrages.ContainsKey(barrage.barrageId))
                {
                    Coroutine barrageCoroutine = Instance.StartCoroutine(Instance.ExecuteBarrage(barrage, false));
                    Instance.activeBarrages[barrage.barrageId] = barrageCoroutine;
                }

                Debug.Log($"[NETWORKING] Received and executed canister barrage '{barrageId}'");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[NETWORKING] Failed to handle canister barrage: {ex.Message}");
            }
        }

        private IEnumerator DelayedNetworkedStrike(CanisterStrike strike, bool wasMine = true)
        {
            yield return new WaitForSeconds(strike.delay);
            ExecuteStrike(strike, false, wasMine); // Don't send network event again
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
