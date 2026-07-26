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

using GPhys.Types.Maps;
using GPhys.Types.Maps.Xen;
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
            Positon,
            CampaignRoom,
            Campaign,
        }

        public TeleporterType teleporterType = TeleporterType.Positon;
        public string sceneName = "TestScene";
        public Vector3 position = Vector3.zero;
        public GMap campaignMapRoom = null;
        public bool didNextRoom = false;

        public void OnTriggerEnter(Collider other)
        {
            if (
                other != GorillaTagger.Instance.bodyCollider
                && other != GorillaTagger.Instance.headCollider
            )
                return;

            EZBHaptic.GPhysHaptics.PlayEnvironmentalHaptic("teleporter_effect");

            if (teleporterType == TeleporterType.Scene)
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
            }
            else if (teleporterType == TeleporterType.Positon)
            {
                TeleportPatch.TeleportGTPlayer(position, true);
            }
            else if (teleporterType == TeleporterType.CampaignRoom)
            {
                if (campaignMapRoom == null)
                {
                    Debug.LogError("[Teleporter] CampaignMapRoom is not set.");
                    return;
                }
                MapManager.LoadNewMap(campaignMapRoom);
                AudioSource audioSource = this.gameObject.GetComponent<AudioSource>();
                if (audioSource != null)
                {
                    audioSource.transform.parent = new GameObject("yeah").transform;
                    audioSource.Play();
                    Destroy(audioSource.gameObject, audioSource.clip.length);
                }

                Destroy(this.gameObject);
            }
            else if (teleporterType == TeleporterType.Campaign)
            {
                MapManager.EnterMap(typeof(XenPart1));

                AudioSource audioSource = this.gameObject.GetComponent<AudioSource>();
                if (audioSource != null)
                {
                    audioSource.transform.parent = new GameObject("yeah").transform;
                    audioSource.Play();
                    Destroy(audioSource.gameObject, audioSource.clip.length);
                }

                Destroy(this.gameObject, 0.0002f);
                return;
            }
            else
            {
                Debug.LogError($"[Teleporter] Unknown TeleporterType: {teleporterType}");
                Debug.LogError(
                    $"[Teleporter] How did you even get here? There are only two possible types? are you that fucking stupid?"
                );
            }

            if (this.gameObject.GetComponent<AudioSource>() != null)
            {
                this.gameObject.GetComponent<AudioSource>().Play();
            }
        }
    }
}
