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
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        internal sealed class SteamFx
        {
            internal float Spread = 15f, Speed = 120f, StartSize = 10f, EndSize = 25f, Rate = 26f;
            internal float JetLength = 80f, RollSpeed = 8f, Alpha = 1f, Accum;
            internal int Type, Emitted;
            internal bool Emit, FaceLeft;
            internal Color Tint = Color.white;
        }

        private readonly List<Actor> steamActors = new();

        // server/steamjet.cpp:67-132 and client/c_steamjet.cpp:143-209: InitialState starts the jet, TurnOn/TurnOff/Toggle control it.
        private void BindSteam(Actor actor)
        {
            var keys = actor.Entity.Keys;
            keys.TryGetVector("rendercolor", out var rgb);
            var steam = new SteamFx
            {
                StartSize = keys.Number("StartSize", 10f),
                EndSize = keys.Number("EndSize", 25f),
                Speed = keys.Number("Speed", 120f),
                Spread = keys.Number("SpreadSpeed", 15f),
                Rate = keys.Number("Rate", 26f),
                JetLength = keys.Number("JetLength", 80f),
                RollSpeed = keys.Number("RollSpeed", 8f),
                Type = (int)keys.Number("Type"),
                FaceLeft = actor.Entity.Kind == "env_steamjet",
                Emit = keys.Number("InitialState") != 0f,
                Tint = new Color(rgb.x / 255f, rgb.y / 255f, rgb.z / 255f, 1f),
                Alpha = Mathf.Clamp01(keys.Number("renderamt", 255f) / 255f)
            };
            actor.Steam = steam;
            steamActors.Add(actor);
        }

        // server/steamjet.cpp:102-130 inputs: TurnOn, TurnOff, Toggle, JetLength, SpreadSpeed, Speed and Rate.
        private bool SteamInput(Actor actor, string input, string parameter)
        {
            var steam = actor.Steam;
            if (steam == null) return false;
            switch (input)
            {
                case "turnon": steam.Emit = true; return true;
                case "turnoff": steam.Emit = false; return true;
                case "toggle": steam.Emit = !steam.Emit; return true;
                case "jetlength":
                    if (TryNumber(parameter, out float length)) steam.JetLength = length;
                    return true;
                case "spreadspeed":
                    if (TryNumber(parameter, out float spread)) steam.Spread = spread;
                    return true;
                case "speed":
                    if (TryNumber(parameter, out float speed)) steam.Speed = speed;
                    return true;
                case "rate":
                    if (TryNumber(parameter, out float rate)) steam.Rate = rate;
                    return true;
                default:
                    return false;
            }
        }

        // client/c_steamjet.cpp:269-299: particles leave along the forward axis with spread and live for JetLength / Speed.
        private void UpdateSteam()
        {
            float dt = Time.deltaTime;
            foreach (var actor in steamActors)
            {
                var steam = actor.Steam;
                if (steam == null || actor.Removed || actor.TemplateOnly || !actor.Object) continue;
                EmitSteam(steam, actor.Object.transform.position,
                    steam.FaceLeft ? -actor.Object.transform.right : actor.Object.transform.forward, dt);
            }
        }

        private static void EmitSteam(SteamFx steam, Vector3 position, Vector3 direction, float dt)
        {
            if (!steam.Emit || steam.Rate <= 0f || steam.Speed <= 0f || dt <= 0f) return;
            steam.Accum += steam.Rate * dt;
            int emit = 0;
            while (steam.Accum >= 1f && emit < 16) { steam.Accum -= 1f; emit++; }
            steam.Emitted += emit;
            if (emit == 0 || !HL2FXLibrary.Ready) return;
            float life = Mathf.Max(.05f, steam.JetLength / steam.Speed);
            for (int i = 0; i < emit; i++)
                HL2FXLibrary.Instance.Steam(position, direction, steam.Speed * SourceBsp.Units,
                    steam.Spread * SourceBsp.Units, steam.StartSize, steam.EndSize, life, steam.RollSpeed,
                    steam.Tint, steam.Alpha);
        }
    }
}
