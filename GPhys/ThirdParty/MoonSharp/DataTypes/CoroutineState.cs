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
	/// State of coroutines
	/// </summary>
	public enum CoroutineState
	{
		/// <summary>
		/// This is the main coroutine
		/// </summary>
		Main,
		/// <summary>
		/// Coroutine has not started yet
		/// </summary>
		NotStarted,
		/// <summary>
		/// Coroutine is suspended
		/// </summary>
		Suspended,
		/// <summary>
		/// Coroutine has been forcefully suspended (i.e. auto-yielded)
		/// </summary>
		ForceSuspended,
		/// <summary>
		/// Coroutine is running
		/// </summary>
		Running,
		/// <summary>
		/// Coroutine has terminated
		/// </summary>
		Dead
	}
}
