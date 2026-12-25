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
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class GlobalPlayerManager : Singleton<GlobalPlayerManager>
    {
        public List<VRRig> ActiveRigs = new List<VRRig>();

        private static System.Reflection.FieldInfo _activeRigsField;
        private static bool _fieldInitialized = false;

        private List<VRRig> _cachedRigs = new List<VRRig>();
        private readonly List<VRRig> _combinedRigs = new List<VRRig>();
        private float _lastUpdateTime = -1f;
        private const float UPDATE_INTERVAL = 0.3f;
        private int _lastKnownRigCount = 0;
        private bool _hasChanges = false;

        public void Update()
        {
            if (UnityEngine.Time.time - _lastUpdateTime < UPDATE_INTERVAL)
                return;

            _lastUpdateTime = UnityEngine.Time.time;

            if (!_fieldInitialized)
            {
                InitializeReflection();
                if (_activeRigsField == null)
                    return;
            }

            var rigs = _activeRigsField.GetValue(null) as List<VRRig>;
            if (rigs == null)
                return;
            if (GPhys.Types.Networking.GhostPlayers.Count > 0)
            {
                _combinedRigs.Clear();
                _combinedRigs.AddRange(rigs);
                GPhys.Types.Networking.GhostPlayers.AppendRigs(_combinedRigs);
                rigs = _combinedRigs;
            }

            if (!HasRigListChanged(rigs))
                return;

            UpdateActiveRigsList(rigs);

            Log.Info($"[GlobalPlayerManager] Updated active rigs list. Total rigs: {ActiveRigs.Count}");
            for (int i = 0; i < ActiveRigs.Count; i++)
            {
                var rig = ActiveRigs[i];
                if (rig != null)
                    Log.Info($"[GlobalPlayerManager] Rig {i}: {rig.playerNameVisible} (InstanceID: {rig.GetInstanceID()})");
            }
        }

        private void InitializeReflection()
        {
            try
            {
                var vrrigCacheType = typeof(VRRigCache);
                _activeRigsField = vrrigCacheType.GetField("m_activeRigs",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                _fieldInitialized = true;
            }
            catch (Exception ex)
            {
                Log.Error($"[GlobalPlayerManager] Failed to initialize reflection: {ex.Message}");
                _fieldInitialized = true; 
            }
        }

        private bool HasRigListChanged(List<VRRig> sourceRigs)
        {
            if (sourceRigs.Count != _lastKnownRigCount)
            {
                _lastKnownRigCount = sourceRigs.Count;
                return true;
            }

            if (!_hasChanges && UnityEngine.Random.value > 0.1f) 
                return false;

            if (ActiveRigs.Count != sourceRigs.Count)
                return true;

            for (int i = 0; i < sourceRigs.Count; i++)
            {
                if (i >= ActiveRigs.Count || !ReferenceEquals(ActiveRigs[i], sourceRigs[i]))
                    return true;
            }

            _hasChanges = false;
            return false;
        }

        private void UpdateActiveRigsList(List<VRRig> sourceRigs)
        {
            if (ActiveRigs.Capacity < sourceRigs.Count)
                ActiveRigs.Capacity = sourceRigs.Count + 4; 

            ActiveRigs.Clear();

            for (int i = 0; i < sourceRigs.Count; i++)
            {
                var rig = sourceRigs[i];
                if (rig != null) 
                    ActiveRigs.Add(rig);
            }

            _hasChanges = true;
        }

        public IReadOnlyList<VRRig> GetActiveRigs() => ActiveRigs;
        public int ActiveRigCount => ActiveRigs.Count;
        public VRRig this[int index] => ActiveRigs[index];
    }
}
