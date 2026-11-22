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

namespace MoonSharp.Interpreter.Diagnostics
{
	/// <summary>
	/// Enumeration of the possible performance counters
	/// </summary>
	public enum PerformanceCounter
	{
		/// <summary>
		/// Measures the time spent parsing the source creating the AST
		/// </summary>
		AstCreation,
		/// <summary>
		/// Measures the time spent converting ASTs in bytecode
		/// </summary>
		Compilation,
		/// <summary>
		/// Measures the time spent in executing scripts
		/// </summary>
		Execution,
		/// <summary>
		/// Measures the on the fly creation/compilation of functions in userdata descriptors
		/// </summary>
		AdaptersCompilation,

		/// <summary>
		/// Sentinel value to get the enum size
		/// </summary>
		LastValue
	}
}
