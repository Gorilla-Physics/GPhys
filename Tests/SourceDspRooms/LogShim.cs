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
using UnityEngine;

namespace GPhys
{
    internal static class Log
    {
        internal static void Info(object o) => Debug.Log(o);
        internal static void Warn(object o) => Debug.LogWarning(o);
        internal static void Error(object o) => Debug.LogError(o);
        internal static void Chatty(object o) { }
        internal static void Exception(Exception e, string what = null) => Debug.LogError(what + " " + e);
    }
}
