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

using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types.Objects;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.GameModes
{
    /// <summary>
    /// A gamemode where a residence cascade of events occurs, and the player has to fight off a ton of enemies.
    /// </summary>
    public class Cascade : CGPhysGameMode
    {
        public int initialWaveSize = 5;
        public int waveIncrease = 3;
        public float timeBetweenWaves = 15f;
        public float spawnRadius = 18f;
        public float intermissionTime = 10f;
        public int maxWaves = 10;

        private int currentWave = 0;
        private int enemiesAlive = 0;
        private bool inIntermission = false;
        private float intermissionTimer = 0f;
        private List<GNPC> spawnedEnemies = new List<GNPC>();

        private Transform playerTransform;

        private static readonly Vector3[] predefinedSpawnPoints = new Vector3[]
        {
                new Vector3(10f, 1.5f, 10f),
                new Vector3(-10f, 1.5f, 10f),
                new Vector3(10f, 1.5f, -10f),
                new Vector3(-10f, 1.5f, -10f),
                new Vector3(0f, 1.5f, 18f),
                new Vector3(0f, 1.5f, -18f),
                new Vector3(18f, 1.5f, 0f),
                new Vector3(-18f, 1.5f, 0f),
                new Vector3(8f, 1.5f, 15f),
                new Vector3(-8f, 1.5f, -15f)
        };

        public Cascade() : base("Cascade")
        {
        }

        public override void OnGameStart()
        {
            base.OnGameStart();
            currentWave = 0;
            enemiesAlive = 0;
            inIntermission = false;
            intermissionTimer = 0f;
            spawnedEnemies.Clear();
            playerTransform = GorillaTagger.Instance != null ? GorillaTagger.Instance.bodyCollider.transform : null;
            StartNextWave();
        }

        public override void OnGameEnd()
        {
            base.OnGameEnd();
            CleanupEnemies();
        }

        public override void GameUpdate()
        {
            if (inIntermission)
            {
                intermissionTimer -= Time.deltaTime;
                if (intermissionTimer <= 0f)
                {
                    inIntermission = false;
                    StartNextWave();
                }
                return;
            }

            // Remove dead enemies from list
            spawnedEnemies.RemoveAll(e => e == null || e.IsDead);

            enemiesAlive = spawnedEnemies.Count;

            if (enemiesAlive == 0 && !inIntermission)
            {
                if (currentWave >= maxWaves)
                {
                    EndGame();
                }
                else
                {
                    inIntermission = true;
                    intermissionTimer = intermissionTime;
                }
            }
        }

        public override void IntermissionUpdate()
        {
            // Could show UI or countdown here
        }

        public override void StartGame()
        {
            base.StartGame();
        }

        public override void EndGame()
        {
            base.EndGame();
            CleanupEnemies();
        }

        private void StartNextWave()
        {
            currentWave++;
            int numToSpawn = initialWaveSize + (currentWave - 1) * waveIncrease;
            for (int i = 0; i < numToSpawn; i++)
            {
                Vector3 spawnPos = GetSpawnPosition();
                Quaternion rot = Quaternion.identity;
                GNPC enemy = SpawnRandomEnemy(spawnPos, rot);
                if (enemy != null)
                {
                    spawnedEnemies.Add(enemy);
                    enemy.OnDeath += OnEnemyDeath;
                }
            }
        }

        private void OnEnemyDeath(GNPC npc)
        {
            // Will be cleaned up in GameUpdate
        }

        private void CleanupEnemies()
        {
            foreach (var enemy in spawnedEnemies)
            {
                if (enemy != null && !enemy.IsDead)
                {
                    enemy.TakeDamage(float.MaxValue);
                }
            }
            spawnedEnemies.Clear();
        }

        private Vector3 GetSpawnPosition()
        {
            int idx = UnityEngine.Random.Range(0, predefinedSpawnPoints.Length);
            Vector3 pos = predefinedSpawnPoints[idx];
            return pos;
        }

        private GNPC SpawnRandomEnemy(Vector3 pos, Quaternion rot)
        {
            return Plugin.Instance.spawnRandomNPC(pos, rot, new Type[] { typeof(ClassicStrider) });
        }
    }
}
