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
using System.Collections.Generic;
using System.Text;
using System.Net.Http;
using System.Threading.Tasks;
using UnityEngine;
using System.Globalization;
using GPhys.Types.Objects.FlyingNPCs;

namespace GPhys.Types
{
    public class LiveEventSystem : Singleton<LiveEventSystem>
    {
        public class GunshipEvent : GunShip.GunShipSequence
        {
            public bool didBellyCannonAttack = false;
            public GunshipEvent(GunShip gunShip) : base(gunShip)
            {
            }

            public override void OnStart()
            {
                gunShip.useOverrideTargetPosition = true;

                base.OnStart();
            }

            public override void OnUpdate()
            {
                Vector3 target = new Vector3(-18.8226f, 19.7303f, -123.2665f);
                gunShip.overrideTargetPosition = target;

                if (gunShip.transform.position.isCloseTo(target, 5f) && !didBellyCannonAttack)
                {
                    gunShip.StartCoroutine(gunShip.BellyCannonAttackRoutine(target));
                    didBellyCannonAttack = true;
                }
                base.OnUpdate();
            }

            public override bool ShouldTrigger()
            {
                return true;
            }
        }

        private const string EVENT_URL = "https://quantumleapstudios.org/gt_bundles/gphysevents.gpliveevent";

        public Dictionary<(LiveEvent, LiveEventStage), Action<LiveEventStage>> builtInEvents = new Dictionary<(LiveEvent, LiveEventStage), Action<LiveEventStage>>();

        private LiveEvent currentEvent;
        private bool isEventActive;
        private float stageTimer;

        private bool debugMode = true;

        public event Action<LiveEvent> OnEventStarted;
        public event Action<LiveEventStage> OnStageChanged;
        public event Action OnEventEnded;

        public GunShip eventShip;

        public void Init()
        {
            DontDestroyOnLoad(gameObject);
            LoadLiveEvent();
        }

        private void Update()
        {
            if (isEventActive && currentEvent != null)
            {
                UpdateEventProgress();
            }
        }

        public void TestForceEvent()
        {
            if (currentEvent != null)
            {
                StartEvent();
            }
            else
            {
                Debug.LogWarning("[LiveEventSystem] No event data loaded to force start.");
            }
        }

        private async void LoadLiveEvent()
        {
            try
            {
                using (var client = new HttpClient())
                {
                    client.Timeout = TimeSpan.FromSeconds(10);
                    string eventData = await client.GetStringAsync(EVENT_URL);

                    if (debugMode)
                        Debug.Log($"[LiveEventSystem] Downloaded event data: {eventData}");

                    ParseEventData(eventData);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LiveEventSystem] Failed to download event: {ex.Message}");
            }

            // setup the built-in events dictionary with the current event and its stages
            if (currentEvent != null)
            {
                foreach (var stage in currentEvent.Stages)
                {
                    switch(stage.Name)
                    {
                        case "GunshipApproach":
                            builtInEvents[(currentEvent, stage)] = (s) =>
                            {
                                Debug.Log($"[BuiltInEvent] Triggered action for {s.Name}");
                                if (eventShip == null)
                                {
                                    eventShip = (GunShip)Plugin.Instance.SpawnGunship(new Vector3(-78.8226f, 329.7303f, -123.2665f), Quaternion.identity, true);
                                    eventShip.AddSequence(new GunshipEvent(eventShip));
                                }
                            };
                            break;
                    }
                }
            }
        }

        private void ParseEventData(string data)
        {
            var lines = data.Split('\n');
            var eventData = new Dictionary<string, string>();
            var stages = new List<LiveEventStage>();

            string currentSection = "";

            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith(";")) continue;

                if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                {
                    currentSection = trimmed.Substring(1, trimmed.Length - 2);
                    continue;
                }

                var parts = trimmed.Split('=');
                if (parts.Length != 2) continue;

                var key = parts[0].Trim();
                var value = parts[1].Trim();

                if (currentSection == "EVENT")
                {
                    eventData[key] = value;
                }
                else if (currentSection.StartsWith("STAGE"))
                {
                    if (key == "name" || key == "duration" || key == "description")
                    {
                        var stageIndex = int.Parse(currentSection.Replace("STAGE", "")) - 1;
                        while (stages.Count <= stageIndex)
                        {
                            stages.Add(new LiveEventStage());
                        }

                        if (key == "name") stages[stageIndex].Name = value;
                        else if (key == "duration") stages[stageIndex].Duration = float.Parse(value);
                        else if (key == "description") stages[stageIndex].Description = value;
                    }
                }
            }

