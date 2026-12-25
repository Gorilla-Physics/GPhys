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

using GPhys.Types.GameModes;
using UnityEngine;

namespace GPhys.Abstracts
{
    public abstract class CGPhysGameMode : MonoBehaviour
    {
        public static CGPhysGameMode currentGameMode { get; internal set; }
        public string Name { get; }
        public bool isGameActive { get; private set; }

        protected CGPhysGameMode(string name) => Name = name;

        public static string GetCurrentGamemode() => GameModeManager.NativeRoomMode;

        public void Register(string title, string description, string icon, System.Type map = null, bool networked = false)
        {
            var manager = GameModeManager.Instance;
            if (!manager) throw new System.InvalidOperationException("GPhys has not initialized the game-mode manager.");
            manager.Register(this, title, description, icon, map, networked);
        }

        public void SetGameMode() => GameModeManager.Instance?.Select(this);
        public virtual void StartGame() => GameModeManager.Instance?.StartSelected(this);
        public virtual void EndGame() => GameModeManager.Instance?.SetRunning(this, false);
        public virtual void OnGameStart() { }
        public virtual void OnGameEnd() { }
        public virtual void GameUpdate() { }
        public virtual void IntermissionUpdate() { }
        public virtual void OnNetworkGameModeEvent(string eventType, string senderId, params string[] args) { }

        protected void BroadcastGameModeEvent(string eventType, params string[] args) =>
            GameModeManager.Instance?.SendEvent(this, eventType, args);

        internal void ApplyRunning(bool running)
        {
            if (isGameActive == running) return;
            isGameActive = running;
            if (running) OnGameStart();
            else OnGameEnd();
        }
    }
}
