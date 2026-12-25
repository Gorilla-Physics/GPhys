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

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private readonly Dictionary<Actor, HL2FXLibrary.EnergyCore> energyCores = new();

        // server/hl2/citadel_effects.cpp, env_citadel_energy_core. 1 = no particles, 2 = starts on.
        private void BindEnergyCore(Actor actor)
        {
            if (!HL2FXLibrary.Ready || !actor.Object) return;
            var core = HL2FXLibrary.Instance.CreateEnergyCore(actor.Object.transform, actor.Entity.Keys.Number("scale", 1f));
            core.noParticles = actor.Entity.HasFlag(1);
            if (actor.Entity.HasFlag(2)) core.Discharge();
            energyCores[actor] = core;
        }

        private bool EnergyCoreInput(Actor actor, string input, string parameter)
        {
            if (!energyCores.TryGetValue(actor, out var core)) return false;
            float.TryParse(parameter, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float time);
            switch (input)
            {
                case "startcharge": core.Charge(time); return true;
                case "startdischarge": core.Discharge(); return true;
                case "stop": core.Stop(time); return true;
                default: return false;
            }
        }
    }
}
