using GorillaLocomotion;
using GorillaNetworking;
using GPhys.Types.Patches;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GPhys.Types
{
    public static class DeathMGR
    {
        public static LayerMask ogLayer;

        public static void KillPlayer()
        {
            try
            {
                GTPlayer player = GTPlayer.Instance;
                GorillaTagger tagger = GorillaTagger.Instance;

                if (player == null || tagger == null)
                {
                    Debug.LogError("DeathMGR: GTPlayer or GorillaTagger instance is null.");
                    return;
                }

                TeleportPatch.TeleportGTPlayer(new Vector3(0, 300, 0), true);

                GTHealth.Instance.soundPlayer.PlayOneShot(GTHealth.Instance.deathSound);

                ogLayer = Camera.main.cullingMask;
                Camera.main.cullingMask = 0;

                tagger.StartCoroutine(ResetPlayerPos());
            }
            catch (Exception e)
            {
                Debug.LogError($"DeathMGR: An error occurred while killing the player: {e.Message}");
            }
        }

        private static IEnumerator ResetPlayerPos()
        {
            GTPlayer player = GTPlayer.Instance;
            GorillaTagger tagger = GorillaTagger.Instance;

            if (player == null || tagger == null)
            {
                Debug.LogError("DeathMGR: GTPlayer or GorillaTagger instance is null.");
                yield break;
            }

            yield return new WaitForSeconds(1f);

            while (!InputHelpers.anyButtonPressed())
            {
                player.DoLaunch(Vector3.zero);    
                yield return null;     
            }

            Camera.main.cullingMask = ogLayer;

            if (!Campaign.CampaignManager.Instance.isInCampaignMode)
            {
                if (ZoneManagement.instance.activeZones[0] == GTZone.forest)
                {
                    TeleportPatch.TeleportGTPlayer(new Vector3(-68.59f, 12.09f, -83.96f), true);
                    Debug.Log("DeathMGR: Teleported player to Forest spawn point.");
                }
                else
                {
                    var currentJoinRoom = NetworkUtils.GetActiveJoinTrigger();
                    TeleportPatch.TeleportGTPlayer(currentJoinRoom.transform.position, true);
                    Debug.Log("DeathMGR: Teleported player to current join room position.");
                    Debug.Log($"DeathMGR: Current join room position: {currentJoinRoom.transform.position}");
                }
            }
            else
            {
                TeleportPatch.TeleportGTPlayer(Campaign.CampaignManager.Instance.CurrentRoom.spawnPos);
            }

            GTHealth.Instance.currentHealth = GTHealth.Instance.maxHealth;
        }
    }
}
