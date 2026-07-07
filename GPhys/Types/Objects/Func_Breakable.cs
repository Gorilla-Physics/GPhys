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

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Func_Breakable : MonoBehaviour
    {
        public static readonly string[] FgdPropData =
        {
            null,
            "Wooden.Tiny",
            "Wooden.Small",
            "Wooden.Medium",
            "Wooden.Large",
            "Wooden.Huge",
            "Metal.Small",
            "Metal.Medium",
            "Metal.Large",
            "Cardboard.Small",
            "Cardboard.Medium",
            "Cardboard.Large",
            "Stone.Small",
            "Stone.Medium",
            "Stone.Large",
            "Stone.Huge",
            "Glass.Small",
            "Plastic.Small",
            "Plastic.Medium",
            "Plastic.Large",
            "Pottery.Small",
            "Pottery.Medium",
            "Pottery.Large",
            "Pottery.Huge",
            "Glass.Window",
        };

        public static GConsole.ConVar func_break_max_pieces = new GConsole.ConVar("func_break_max_pieces", "15", "The maximum number of pieces that can be created when a breakable object is broken.");
        public static GConsole.ConVar func_break_reduction_factor = new GConsole.ConVar("func_break_reduction_factor", "0.5", "The factor by which the number of pieces is reduced when the maximum is exceeded.");

    }
}
