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
	/// Flags to alter the way the DynValue.CheckType and other related functions operate on data types for
	/// validation.
	/// </summary>
	[Flags]
	public enum TypeValidationFlags
	{
		/// <summary>
		/// No type validation specific behaviour
		/// </summary>
		None  = 0,
		/// <summary>
		/// Nil and Void values are allowed (and returned by the call)
		/// </summary>
		AllowNil = 0x1,
		/// <summary>
		/// Simple autoconversions are attempted: 
		/// 1) Numbers are convertible to strings
		/// 2) Strings are convertible to numbers if they contain a number
		/// 3) Everything is convertible to boolean (with void and nil converting to 'false', everything else converting to 'true')
		/// Note: if both AutoConvert and AllowNil are specified, nils will NOT be converted to false booleans.
		/// </summary>
		AutoConvert = 0x2,

		/// <summary>
		/// The default : Autoconverting values, no nils.
		/// </summary>
		Default = AutoConvert
	}
}
