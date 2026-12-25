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

using UnityEngine;
using UnityEngine.Events;
using GPhys.Abstracts;

namespace GPhys.Types.Objects
{
    public class Seat : GVehicle
    {
        public new UnityEvent onPlayerEnter;
        public new UnityEvent onPlayerLeave;

        protected override void OnVehicleEntered() => onPlayerEnter?.Invoke();
        protected override void OnVehicleExited() => onPlayerLeave?.Invoke();
        protected override void Start()
        {
            useBuiltInAudio = false;
            base.Start();
        }

        protected override void ApplyVehiclePhysics(Vector2 movementInput, bool primaryAction, bool secondaryAction)
        {

        }

        protected override void UpdateVehicleAudio() { }
    }
}
