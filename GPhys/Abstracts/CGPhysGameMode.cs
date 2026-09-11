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

using GorillaNetworking;
using GPhys;
using GPhys.Abstracts;

using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types;
using UnityEngine;

namespace GPhys.Abstracts
{
    public abstract class CGPhysGameMode : MonoBehaviour
    {
        public static CGPhysGameMode currentGameMode { get; private set; }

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
            currentGameMode = this;
            GorillaComputer.instance.currentGameMode.Value = $"GPHYS_{Name}";
        }

        public virtual void IntermissionUpdate()
        {
        }

        public virtual void StartGame()
        {
            isGameActive = true;
            BroadcastGameModeEvent("start");
            OnGameStart();
        }

        public virtual void EndGame()
        {
            isGameActive = false;
            BroadcastGameModeEvent("end");
            OnGameEnd();
        }

        public virtual void OnNetworkGameModeEvent(string eventType, string senderId, params string[] args)
        {
            switch (eventType)
            {
                case "start":
                    if (!isGameActive)
                        StartGame();
                    break;
                case "end":
                    if (isGameActive)
                        EndGame();
                    break;
            }
        }

        protected void BroadcastGameModeEvent(string eventType, params string[] args)
        {
            PhysNetworking.SendNetwEvent("gamemode", Name, eventType, Photon.Pun.PhotonNetwork.LocalPlayer.UserId, string.Join(",", args));
        }

        public void Update()
        {
            if(GorillaComputer.instance.currentGameMode.Value != $"GPHYS_{Name}")
            {
                isGameActive = false;
                return;
            }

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
