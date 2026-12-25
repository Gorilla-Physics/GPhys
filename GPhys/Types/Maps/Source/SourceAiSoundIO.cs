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

using System.Collections.Generic;
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private const int DangerSound = 8, ThumperSound = 256, BugbaitSound = 512, PhysicsDangerSound = 1024;
        private const int CombineOnlySound = 0x800000, ExcludeCombineSound = 0x4000000;
        private readonly List<AiSoundEvent> aiSounds = new();

        private sealed class AiSoundEvent
        {
            internal Vector3 Origin;
            internal float Volume, Expires;
            internal int Mask;
            internal readonly HashSet<GNPC> Heard = new();
            internal readonly HashSet<Mob> Mobs = new();
        }

        // server/soundent.cpp:716-813. InsertSound takes the input volume and omits soundcontext.
        private bool AiSoundInput(Actor actor, string input, string value)
        {
            if (actor.Entity.Kind != "ai_sound" || input is not ("insertsound" or "emitaisound")) return false;
            var keys = actor.Entity.Keys;
            var proxy = MapActorTransform(Find(keys.Get("locationproxy")));
            Vector3 origin = proxy ? proxy.position : actor.Object.transform.position;
            int mask = (int)keys.Number("soundtype");
            float volume = keys.Number("volume");
            if (input == "emitaisound") mask |= (int)keys.Number("soundcontext");
            else volume = TryNumber(value, out float inputVolume) ? (int)inputVolume : 0;
            float duration = keys.Number("duration", .3f);
            if (duration <= 0 || volume < 0 || mask == 0) return true;
            aiSounds.Add(new AiSoundEvent { Origin = origin, Volume = volume, Expires = Time.time + duration, Mask = mask });
            RecordNoise(origin, actor.Object.transform, mask, volume, duration);
            return true;
        }

        // server/ai_basenpc.cpp:2076-2171. sound bits produce hearing conditions and outputs.
        internal void UpdateAiSounds(float now)
        {
            for (int i = aiSounds.Count - 1; i >= 0; i--)
            {
                var sound = aiSounds[i];
                if (sound.Expires <= now)
                {
                    aiSounds.RemoveAt(i);
                    continue;
                }
                float radius = sound.Volume * SourceBsp.Units;
                foreach (var logic in logics)
                    if (logic is Mob { Alive: true } mob && (mob.Eyes - sound.Origin).sqrMagnitude <= radius * radius && sound.Mobs.Add(mob))
                        mob.Hear(sound.Mask, sound.Origin);
                int count = mapNpcs.Count;
                for (int j = 0; j < count; j++)
                {
                    var actor = mapNpcs[j];
                    var npc = actor.Npc;
                    if (!npc || npc.IsDead || actor.Removed || !actor.Enabled || sound.Heard.Contains(npc) ||
                        (npc.transform.position - sound.Origin).sqrMagnitude > radius * radius) continue;
                    bool combine = Classify(actor) is AiClass.Metropolice or AiClass.Combine or AiClass.CombineHunter or
                        AiClass.CombineGunship or AiClass.Scanner or AiClass.Stalker or AiClass.Manhack;
                    if ((sound.Mask & CombineOnlySound) != 0 && !combine || (sound.Mask & ExcludeCombineSound) != 0 && combine) continue;
                    sound.Heard.Add(npc);
                    int mask = sound.Mask;
                    if ((mask & WorldNoise) != 0) Fire(actor, "OnHearWorld", npc.gameObject);
                    if (!actor.Removed && (mask & PlayerNoise) != 0) Fire(actor, "OnHearPlayer", npc.gameObject);
                    if (!actor.Removed && (mask & (CombatNoise | ImpactNoise | DangerSound)) != 0) Fire(actor, "OnHearCombat", npc.gameObject);
                    if (!actor.Removed) SourceGameHooks.NotifyAiSound(npc, sound.Origin, sound.Volume, sound.Expires - now,
                        (mask & DangerSound) != 0, (mask & ThumperSound) != 0, (mask & BugbaitSound) != 0, (mask & PhysicsDangerSound) != 0);
                }
            }
        }
    }
}
