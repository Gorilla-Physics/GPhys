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
	/// Class wrapping a request to yield a coroutine
	/// </summary>
	public class YieldRequest
	{
		/// <summary>
		/// The return values of the coroutine
		/// </summary>
		public DynValue[] ReturnValues;

		/// <summary>
		/// Gets or sets a value indicating whether this <see cref="YieldRequest"/> is a forced yield.
		/// </summary>
		public bool Forced { get; internal set; }
	}
}
