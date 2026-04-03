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

namespace GPhys.Types
{
    #region Cosmetic

    [System.AttributeUsage(AttributeTargets.All, Inherited = false, AllowMultiple = false)]
    public sealed class UnusedAttribute : Attribute
    {
        public UnusedAttribute()
        { }
    }

    #endregion Cosmetic

    #region Roslyn

    public sealed class ExtremelyDeprecatedAttribute : Attribute
    {
        public ExtremelyDeprecatedAttribute()
        { }
    }

    public sealed class IgnoreUnusedAttribute : Attribute
    {
        public IgnoreUnusedAttribute()
        { }
    }

    #endregion Roslyn

    #region Other

    [AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
    public class NetworkedValueAttribute : Attribute
    {
    }
    [AttributeUsage(AttributeTargets.Method)]
    public class NetworkedFunctionAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public class GPhysRPCAttribute : Attribute
    {
        public string Name { get; }
        public GPhysRPCAttribute(string name = null)
        {
            Name = name;
        }
    }

    #endregion
}
