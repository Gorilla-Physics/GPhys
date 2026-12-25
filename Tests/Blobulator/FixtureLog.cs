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
        public static void Info(object message) => Debug.Log("[GPhys] " + message);
        public static void Warn(object message) => Debug.LogWarning("[GPhys] " + message);
        public static void Error(object message) => Debug.LogError("[GPhys] " + message);
        public static void Exception(Exception e, string what = null) => Debug.LogException(e);
    }
}
