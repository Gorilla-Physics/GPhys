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
	/// Marks a property as a configruation property
	/// </summary>
	[AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = true)]
	public sealed class MoonSharpPropertyAttribute : Attribute
	{
		/// <summary>
		/// The metamethod name (like '__div', '__ipairs', etc.)
		/// </summary>
		public string Name { get; private set; }


		/// <summary>
		/// Initializes a new instance of the <see cref="MoonSharpPropertyAttribute"/> class.
		/// </summary>
		public MoonSharpPropertyAttribute()
		{

		}

		/// <summary>
		/// Initializes a new instance of the <see cref="MoonSharpPropertyAttribute"/> class.
		/// </summary>
		/// <param name="name">The name for this property</param>
		public MoonSharpPropertyAttribute(string name)
		{
			Name = name;
		}
	}

}
