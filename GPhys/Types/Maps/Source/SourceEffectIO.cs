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


using System;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private static Logic EffectLogic(string kind) => kind switch
        {
            "info_particle_system" => new ParticleSpot(),
            "script_intro" => new Intro(),
            _ => null
        };

        // CParticleSystem
        internal sealed class ParticleSpot : Logic
        {
            private bool active;
            internal SourceParticleEffect Effect { get; private set; }

            internal override void Activate()
            {
                if (Number("start_active") != 0f) Start();
            }

            internal override bool Input(string input, string parameter, GameObject activator, GameObject caller)
            {
                switch (input.ToLowerInvariant())
                {
                    case "start": Start(); return true;
                    case "stop":
                        active = false;
                        Effect?.Stop();
                        return true;
                    default: return false;
                }
            }

            // a second Start while it's already going does nothing. valve said so.
            private void Start()
            {
                if (active) return;
                active = true;
                string name = Keys.Get("effect_name");
                Effect = Map.Effect(name);
                if (Effect == null)
                {
                    Log.Chatty($"[Source] nobody shipped the particle effect '{name}'.");
                    return;
                }
                Effect.Follow(0, Pose);
                for (int i = 1; i < 64; i++)
                {
                    string target = Keys.Get("cpoint" + i);
                    if (target.Length > 0 && Map.FindTarget(target, Actor.Object, Actor.Object) is { } spot) Effect.Follow(i, BodyObject(spot).transform, SidewaysModel(spot));
                }
            }

            internal override void Removed() => Effect?.Stop();
        }
    }
}
