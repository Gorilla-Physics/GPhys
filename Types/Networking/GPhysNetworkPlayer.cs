using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Networking
{
    public class GPhysNetworkPlayerHolder : Singleton<GPhysNetworkPlayerHolder>
    {
        public List<GPhysNetworkPlayer> players = new List<GPhysNetworkPlayer>();

        public void FindPlayers(bool reset = false)
        {
            if (reset)
                players.Clear();

            GorillaParent.instance.vrrigs.ForEach(vrrig =>
            {
                if (vrrig.isLocal)
                    return;

                bool hasGPhysInstalled = vrrig.OwningNetPlayer.GetPlayerRef().CustomProperties.ContainsKey("GPhys");
                if (hasGPhysInstalled)
                {
                    GPhysNetworkPlayer gPhysPlayer = vrrig.gameObject.GetOrAddComponent<GPhysNetworkPlayer>();
                    gPhysPlayer.ParentVRRig = vrrig;
                    gPhysPlayer.Init();
                    players.Add(gPhysPlayer);
                }
            });
        }

        public void ClearPlayers() => players.Clear();
    }

    public class GPhysNetworkPlayer : MonoBehaviour
    {
        public VRRig ParentVRRig;

        public void Init()
        {
            Debug.Log("[GPhys] Initializing GPhysNetworkPlayer for " + ParentVRRig.playerNameVisible);
        }
    }
}
