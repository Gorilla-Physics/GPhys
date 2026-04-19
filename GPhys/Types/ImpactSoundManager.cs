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

using GorillaLocomotion;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class ImpactSoundManager : Singleton<ImpactSoundManager>
    {
        public enum SurfaceType
        {
            Body,
            Cardboard,
            Concrete,
            Flesh,
            Glass,
            Metal,
            Plaster,
            Plastic,
            Rubber,
            Wood
        }

        public enum ImpactType
        {
            ImpactHard,
            ImpactSoft,
            ImpactBullet,
            Break,
            ScrapeRoughLoop,
            ScrapeSmoothLoop,
            Strain,
            Footstep
        }

        public class SurfaceSoundData
        {
            public AudioClip[] ImpactHard { get; set; }
            public AudioClip[] ImpactSoft { get; set; }
            public AudioClip[] ImpactBullet { get; set; }
            public AudioClip[] Break { get; set; }
            public AudioClip[] ScrapeRoughLoop { get; set; }
            public AudioClip[] ScrapeSmoothLoop { get; set; }
            public AudioClip[] Strain { get; set; }
            public AudioClip[] Footstep { get; set; }

            public AudioClip[] GetSounds(ImpactType type)
            {
                switch (type)
                {
                    case ImpactType.ImpactHard: return ImpactHard;
                    case ImpactType.ImpactSoft: return ImpactSoft;
                    case ImpactType.ImpactBullet: return ImpactBullet;
                    case ImpactType.Break: return Break;
                    case ImpactType.ScrapeRoughLoop: return ScrapeRoughLoop;
                    case ImpactType.ScrapeSmoothLoop: return ScrapeSmoothLoop;
                    case ImpactType.Strain: return Strain;
                    case ImpactType.Footstep: return Footstep;
                    default: return null;
                }
            }
        }

        private Dictionary<SurfaceType, SurfaceSoundData> surfaceSounds;
        private Dictionary<string, SurfaceSoundData> subSurfaceSounds;
        private AudioClip[] whooshSounds;
        private AudioClip[] tinkSounds;

        public SurfaceType GTagSurfaceTypeToGPhysSurfaceType(int index)
        {
            if (index < 0 || index >= GTPlayer.Instance.materialData.Count)
                return SurfaceType.Body;

            var mat = GTPlayer.Instance.materialData[index];
            string name = mat.matName.ToLower();
            SurfaceType final = name switch
            {
                _ when name.Contains("wood")
                    || name.Contains("bark")
                    || name.Contains("log")
                    || name.Contains("table")
                    || name.Contains("crate")
                    || name.Contains("carttexture")
                    || name.Contains("woodensupport")
                    || name.Contains("logsupport")
                    || name.Contains("picnictable")
                    || name.Contains("woodfloor")
                    || name.Contains("platform")
                    || name.Contains("shelf")
                    || name.Contains("stool")
                    || name.Contains("hut") && !name.Contains("hutcontainer")
                    => SurfaceType.Wood,

                _ when name.Contains("metal")
                    || name.Contains("bronze")
                    || name.Contains("steel")
                    || name.Contains("gear")
                    || name.Contains("tv")
                    || name.Contains("pipe")
                    || name.Contains("rusty")
                    || name.Contains("crane")
                    || name.Contains("basementheater")
                    || name.Contains("toytrain")
                    || name.Contains("fireworkmortarsbucketpile")
                    => SurfaceType.Metal,

                _ when name.Contains("glass")
                    || name.Contains("window")
                    || name.Contains("mirror")
                    || name.Contains("crystal")
                    || name.Contains("ice")
                    || name.Contains("snow")
                    || name.Contains("shinyhatlas")
                    || name.Contains("neon")
                    => SurfaceType.Glass,

                _ when name.Contains("concrete")
                    || name.Contains("rock")
                    || name.Contains("pitground")
                    || name.Contains("rockwall")
                    || name.Contains("canyon")
                    => SurfaceType.Concrete,

                _ when name.Contains("plastic")
                    || name.Contains("purpleplastic")
                    || name.Contains("keyboard")
                    || name.Contains("button")
                    => SurfaceType.Plastic,

                _ when name.Contains("rubber")
                    || name.Contains("tire")
                    => SurfaceType.Rubber,

                _ when name.Contains("flesh")
                    || name.Contains("meat")
                    || name.Contains("body")
                    || name.Contains("squeeze")
                    || name.Contains("release")
                    || name.Contains("sponge")
                    => SurfaceType.Flesh,

                _ when name.Contains("cardboard")
                    || name.Contains("box")
                    || name.Contains("pillow")
                    || name.Contains("beanbag")
                    || name.Contains("rug")
                    || name.Contains("clothes")
                    => SurfaceType.Cardboard,

                _ when name.Contains("iceground")
                    || name.Contains("mountainice")
                    || name.Contains("slip")
                    || name.Contains("summer_slip")
                    => SurfaceType.Glass,

                _ => SurfaceType.Concrete
            };

            Debug.Log($"Mapping GTag material '{mat.matName}' to GPhys SurfaceType");
            Debug.Log($"Final SurfaceType: {final.ToString()}");

            return final;
        }

        public SurfaceSoundData GetSurfaceData(SurfaceType surface)
        {
            if (surfaceSounds.TryGetValue(surface, out var data))
                return data;
            return null;
        }

        public SurfaceSoundData GetSubSurfaceData(string key)
        {
            if (subSurfaceSounds.TryGetValue(key, out var data))
                return data;
            return null;
        }

        public AudioClip GetRandomSound(SurfaceType surface, ImpactType type)
        {
            var data = GetSurfaceData(surface);
            if (data == null) return null;
            var sounds = data.GetSounds(type);
            if (sounds == null || sounds.Length == 0) return null;
            return sounds[UnityEngine.Random.Range(0, sounds.Length)];
        }

        public AudioClip GetRandomSubSound(string key, ImpactType type)
        {
            var data = GetSubSurfaceData(key);
            if (data == null) return null;
            var sounds = data.GetSounds(type);
            if (sounds == null || sounds.Length == 0) return null;
            return sounds[UnityEngine.Random.Range(0, sounds.Length)];
        }

        public AudioClip GetRandomWhoosh()
        {
            if (whooshSounds == null || whooshSounds.Length == 0) return null;
            return whooshSounds[UnityEngine.Random.Range(0, whooshSounds.Length)];
        }
        public AudioClip GetRandomTink()
        {
            if (tinkSounds == null || tinkSounds.Length == 0) return null;
            return tinkSounds[UnityEngine.Random.Range(0, tinkSounds.Length)];
        }

        public void RegisterSurface(SurfaceType surface, SurfaceSoundData data)
        {
            if (data == null)
            {
                UnityEngine.Debug.LogError($"SurfaceSoundData is null for surface {surface}");
                return;
            }
            if (surfaceSounds == null)
            {
                UnityEngine.Debug.LogError("_surfaceData dictionary is not initialized!");
                surfaceSounds = new Dictionary<SurfaceType, SurfaceSoundData>();
            }
            surfaceSounds[surface] = data;
        }

        public void RegisterSubSurface(string key, SurfaceSoundData data)
        {
            if (data == null)
            {
                UnityEngine.Debug.LogError($"SurfaceSoundData is null for subsurface {key}");
                return;
            }
            if (subSurfaceSounds == null)
            {
                UnityEngine.Debug.LogError("_subSurfaceData dictionary is not initialized!");
                subSurfaceSounds = new Dictionary<string, SurfaceSoundData>();
            }
            subSurfaceSounds[key] = data;
        }

        public void RegisterWhoosh(AudioClip[] clips)
        {
            whooshSounds = clips;
        }
        public void RegisterTink(AudioClip[] clips)
        {
            tinkSounds = clips;
        }
    }
}
