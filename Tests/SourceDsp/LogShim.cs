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

namespace GPhys
{
    internal static class Log
    {
        internal static bool Verbose;

        internal static void Info(object o) { if (Verbose) Console.WriteLine("[info] " + o); }
        internal static void Warn(object o) { Console.WriteLine("[warn] " + o); }
        internal static void Error(object o) { Console.WriteLine("[error] " + o); }
        internal static void Chatty(object o) { if (Verbose) Console.WriteLine("[chatty] " + o); }
        internal static void Exception(Exception e, string what = null) => Console.WriteLine("[exception] " + what + " " + e);
    }
}
