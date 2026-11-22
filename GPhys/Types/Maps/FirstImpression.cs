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

using GorillaLocomotion;
using GPhys.Abstracts;
using System.Linq;
using UnityEngine;
using UnityEngine.Audio;

namespace GPhys.Types.Maps
{
    public class FirstImpression : GMap
    {
        public class Exit : MonoBehaviour
        {
            public MeshRenderer meshRenderer;
            public void Update()
            {
                // bound check
                if(meshRenderer == null)
                {
                    meshRenderer = GetComponent<MeshRenderer>();
                }
                if(meshRenderer.bounds.Contains(GorillaLocomotion.GTPlayer.Instance.headCollider.transform.position))
                {
                    MapManager.ExitMap();
                }
            }
        }
        public FirstImpression() : base()
        {
        }

        public static void EnterIfWeCan()
        {
            // if its our first time, enter the map, otherwise do nothing
            if(PlayerPrefs.GetInt("GPhys_FirstImpression_Entered", 0) == 0)
            {
                PlayerPrefs.SetInt("GPhys_FirstImpression_Entered", 1);
                MapManager.EnterMap(typeof(FirstImpression));
            }
        }

        public override string RoomSceneName => "firstimpression";
        public override string RoomSceneNameTrimmed => System.IO.Path.GetFileNameWithoutExtension(RoomSceneName);
        public override Vector3 spawnPos => new Vector3(8.472879f, 140f, -59.6864f);

        protected override void OnRoomLoad()
        {
            MusicPlayer.PlayMusic(40, true);
            GlobalEffects.ScreenEffects.Instance.FlashScreen(5f, Color.black);
            GameObject.Find("leave").AddComponent<Exit>();

            CreateRoomAudio();
        }

        private void CreateRoomAudio()
        {
            Transform room = MapObjectParent.transform;
            AudioMixerGroup soundsGroup = Plugin.Instance.mainMixer?.FindMatchingGroups("Master/Sounds").FirstOrDefault();

            CreateEmitter(room, "corridor", 0.366f, spatialBlend: 0f, rolloff: AudioRolloffMode.Logarithmic,
                output: soundsGroup);
            CreateEmitter(room.Find("sounds"), "zapper_ambient_loop1", 0.34f, spatialBlend: 0f,
                rolloff: AudioRolloffMode.Logarithmic);
            CreateEmitter(room.Find("sounds/battle"), "battle_loop1", 0.209f);
            CreateEmitter(room.Find("sounds/battle (2)"), "battle_loop2", 0.209f);
            CreateEmitter(room.Find("sounds/electric"), "m_ambience_brokenenergy1", 0.209f);
            CreateEmitter(room.Find("Canvas/Back"), "eas01_signin", 0.658f, maxDistance: 45f, pitch: -0.5f);
            CreateEmitter(room.Find("Canvas/RawImage"), "x_teleattack1", 0.05f, spatialBlend: 0f, maxDistance: 57.84f,
                dopplerLevel: 5f);
            CreateEmitter(room.Find("sounds/field"), "force_field_loop1", 0.209f);
        }

        private static void CreateEmitter(Transform anchor, string clipName, float volume, float spatialBlend = 1f,
            AudioRolloffMode rolloff = AudioRolloffMode.Linear, float maxDistance = 500f, float pitch = 1f,
            float dopplerLevel = 1f, AudioMixerGroup output = null)
        {
            if (anchor == null)
            {
                Debug.LogWarning($"[FirstImpression] Missing audio anchor for '{clipName}'.");
                return;
            }

            // Already-published scene bundles still contain the original sources.
            if (anchor.TryGetComponent<AudioSource>(out var original))
                original.enabled = false;

            var clip = PrecacheAsset<AudioClip>(clipName);
            if (clip == null)
            {
                Debug.LogWarning($"[FirstImpression] Could not load '{clipName}' from the main GPhys bundle.");
                return;
            }

            var emitter = new GameObject(clipName);
            emitter.SetActive(false);
            emitter.transform.SetParent(anchor, false);

            var source = emitter.AddComponent<AudioSource>();
            source.clip = clip;
            source.playOnAwake = true;
            source.loop = true;
            source.volume = volume;
            source.pitch = pitch;
            source.spatialBlend = spatialBlend;
            source.rolloffMode = rolloff;
            source.minDistance = 1f;
            source.maxDistance = maxDistance;
            source.dopplerLevel = dopplerLevel;
            source.outputAudioMixerGroup = output;
            emitter.SetActive(true);
        }

        protected override void OnRoomUnload()
        {
            GTPlayer.Instance.EmitSound("whiteflash");
            GTPlayer.Instance.EmitSound("citadel_end_explosion2");
            GTPlayer.Instance.EmitSound("xtal_down1");
            GlobalEffects.ScreenEffects.Instance.FlashScreen(5f, Color.white);
            this.RunAfterDelay(1200, () => PathFinder.BakeOrLoadNavmesh(false));
        }
    }
}
