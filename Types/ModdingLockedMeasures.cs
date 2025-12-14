using Photon.Pun;
using System;

namespace GPhys.Types
{
    public class ModdingLockedMeasures : Singleton<ModdingLockedMeasures>
    {
        public bool forceDisableMeasures = false;

        public static bool isInModdedLobby
        {
            get
            {
                if (Instance == null)
                    return false;

                return Instance.IsInModded();
            }
        }

        public bool IsInModded()
        {
            if (forceDisableMeasures)
                return true; 

            if (PhotonNetwork.CurrentRoom == null || PhotonNetwork.CurrentRoom.CustomProperties == null)
                return false;

            if(!PhotonNetwork.InRoom) // does the exact same thing as above but just in case, anxiety always gets the better of me
                return false;

            if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue("gameMode", out var mode))
            {
                return mode.ToString().ToLower().Contains("modded");
            }

            return false;
        }
    }
}
