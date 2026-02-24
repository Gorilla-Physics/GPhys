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

using GPhys;
using GPhys.Abstracts;

using GPhys.Abstracts;

using GPhys.Types;
using GPhys.Types.Campaign;
using GPhys.Types.Campaign.Xen.Chapters;
using GPhys.Types.Campaign.Xen.Maps.Rooms;

using GPhys.Types.Campaign.Xen.Maps.Rooms;

using System.IO;
using System.Linq;
using UnityEngine;

namespace GPhys.Types.Campaign.Xen.Maps.Rooms
{
    public class XenMines : CampaignMapRoom
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestRoom1"/> class.
        /// </summary>
        public XenMines() : base("xen_mines", "Xen Mines", 0, "xen_mines")
        {
        }

        public override string RoomSceneName => Plugin.Instance.scenePaths.First(path => path.Contains("camp_xenmines"));
        public override string RoomSceneNameTrimmed => Path.GetFileNameWithoutExtension(RoomSceneName);

        protected override void OnRoomLoad()
        {
            Debug.Log("Mines loaded.");
            VRGUI.Instance.ShowCaptionsText("Die... you all die... you all die...", Color.brown, 8.55f, false);
            GlobalEffects.ScreenEffects.Instance.FlashScreen(12f, Color.black);
            _ = RunAfterDelay(8550, () => VRGUI.Instance.ShowChapterText("INTERLOPER", 6f));
            _ = RunAfterDelay(5550, () => MusicPlayer.PlayMusic(10, true));
            XenStealth.Instance.OnAlertAllNPCs += () =>
            {
                // spawn 2 alien controllers at -2.079395, 9.7, -46.57879
                Vector3 spawnPos = new Vector3(-2.079395f, 9.7f, -46.57879f);
                Plugin.Instance.SpawnAlienController(spawnPos, Quaternion.identity);
                GameObject tpEffect = GameObject.Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos, Quaternion.identity);
                AudioSource source = tpEffect.AddComponent<AudioSource>();
                source.clip = Plugin.Instance.TeleportSound;
                source.spatialBlend = 1f;
                source.Play();

                _ = RunAfterDelay(1000, () =>
                {
                    Vector3 spawnPos2 = spawnPos + new Vector3(6f, 0f, 0f);
                    Plugin.Instance.SpawnAlienController(spawnPos2, Quaternion.identity);
                    GameObject tpEffect2 = GameObject.Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos2, Quaternion.identity);
                    AudioSource source2 = tpEffect2.AddComponent<AudioSource>();
                    source2.clip = Plugin.Instance.TeleportSound;
                    source2.spatialBlend = 1f;
                    source2.Play();
                });
            };
        }

        protected override void OnRoomUnload()
        {
            // Plugin.Instance.createdObjects.ForEach(GameObject.Destroy); removing this for now, we need objects to be persistent across rooms.
        }
    }
}
