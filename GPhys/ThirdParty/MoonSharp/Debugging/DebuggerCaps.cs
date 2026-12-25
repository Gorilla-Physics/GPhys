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
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace MoonSharp.Interpreter.Debugging
{
	/// <summary>
	/// Enumeration of capabilities for a debugger
	/// </summary>
	[Flags]
	public enum DebuggerCaps
	{
		/// <summary>
		/// Flag set if the debugger can debug source code
		/// </summary>
		CanDebugSourceCode = 0x1,
		/// <summary>
		/// Flag set if the can debug VM bytecode
		/// </summary>
		CanDebugByteCode = 0x2,
		/// <summary>
		/// Flag set if the debugger uses breakpoints based on lines instead of tokens
		/// </summary>
		HasLineBasedBreakpoints = 0x4
	}
}
