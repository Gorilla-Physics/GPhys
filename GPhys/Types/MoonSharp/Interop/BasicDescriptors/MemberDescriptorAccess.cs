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

namespace MoonSharp.Interpreter.Interop.BasicDescriptors
{
	/// <summary>
	/// Permissions for members access
	/// </summary>
	[Flags]
	public enum MemberDescriptorAccess
	{
		/// <summary>
		/// The member can be read from
		/// </summary>
		CanRead = 1,
		/// <summary>
		/// The member can be written to
		/// </summary>
		CanWrite = 2,
		/// <summary>
		/// The can be invoked
		/// </summary>
		CanExecute = 4
	}







}
