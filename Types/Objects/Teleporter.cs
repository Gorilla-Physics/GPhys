using GPhys.Types.Patches;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Teleporter : MonoBehaviour
    {
        public enum TeleporterType
        {
            Scene,
            Positon
        }
        public TeleporterType teleporterType = TeleporterType.Positon;
        public string sceneName = "TestScene";
        public Vector3 position = Vector3.zero;

        public void OnTriggerEnter(Collider other)
        {
            if(other != GorillaTagger.Instance.bodyCollider && other != GorillaTagger.Instance.headCollider) return;
            if (teleporterType == TeleporterType.Scene)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
            }
            else if (teleporterType == TeleporterType.Positon)
            {
                TeleportPatch.TeleportGTPlayer(position, true);
            }
            else
            {
                Debug.LogError($"[Teleporter] Unknown TeleporterType: {teleporterType}");
                Debug.LogError($"[Teleporter] How did you even get here? There are only two possible types? are you that fucking stupid?");
            }
        }
    }
}
