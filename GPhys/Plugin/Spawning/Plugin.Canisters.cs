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

using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Objects;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys
{
    public partial class Plugin
    {
        public void InitializeCanisterSystem()
        {
            // grab the assets out of the bundle
            HeadcrabCanisterPrefab = LoadAsset<GameObject>("HeadcrabCanOfBeans_P");
            CanisterLaunchSound = LoadAsset<AudioClip>("hc_launch");
            CanisterExplosionSound = LoadAsset<AudioClip>("hc_explosion");
            CanisterIncomingSound = LoadAsset<AudioClip>("hc_incoming");
            CanisterOpenSound = LoadAsset<AudioClip>("headcrab_canister_open1");
            CanisterAfterLandingSound = LoadAsset<AudioClip>("hc_hiss");
            CanisterSirenSound = LoadAsset<AudioClip>("headcrab_canister_ambient4");
            CanisterAlarmSound = CanisterSirenSound;

            // hand the canister its things
            HeadcrabCanister.launchSound = CanisterLaunchSound;
            HeadcrabCanister.explosionSound = CanisterExplosionSound;
            HeadcrabCanister.incomingSound = CanisterIncomingSound;
            HeadcrabCanister.openSound = CanisterOpenSound;
            HeadcrabCanister.afterLandingSound = CanisterAfterLandingSound;

            // hand the manager its things too
            HeadcrabCanisterManager.InitializeManagerResources(
                canisterPrefab: HeadcrabCanisterPrefab,
                siren: CanisterSirenSound,
                alarm: CanisterAlarmSound,
                barrages: CreateDefaultBarrages()
            );

            // and make the actual manager
            GameObject managerObj = new GameObject("HeadcrabCanisterManager");
            managerObj.AddComponent<HeadcrabCanisterManager>();

            Log.Info("HeadcrabCanister system initialized successfully");
        }

        private List<CanisterBarrage> CreateDefaultBarrages()
        {
            List<CanisterBarrage> barrages = new List<CanisterBarrage>();

            // lil one
            CanisterBarrage smallAttack = new CanisterBarrage
            {
                barrageId = "small_attack",
                strikeInterval = 1f,
                randomizeOrder = false,
                strikes = new List<CanisterStrike>(),
            };

            // medium one
            CanisterBarrage mediumAttack = new CanisterBarrage
            {
                barrageId = "medium_attack",
                strikeInterval = 0.8f,
                randomizeOrder = true,
                strikes = new List<CanisterStrike>()
            };

            // oh thats a lot of crabs
            CanisterBarrage largeAttack = new CanisterBarrage
            {
                barrageId = "large_attack",
                strikeInterval = 0.5f,
                randomizeOrder = true,
                strikes = new List<CanisterStrike>()
            };

            barrages.Add(smallAttack);
            barrages.Add(mediumAttack);
            barrages.Add(largeAttack);

            return barrages;
        }

        public GameObject SpawnHeadcrabCanister(Vector3 targetPosition, HeadcrabType headcrabType = HeadcrabType.Normal, int headcrabCount = 6)
        {
            // canisters travel as strike events, so a peer asking for the object itself would only start a second one.
            if (PhysNetworking.IsSpawningReplica || !HeadcrabCanisterManager.Instance) return null;
            var canister = HeadcrabCanisterManager.Instance.LaunchSingleStrike(targetPosition, headcrabType, headcrabCount);
            return canister ? canister.gameObject : null;
        }
    }
}