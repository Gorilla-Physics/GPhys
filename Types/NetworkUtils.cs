using GorillaNetworking;
using System.Linq;
using UnityEngine;

namespace GPhys.Types
{
    public static class NetworkUtils
    {
        public static GorillaNetworkJoinTrigger GetActiveJoinTrigger()
        {
            return GameObject.FindObjectsOfType<GorillaNetworkJoinTrigger>()
                .FirstOrDefault(jrt => jrt.zone == ZoneManagement.instance.activeZones[0]);
        }
    }
}