            if (eventData.ContainsKey("name") && eventData.ContainsKey("date"))
            {
                currentEvent = new LiveEvent
                {
                    Name = eventData["name"],
                    Date = DateTime.ParseExact(eventData["date"], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                    Stages = stages.ToArray(),
                    Version = eventData.ContainsKey("version") ? eventData["version"] : "1.0"
                };

                CheckEventStatus();
            }
        }

        private void CheckEventStatus()
        {
            if (currentEvent == null) return;

            var now = DateTime.Now;
            var eventStart = currentEvent.Date;
            var totalDuration = 0f;

            foreach (var stage in currentEvent.Stages)
            {
                totalDuration += stage.Duration;
            }

            var eventEnd = eventStart.AddSeconds(totalDuration);

            if (now >= eventStart && now <= eventEnd)
            {
                StartEvent();
                JoinEventInProgress();
            }
            else if (debugMode)
            {
                Debug.Log($"[LiveEventSystem] Event '{currentEvent.Name}' not active. Current: {now}, Start: {eventStart}, End: {eventEnd}");
            }
        }

        private void StartEvent()
        {
            if (isEventActive) return;

            isEventActive = true;
            stageTimer = 0f;
            currentEvent.CurrentStageIndex = 0;

            Debug.Log($"[LiveEventSystem] Starting event: {currentEvent.Name}");
            OnEventStarted?.Invoke(currentEvent);
            // start
            builtInEvents.TryGetValue((currentEvent, currentEvent.Stages[0]), out var startAction);
            startAction?.Invoke(currentEvent.Stages[0]);
        }

        private void JoinEventInProgress()
        {
            var now = DateTime.Now;
            var elapsed = (float)(now - currentEvent.Date).TotalSeconds;

            float stageTime = 0f;
            for (int i = 0; i < currentEvent.Stages.Length; i++)
            {
                if (elapsed <= stageTime + currentEvent.Stages[i].Duration)
                {
                    currentEvent.CurrentStageIndex = i;
                    stageTimer = elapsed - stageTime;

                    Debug.Log($"[LiveEventSystem] Joining event in progress - Stage {i + 1}: {currentEvent.Stages[i].Name}");
                    OnStageChanged?.Invoke(currentEvent.Stages[i]);
                    break;
                }
                stageTime += currentEvent.Stages[i].Duration;
            }
        }

        private void UpdateEventProgress()
        {
            stageTimer += Time.deltaTime;

            var currentStage = currentEvent.Stages[currentEvent.CurrentStageIndex];
            if (stageTimer >= currentStage.Duration)
            {
                NextStage();
            }
        }

        private void NextStage()
        {
            currentEvent.CurrentStageIndex++;
            stageTimer = 0f;

            if (currentEvent.CurrentStageIndex >= currentEvent.Stages.Length)
            {
                EndEvent();
                return;
            }

            var newStage = currentEvent.Stages[currentEvent.CurrentStageIndex];
            Debug.Log($"[LiveEventSystem] Stage changed: {newStage.Name}");
            OnStageChanged?.Invoke(newStage);
        }

        private void EndEvent()
        {
            isEventActive = false;
            Debug.Log($"[LiveEventSystem] Event ended: {currentEvent.Name}");
            OnEventEnded?.Invoke();
        }

        public LiveEvent GetCurrentEvent() => currentEvent;
        public bool IsEventActive() => isEventActive;
        public float GetStageProgress() => currentEvent != null && currentEvent.CurrentStageIndex < currentEvent.Stages.Length
            ? stageTimer / currentEvent.Stages[currentEvent.CurrentStageIndex].Duration : 0f;
    }

    [Serializable]
    public class LiveEvent
    {
        public string Name;
        public DateTime Date;
        public LiveEventStage[] Stages;
        public string Version;
        public int CurrentStageIndex;
    }

    [Serializable]
    public class LiveEventStage
    {
        public string Name;
        public float Duration;
        public string Description;
    }
}
