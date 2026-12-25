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
    public static class Log
    {
        public const string Tag = "[GPhys] ";

        public static bool Verbose = false;

        public static void Info(object message) { Debug.Log(Tag + message); LogNotify.Push(message?.ToString(), 0); }
        public static void Warn(object message) { Debug.LogWarning(Tag + message); LogNotify.Push(message?.ToString(), 1); }
        public static void Error(object message) { Debug.LogError(Tag + message); LogNotify.Push(message?.ToString(), 2); }

        public static void Chatty(object message)
        {
            if (Verbose) Debug.Log(Tag + message);
        }

        public static void Exception(Exception e, string what = null)
        {
            var prefix = what == null ? "" : what + ": ";
            Debug.LogError(Tag + prefix + e);
            LogNotify.Push(prefix + e.GetType().Name + ": " + e.Message, 2);
        }
    }
}
