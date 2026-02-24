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

using GPhys.Types.Objects;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Campaign.Xen.Maps.Rooms
{
    public class XenInter : CampaignMapRoom
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="TestRoom1"/> class.
        /// </summary>
        public XenInter() : base("xen_inter", "XenInter", 0, "xen_inter")
        {
        }

        public override string RoomSceneName => Plugin.Instance.scenePaths.First(path => path.Contains("camp_xeninter"));
        public override string RoomSceneNameTrimmed => Path.GetFileNameWithoutExtension(RoomSceneName);

        protected override void OnRoomLoad()
        {
            MusicPlayer.StopMusic();
            Debug.Log("XenInter Loaded");
            GlobalEffects.ScreenEffects.Instance.FlashScreen(4.14f, Color.black);
            VRGUI.Instance.ShowCaptionsText("Now die... now die... now...", Color.brown, 7f, false);

            _ = RunAfterDelay(7550, () => GorillaTagger.Instance.StartCoroutine(InterFight()));
        }

        public IEnumerator InterFight()
        {
            MusicPlayer.PlayMusic(13, true);

            // spawn 5 rocket launchers around the player, 3 "cumlaunchers", and 4 tau cannons
            Vector3 playerPos = GorillaTagger.Instance.transform.position + new Vector3(0, 5f, 0f);
            for (int i = 0; i < 5; i++)
            {
                Vector3 spawnPos = playerPos + Random.onUnitSphere * Random.Range(5f, 10f);
                spawnPos.y = playerPos.y; // keep y level with player
                GameObject tpEffect = GameObject.Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos, Quaternion.identity);
                AudioSource source = tpEffect.AddComponent<AudioSource>();
                source.clip = Plugin.Instance.TeleportSound;
                source.spatialBlend = 1f;
                source.Play();
                Plugin.Instance.SpawnRocketLauncher(spawnPos, Quaternion.identity);
            }
            for (int i = 0; i < 3; i++)
            {
                Vector3 spawnPos = playerPos + Random.onUnitSphere * Random.Range(5f, 10f);
                spawnPos.y = playerPos.y; // keep y level with player
                GameObject tpEffect = GameObject.Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos, Quaternion.identity);
                AudioSource source = tpEffect.AddComponent<AudioSource>();
                source.clip = Plugin.Instance.TeleportSound;
                source.spatialBlend = 1f;
                source.Play();
                Plugin.Instance.SpawnRocketLauncher(spawnPos, Quaternion.identity, Objects.RocketType.Mortar);
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 spawnPos = playerPos + Random.onUnitSphere * Random.Range(5f, 10f);
                spawnPos.y = playerPos.y; // keep y level with player
                GameObject tpEffect = GameObject.Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos, Quaternion.identity);
                AudioSource source = tpEffect.AddComponent<AudioSource>();
                source.clip = Plugin.Instance.TeleportSound;
                source.spatialBlend = 1f;
                source.Play();
                Plugin.Instance.SpawnTauCannon(spawnPos, Quaternion.identity);
            }

            yield return new WaitForSeconds(29.629f);

            Bounds playArea = new Bounds(Vector3.zero + new Vector3(0, 3, 0), new Vector3(40f, 1f, 40f));

            List<GNPC> npcs = new List<GNPC>();

            // spawn 3 alien controllers, 13 alien grunts, 30 vortigaunts, 30 houndeyes, 4 bullsquids, and 20 headcrabs within the play area
            for (int i = 0; i < 2; i++)
            {
                Vector3 spawnPos = playArea.center + new Vector3(
                    Random.Range(-playArea.extents.x, playArea.extents.x),
                    11,
                    Random.Range(-playArea.extents.z, playArea.extents.z));
                npcs.Add(Plugin.Instance.SpawnAlienController(spawnPos, Quaternion.identity));
                GameObject tpEffect = GameObject.Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos, Quaternion.identity);
                AudioSource source = tpEffect.AddComponent<AudioSource>();
                source.clip = Plugin.Instance.TeleportSound;
                source.spatialBlend = 1f;
                source.Play();
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 spawnPos = playArea.center + new Vector3(
                    Random.Range(-playArea.extents.x, playArea.extents.x),
                    0,
                    Random.Range(-playArea.extents.z, playArea.extents.z));
                npcs.Add(Plugin.Instance.SpawnAlienGrunt(spawnPos, Quaternion.identity));
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }
            for (int i = 0; i < 4; i++)
            {
                Vector3 spawnPos = playArea.center + new Vector3(
                    Random.Range(-playArea.extents.x, playArea.extents.x),
                    0,
                    Random.Range(-playArea.extents.z, playArea.extents.z));
                npcs.Add(Plugin.Instance.SpawnVortigaunt(spawnPos, Quaternion.identity));
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }
            for (int i = 0; i < 30; i++)
            {
                Vector3 spawnPos = playArea.center + new Vector3(
                    Random.Range(-playArea.extents.x, playArea.extents.x),
                    0,
                    Random.Range(-playArea.extents.z, playArea.extents.z));
                npcs.Add(Plugin.Instance.SpawnHoundeye(spawnPos, Quaternion.identity));
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }
            for (int i = 0; i < 2; i++)
            {
                Vector3 spawnPos = playArea.center + new Vector3(
                    Random.Range(-playArea.extents.x, playArea.extents.x),
                    0,
                    Random.Range(-playArea.extents.z, playArea.extents.z));
                npcs.Add(Plugin.Instance.SpawnBullSquid(spawnPos, Quaternion.identity));
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }
            for (int i = 0; i < 60; i++)
            {
                Vector3 spawnPos = playArea.center + new Vector3(
                    Random.Range(-playArea.extents.x, playArea.extents.x),
                    0,
                    Random.Range(-playArea.extents.z, playArea.extents.z));
                npcs.Add(Plugin.Instance.SpawnHeadcrab(spawnPos + new Vector3(1, 0, 1), Quaternion.identity, Objects.HeadcrabType.Normal));
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }

            yield return new WaitForSeconds(40f);
            // spawn a teleporter effect above the playe
            Vector3 tpPos = GorillaTagger.Instance.transform.position + new Vector3(0, 5f, 0f);
            var obj = GameObject.Instantiate(Plugin.Instance.TeleporterPrefab);
            obj.transform.position = tpPos;
            var teleporter = obj.AddComponent<Teleporter>();
            teleporter.teleporterType = Teleporter.TeleporterType.NextRoom;
            AudioSource audioSource = teleporter.AddComponent<AudioSource>();
            audioSource.clip = Plugin.Instance.TeleportSound;

            BoxCollider collider = teleporter.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(2f, 2f, 2f);
        }

        protected override void OnRoomUnload()
        {
            // Plugin.Instance.createdObjects.ForEach(GameObject.Destroy); removing this for now, we need objects to be persistent across rooms.
        }
    }
}
