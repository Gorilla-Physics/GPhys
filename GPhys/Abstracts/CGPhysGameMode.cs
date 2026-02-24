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

using GorillaNetworking;
using GPhys;
using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types;
using UnityEngine;

namespace GPhys.Abstracts
{
    public abstract class CGPhysGameMode : MonoBehaviour
    {
        public string Name { get; private set; }
        public bool isGameActive { get; protected set; } = false;

        public CGPhysGameMode(string name)
        { Name = name; }

        public virtual void OnGameStart()
        {
            Debug.Log($"Game mode {Name} started.");
        }

        public virtual void OnGameEnd()
        {
            Debug.Log($"Game mode {Name} ended.");
        }

        public virtual void GameUpdate()
        {
        }

        public void SetGameMode()
        {
            GorillaComputer.instance.currentGameMode.Value = $"GPHYS_{Name}";
        }

        public virtual void IntermissionUpdate()
        {
        }

        public virtual void StartGame()
        {
            isGameActive = true;
            OnGameStart();
        }

        public virtual void EndGame()
        {
            isGameActive = false;
            OnGameEnd();
        }

        public void Update()
        {
            if (isGameActive)
            {
                GameUpdate();
            }
            else
            {
                IntermissionUpdate();
            }
        }
    }
}
