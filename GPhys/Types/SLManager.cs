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

using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types.Campaign;
using GPhys.Types.Objects;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace GPhys.Types
{
    public class SLManager : Singleton<SLManager>
    {
        #region Constants

        private const string SAVE_FOLDER = "GPhysSaves";
        private const string CAMPAIGN_SAVE_FILE = "campaign_progress.json";
        private const string HEV_SAVE_FILE = "hev_suit_data.json";
        private const string WORLD_SAVE_FILE = "world_state.json";
        private const string SETTINGS_SAVE_FILE = "game_settings.json";

        #endregion Constants

        #region Properties

        public string SaveDirectory { get; private set; }
        public bool AutoSaveEnabled { get; set; } = true;
        public float AutoSaveInterval { get; set; } = 300f;

        private float lastAutoSaveTime = 0f;
        private bool isInitialized = false;

        #endregion Properties

        #region Save Data Structures

        [Serializable]
        public class CampaignSaveData
        {
            public string currentChapterId;
            public string currentMapId;
            public string currentRoomId;
            public Vector3 playerPosition;
            public Quaternion playerRotation;
            public bool isInCampaignMode;
            public float gameTime;
            public DateTime saveTime;
            public Dictionary<string, object> chapterProgress = new Dictionary<string, object>();
            public Dictionary<string, bool> triggersActivated = new Dictionary<string, bool>();
        }

        [Serializable]
        public class HEVSuitSaveData
        {
            public bool hevEquipped;
            public float currentHealth;
            public Dictionary<string, bool> modulesEquipped = new Dictionary<string, bool>();
            public Dictionary<string, float> moduleData = new Dictionary<string, float>();
            public HEVSuit.SuitIntroStage currentIntroStage;
            public List<string> unlockedSequences = new List<string>();
            public DateTime lastEquipTime;
        }

        [Serializable]
        public class WorldSaveData
        {
            public List<SpawnedObjectData> spawnedObjects = new List<SpawnedObjectData>();
            public List<NPCSaveData> activeNPCs = new List<NPCSaveData>();
            public Dictionary<string, Vector3> destructibleObjectStates = new Dictionary<string, Vector3>();
            public List<string> collectedItems = new List<string>();
            public Dictionary<string, object> worldVariables = new Dictionary<string, object>();
        }

        [Serializable]
        public class SpawnedObjectData
        {
            public string objectName;
            public string objectType;
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 scale;
            public Dictionary<string, object> customData = new Dictionary<string, object>();
        }

        [Serializable]
        public class NPCSaveData
        {
            public string npcType;
            public string npcId;
            public Vector3 position;
            public Quaternion rotation;
            public float currentHealth;
            public float maxHealth;
            public string currentState;
            public bool isDead;
            public Dictionary<string, object> stateData = new Dictionary<string, object>();
        }

        [Serializable]
        public class GameSettingsData
        {
            public float masterVolume = 1f;
            public float musicVolume = 1f;
            public float sfxVolume = 1f;
            public bool enableCaptions = true;
            public string preferredGameMode = "Default";
            public Dictionary<string, object> customSettings = new Dictionary<string, object>();
        }

        #endregion Save Data Structures

        #region Initialization

        protected override void Awake()
        {
            base.Awake();
            Initialize();
        }

        private void Initialize()
        {
            if (isInitialized) return;

            SaveDirectory = Path.Combine(Application.persistentDataPath, SAVE_FOLDER);
            Directory.CreateDirectory(SaveDirectory);

            Debug.Log($"[SLManager] Initialized save directory: {SaveDirectory}");
            isInitialized = true;
        }

        private void Update()
        {
            if (!isInitialized) return;

            if (AutoSaveEnabled && Time.time - lastAutoSaveTime >= AutoSaveInterval)
            {
                if (CampaignManager.IsInCampaignMode())
                {
                    AutoSave();
                }
            }
        }

        #endregion Initialization

        #region Campaign Save/Load

        public bool SaveCampaignProgress(string saveSlot = "autosave")
        {
            try
            {
                if (!CampaignManager.IsInCampaignMode())
                {
                    Debug.LogWarning("[SLManager] Cannot save campaign progress - not in campaign mode.");
                    return false;
                }

                var saveData = new CampaignSaveData
                {
                    currentChapterId = CampaignManager.Instance.CurrentChapter?.Id,
                    currentMapId = CampaignManager.Instance.CurrentMap?.Id,
                    currentRoomId = CampaignManager.Instance.CurrentRoom?.Id,
                    playerPosition = GTPlayer.Instance.transform.position,
                    playerRotation = GTPlayer.Instance.transform.rotation,
                    isInCampaignMode = true,
                    gameTime = Time.time,
                    saveTime = DateTime.Now
                };

                string savePath = Path.Combine(SaveDirectory, $"{saveSlot}_{CAMPAIGN_SAVE_FILE}");
                string json = JsonConvert.SerializeObject(saveData, Formatting.Indented);
                File.WriteAllText(savePath, json);

                Debug.Log($"[SLManager] Campaign progress saved to: {savePath}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SLManager] Failed to save campaign progress: {e.Message}");
                return false;
            }
        }

        public bool LoadCampaignProgress(string saveSlot = "autosave")
        {
            try
            {
                string savePath = Path.Combine(SaveDirectory, $"{saveSlot}_{CAMPAIGN_SAVE_FILE}");
                if (!File.Exists(savePath))
                {
                    Debug.LogWarning($"[SLManager] Campaign save file not found: {savePath}");
                    return false;
                }

                string json = File.ReadAllText(savePath);
                var saveData = JsonConvert.DeserializeObject<CampaignSaveData>(json);

                if (saveData.isInCampaignMode)
                {
                    var chapterTypes = System.Reflection.Assembly.GetExecutingAssembly()
                        .GetTypes()
                        .Where(t => typeof(CampaignChapter).IsAssignableFrom(t) && !t.IsAbstract);

                    foreach (var chapterType in chapterTypes)
                    {
                        var tempChapter = (CampaignChapter)Activator.CreateInstance(chapterType);
                        if (tempChapter.Id == saveData.currentChapterId)
                        {
                            CampaignManager.EnterCampaignMode(chapterType);

                            StartCoroutine(DelayedPlayerRestore(saveData.playerPosition, saveData.playerRotation));

                            Debug.Log($"[SLManager] Campaign progress loaded from: {savePath}");
                            return true;
                        }
                    }
                }

                Debug.LogWarning($"[SLManager] Could not restore campaign state from save data.");
                return false;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SLManager] Failed to load campaign progress: {e.Message}");
                return false;
            }
        }

        private System.Collections.IEnumerator DelayedPlayerRestore(Vector3 position, Quaternion rotation)
        {
            yield return new WaitForSeconds(1f);
            GTPlayer.Instance.transform.position = position;
            GTPlayer.Instance.transform.rotation = rotation;
        }

        #endregion Campaign Save/Load

        #region HEV Suit Save/Load

        public bool SaveHEVSuitData(string saveSlot = "autosave")
        {
            try
            {
                if (HEVSuit.Instance == null)
                {
                    Debug.LogWarning("[SLManager] Cannot save HEV suit data - HEVSuit instance not found.");
                    return false;
                }

                var saveData = new HEVSuitSaveData
                {
                    hevEquipped = HEVSuit.Instance.hevEquiped,
                    currentHealth = GTHealth.Instance.currentHealth,
                    currentIntroStage = HEVSuit.Instance.currentIntroStage,
                    lastEquipTime = DateTime.Now
                };

                foreach (var extension in HEVSuit.Instance.extensions)
                {
                    if (extension != null)
                    {
                        string extensionType = extension.GetType().Name;
                        saveData.modulesEquipped[extensionType] = true;
                    }
                }

                string savePath = Path.Combine(SaveDirectory, $"{saveSlot}_{HEV_SAVE_FILE}");
                string json = JsonConvert.SerializeObject(saveData, Formatting.Indented);
                File.WriteAllText(savePath, json);

                Debug.Log($"[SLManager] HEV suit data saved to: {savePath}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SLManager] Failed to save HEV suit data: {e.Message}");
                return false;
            }
        }

        public bool LoadHEVSuitData(string saveSlot = "autosave")
        {
            try
            {
                string savePath = Path.Combine(SaveDirectory, $"{saveSlot}_{HEV_SAVE_FILE}");
                if (!File.Exists(savePath))
                {
                    Debug.LogWarning($"[SLManager] HEV suit save file not found: {savePath}");
                    return false;
                }

                string json = File.ReadAllText(savePath);
                var saveData = JsonConvert.DeserializeObject<HEVSuitSaveData>(json);

                if (HEVSuit.Instance == null)
                {
                    Debug.LogWarning("[SLManager] Cannot restore HEV suit data - HEVSuit instance not found.");
                    return false;
                }

                HEVSuit.Instance.hevEquiped = saveData.hevEquipped;
                HEVSuit.Instance.currentIntroStage = saveData.currentIntroStage;
                GTHealth.Instance.currentHealth = saveData.currentHealth;

                Debug.Log($"[SLManager] HEV suit data loaded from: {savePath}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SLManager] Failed to load HEV suit data: {e.Message}");
                return false;
            }
        }

        #endregion HEV Suit Save/Load

        #region World State Save/Load

        public bool SaveWorldState(string saveSlot = "autosave")
        {
            try
            {
                var saveData = new WorldSaveData();

                foreach (var obj in Plugin.Instance.createdObjects)
                {
                    if (obj != null)
                    {
                        var objData = new SpawnedObjectData
                        {
                            objectName = obj.name,
                            objectType = obj.GetComponent<MonoBehaviour>()?.GetType().Name ?? "GameObject",
                            position = obj.transform.position,
                            rotation = obj.transform.rotation,
                            scale = obj.transform.localScale
                        };
                        saveData.spawnedObjects.Add(objData);
                    }
                }

                foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                {
                    if (npc != null)
                    {
                        var npcData = new NPCSaveData
                        {
                            npcType = npc.GetType().Name,
                            npcId = npc.gameObject.GetInstanceID().ToString(),
                            position = npc.transform.position,
                            rotation = npc.transform.rotation,
                            currentHealth = npc.CurrentHealth,
                            maxHealth = npc.maxHealth,
                            currentState = npc.GetCurrentState(),
                            isDead = npc.IsDead
                        };
                        saveData.activeNPCs.Add(npcData);
                    }
                }

                string savePath = Path.Combine(SaveDirectory, $"{saveSlot}_{WORLD_SAVE_FILE}");
                string json = JsonConvert.SerializeObject(saveData, Formatting.Indented);
                File.WriteAllText(savePath, json);

                Debug.Log($"[SLManager] World state saved to: {savePath}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SLManager] Failed to save world state: {e.Message}");
                return false;
            }
        }

        public bool LoadWorldState(string saveSlot = "autosave")
        {
            try
            {
                string savePath = Path.Combine(SaveDirectory, $"{saveSlot}_{WORLD_SAVE_FILE}");
                if (!File.Exists(savePath))
                {
                    Debug.LogWarning($"[SLManager] World save file not found: {savePath}");
                    return false;
                }

                string json = File.ReadAllText(savePath);
                var saveData = JsonConvert.DeserializeObject<WorldSaveData>(json);

                Plugin.Instance.Cleanup();

                foreach (var objData in saveData.spawnedObjects)
                {
                    try
                    {
                        Plugin.Instance.SpawnObjectWithName(objData.objectName, objData.position, objData.rotation);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"[SLManager] Failed to restore object {objData.objectName}: {e.Message}");
                    }
                }

                Debug.Log($"[SLManager] World state loaded from: {savePath}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SLManager] Failed to load world state: {e.Message}");
                return false;
            }
        }

        #endregion World State Save/Load

        #region Settings Save/Load

        public bool SaveGameSettings()
        {
            try
            {
                var saveData = new GameSettingsData
                {
                    masterVolume = Plugin.Instance.GetMasterVolume(),
                    musicVolume = Plugin.Instance.GetVolume("Music"),
                    sfxVolume = Plugin.Instance.GetVolume("Sound"),
                    enableCaptions = Plugin.ShouldUseCaptions.Value,
                    preferredGameMode = Plugin.Instance.currentGameMode
                };

                string savePath = Path.Combine(SaveDirectory, SETTINGS_SAVE_FILE);
                string json = JsonConvert.SerializeObject(saveData, Formatting.Indented);
                File.WriteAllText(savePath, json);

                Debug.Log($"[SLManager] Game settings saved to: {savePath}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SLManager] Failed to save game settings: {e.Message}");
                return false;
            }
        }

        public bool LoadGameSettings()
        {
            try
            {
                string savePath = Path.Combine(SaveDirectory, SETTINGS_SAVE_FILE);
                if (!File.Exists(savePath))
                {
                    Debug.LogWarning($"[SLManager] Settings save file not found: {savePath}");
                    return false;
                }

                string json = File.ReadAllText(savePath);
                var saveData = JsonConvert.DeserializeObject<GameSettingsData>(json);

                Plugin.Instance.currentGameMode = saveData.preferredGameMode;

                Debug.Log($"[SLManager] Game settings loaded from: {savePath}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SLManager] Failed to load game settings: {e.Message}");
                return false;
            }
        }

        #endregion Settings Save/Load

        #region Utility Methods

        public void AutoSave()
        {
            if (CampaignManager.IsInCampaignMode())
            {
                SaveCampaignProgress("autosave");
                SaveHEVSuitData("autosave");
                SaveWorldState("autosave");
            }
            SaveGameSettings();

            lastAutoSaveTime = Time.time;
            Debug.Log("[SLManager] Auto-save completed.");
        }

        public bool SaveComplete(string saveSlot)
        {
            bool success = true;
            success &= SaveCampaignProgress(saveSlot);
            success &= SaveHEVSuitData(saveSlot);
            success &= SaveWorldState(saveSlot);
            success &= SaveGameSettings();

            if (success)
            {
                Debug.Log($"[SLManager] Complete save successful for slot: {saveSlot}");
            }
            else
            {
                Debug.LogError($"[SLManager] Some save operations failed for slot: {saveSlot}");
            }

            return success;
        }

        public bool LoadComplete(string saveSlot)
        {
            bool success = true;
            success &= LoadCampaignProgress(saveSlot);
            success &= LoadHEVSuitData(saveSlot);
            success &= LoadWorldState(saveSlot);
            success &= LoadGameSettings();

            if (success)
            {
                Debug.Log($"[SLManager] Complete load successful for slot: {saveSlot}");
            }
            else
            {
                Debug.LogError($"[SLManager] Some load operations failed for slot: {saveSlot}");
            }

            return success;
        }

        public List<string> GetAvailableSaveSlots()
        {
            var saveSlots = new List<string>();

            try
            {
                var files = Directory.GetFiles(SaveDirectory, $"*_{CAMPAIGN_SAVE_FILE}");
                foreach (var file in files)
                {
                    string fileName = Path.GetFileName(file);
                    string slotName = fileName.Replace($"_{CAMPAIGN_SAVE_FILE}", "");
                    saveSlots.Add(slotName);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[SLManager] Failed to get available save slots: {e.Message}");
            }

            return saveSlots;
        }

        public bool DeleteSave(string saveSlot)
        {
            try
            {
                var filesToDelete = new[]
                {
                    Path.Combine(SaveDirectory, $"{saveSlot}_{CAMPAIGN_SAVE_FILE}"),
                    Path.Combine(SaveDirectory, $"{saveSlot}_{HEV_SAVE_FILE}"),
                    Path.Combine(SaveDirectory, $"{saveSlot}_{WORLD_SAVE_FILE}")
                };

                foreach (var file in filesToDelete)
                {
                    if (File.Exists(file))
                    {
                        File.Delete(file);
                    }
                }

                Debug.Log($"[SLManager] Save slot deleted: {saveSlot}");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[SLManager] Failed to delete save slot {saveSlot}: {e.Message}");
                return false;
            }
        }

        #endregion Utility Methods
    }
}
