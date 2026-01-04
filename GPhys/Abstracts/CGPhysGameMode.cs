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