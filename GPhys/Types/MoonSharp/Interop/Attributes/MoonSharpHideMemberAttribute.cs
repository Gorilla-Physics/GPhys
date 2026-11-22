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

namespace MoonSharp.Interpreter
{
	/// <summary>
	/// Lists a userdata member not to be exposed to scripts referencing it by name.
	/// </summary>
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = true, AllowMultiple = true)]
	public sealed class MoonSharpHideMemberAttribute : Attribute
	{
		/// <summary>
		/// Gets the name of the member to be hidden.
		/// </summary>
		public string MemberName { get; private set; }

		/// <summary>
		/// Initializes a new instance of the <see cref="MoonSharpHideMemberAttribute"/> class.
		/// </summary>
		/// <param name="memberName">Name of the member to hide.</param>
		public MoonSharpHideMemberAttribute(string memberName)
		{
			MemberName = memberName;
		}
	}
}
