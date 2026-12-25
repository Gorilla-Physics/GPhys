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

namespace MoonSharp.Interpreter.Debugging
{
	/// <summary>
	/// Enumeration of the possible watch types
	/// </summary>
	public enum WatchType
	{
		/// <summary>
		/// A real variable watch
		/// </summary>
		Watches,
		/// <summary>
		/// The status of the v-stack
		/// </summary>
		VStack,
		/// <summary>
		/// The call stack
		/// </summary>
		CallStack,
		/// <summary>
		/// The list of coroutines
		/// </summary>
		Coroutines,
		/// <summary>
		/// Local variables for the current frame.
		/// </summary>
		Locals,
		/// <summary>
		/// Closure variables for the current frame.
		/// </summary>
		Closure,
		/// <summary>
		/// The list of currently active coroutines
		/// </summary>
		Threads,
		/// <summary>
		/// The maximum value of this enum
		/// </summary>
		MaxValue
	}
}
