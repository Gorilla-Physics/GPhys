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

namespace MoonSharp.Interpreter
{
	/// <summary>
	/// Enumeration of the types of SymbolRef
	/// </summary>
	public enum SymbolRefType
	{
		/// <summary>
		/// The symbol ref of a local variable
		/// </summary>
		Local,
		/// <summary>
		/// The symbol ref of an upvalue variable
		/// </summary>
		Upvalue,
		/// <summary>
		/// The symbol ref of a global variable
		/// </summary>
		Global,
		/// <summary>
		/// The symbol ref of the global environment
		/// </summary>
		DefaultEnv,
	}
}
