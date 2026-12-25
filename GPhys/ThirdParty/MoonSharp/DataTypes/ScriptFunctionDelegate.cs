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
	/// A Delegate type which can wrap a script function
	/// </summary>
	/// <param name="args">The arguments.</param>
	/// <returns>The return value of the script function</returns>
	public delegate object ScriptFunctionDelegate(params object[] args);
	/// <summary>
	/// A Delegate type which can wrap a script function with a generic typed return value
	/// </summary>
	/// <typeparam name="T"></typeparam>
	/// <param name="args">The arguments.</param>
	/// <returns>The return value of the script function</returns>
	public delegate T ScriptFunctionDelegate<T>(params object[] args);
}
