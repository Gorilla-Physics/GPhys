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

using GPhys.Abstracts;
using GPhys.Types.Objects.RaceX.PitFamily;
using GPhys.Types.Objects.RaceX.ShockFamily;
using GPhys.Types.Objects.RaceX.ShockFamily.Heavy;
using GPhys.Types.Objects.RaceX.StandFamily;
using UnityEngine;
using Sprite = GPhys.Types.Objects.RaceX.ShockFamily.Sprite;

namespace GPhys
{
    public partial class Plugin
    {
        public GNPC SpawnGeneworm(Vector3 position, Quaternion rotation)
        {
            if (GenewormPrefab == null)
            {
                Log.Error("Geneworm prefab is null. Cannot spawn Geneworm.");
                return null;
            }

            GameObject geneworm = Instantiate(GenewormPrefab, position, rotation);
            if (geneworm == null)
            {
                Log.Error("Failed to instantiate Geneworm.");
                return null;
            }

            Geneworm ai = geneworm.AddComponent<Geneworm>();

            createdObjects.Add(geneworm);
            return ai;
        }

        public GNPC SpawnPitworm(Vector3 position, Quaternion rotation)
        {
            if (PitwormPrefab == null)
            {
                Log.Error("Pitworm prefab is null. Cannot spawn Pitworm.");
                return null;
            }

            GameObject pitworm = Instantiate(PitwormPrefab, position, rotation);
            if (pitworm == null)
            {
                Log.Error("Failed to instantiate Pitworm.");
                return null;
            }

            Pitworm pitwormAI = pitworm.AddComponent<Pitworm>();

            createdObjects.Add(pitworm);
            return pitwormAI;
        }

        public GNPC SpawnPitdrone(Vector3 position, Quaternion rotation)
        {
            if (PitdronePrefab == null)
            {
                Log.Error("Pitdrone prefab is null. Cannot spawn Pitdrone.");
                return null;
            }

            GameObject pitdrone = Instantiate(PitdronePrefab, position, rotation);
            if (pitdrone == null)
            {
                Log.Error("Failed to instantiate Pitdrone.");
                return null;
            }

            PitDrone pitdroneAI = pitdrone.AddComponent<PitDrone>();

            createdObjects.Add(pitdrone);
            return pitdroneAI;
        }

        public GNPC SpawnShockTrooper(Vector3 position, Quaternion rotation)
        {
            if (ShockTrooperPrefab == null)
            {
                Log.Error("Shock Trooper prefab is null. Cannot spawn Shock Trooper.");
                return null;
            }

            GameObject shockTrooper = Instantiate(ShockTrooperPrefab, position, rotation);
            if (shockTrooper == null)
            {
                Log.Error("Failed to instantiate Shock Trooper.");
                return null;
            }

            ShockTrooper shockTrooperAI = shockTrooper.AddComponent<ShockTrooper>();

            createdObjects.Add(shockTrooper);
            return shockTrooperAI;
        }

        public GNPC SpawnSprite(Vector3 position, Quaternion rotation)
        {
            if (SpritePrefab == null)
            {
                Log.Error("Sprite prefab is null. Cannot spawn Sprite.");
                return null;
            }
            GameObject sprite = Instantiate(SpritePrefab, position, rotation);
            if (sprite == null)
            {
                Log.Error("Failed to instantiate Sprite.");
                return null;
            }
            Sprite spriteAI = sprite.AddComponent<Sprite>();
            createdObjects.Add(sprite);
            return spriteAI;
        }

        public GNPC SpawnVoltigore(Vector3 position, Quaternion rotation)
        {
            if (VoltigorePrefab == null)
            {
                Log.Error("Voltigore prefab is null. Cannot spawn Voltigore.");
                return null;
            }

            GameObject voltigore = Instantiate(VoltigorePrefab, position, rotation);
            if (voltigore == null)
            {
                Log.Error("Failed to instantiate Voltigore.");
                return null;
            }

            Voltigore voltigoreAI = voltigore.AddComponent<Voltigore>();

            createdObjects.Add(voltigore);
            return voltigoreAI;
        }

        public GNPC SpawnBabyVoltigore(Vector3 position, Quaternion rotation)
        {
            if (BabyVoltigorePrefab == null)
            {
                Log.Error("Baby Voltigore prefab is null. Cannot spawn Baby Voltigore.");
                return null;
            }

            GameObject voltigore = Instantiate(BabyVoltigorePrefab, position, rotation);
            if (voltigore == null)
            {
                Log.Error("Failed to instantiate Baby Voltigore.");
                return null;
            }

            BabyVoltigore voltigoreAI = voltigore.AddComponent<BabyVoltigore>();

            createdObjects.Add(voltigore);
            return voltigoreAI;
        }

        public GNPC SpawnVortigore(Vector3 position, Quaternion rotation, ClassicVortigore.VortigoreType type)
        {
            if (VortigorePrefab == null)
            {
                Log.Error("Vortigore prefab is null. Cannot spawn Vortigore.");
                return null;
            }

            GameObject vortigore = Instantiate(type == ClassicVortigore.VortigoreType.Adult ? VortigorePrefab : BabyVortigorePrefab, position, rotation);
            if (vortigore == null)
            {
                Log.Error("Failed to instantiate Vortigore.");
                return null;
            }

            ClassicVortigore vortigoreAI = vortigore.AddComponent<ClassicVortigore>();
            vortigoreAI.vortigoreType = type;

            vortigoreAI.idleSounds = ClassicVortigore.VortigoreidleSounds != null ? (AudioClip[])ClassicVortigore.VortigoreidleSounds.Clone() : new AudioClip[0];
            vortigoreAI.alertSounds = ClassicVortigore.VortigorealertSounds != null ? (AudioClip[])ClassicVortigore.VortigorealertSounds.Clone() : new AudioClip[0];
            vortigoreAI.communicateSounds = ClassicVortigore.VortigorecommunicateSounds != null ? (AudioClip[])ClassicVortigore.VortigorecommunicateSounds.Clone() : new AudioClip[0];
            vortigoreAI.meleeAttackSounds = ClassicVortigore.VortigoremeleeAttackSounds != null ? (AudioClip[])ClassicVortigore.VortigoremeleeAttackSounds.Clone() : new AudioClip[0];
            vortigoreAI.rangedAttackSounds = ClassicVortigore.VortigorerangedAttackSounds != null ? (AudioClip[])ClassicVortigore.VortigorerangedAttackSounds.Clone() : new AudioClip[0];
            vortigoreAI.painSounds = ClassicVortigore.VortigorepainSounds != null ? (AudioClip[])ClassicVortigore.VortigorepainSounds.Clone() : new AudioClip[0];
            vortigoreAI.deathSounds = ClassicVortigore.VortigoredeathSounds != null ? (AudioClip[])ClassicVortigore.VortigoredeathSounds.Clone() : new AudioClip[0];
            vortigoreAI.footstepSounds = ClassicVortigore.VortigorefootstepSounds != null ? (AudioClip[])ClassicVortigore.VortigorefootstepSounds.Clone() : new AudioClip[0];

            vortigoreAI.vortigoreType = type;

            createdObjects.Add(vortigore);
            return vortigoreAI;
        }

        public GNPC SpawnShockRoach(Vector3 position, Quaternion rotation)
        {
            if (ShockRoachPrefab == null)
            {
                Log.Error("Shock Roach prefab is null. Cannot spawn Shock Roach.");
                return null;
            }

            GameObject shockRoach = Instantiate(ShockRoachPrefab, position, rotation);
            if (shockRoach == null)
            {
                Log.Error("Failed to instantiate Shock Roach.");
                return null;
            }

            Shockroach shockRoachAI = shockRoach.AddComponent<Shockroach>();

            createdObjects.Add(shockRoach);
            return shockRoachAI;
        }
    }
}