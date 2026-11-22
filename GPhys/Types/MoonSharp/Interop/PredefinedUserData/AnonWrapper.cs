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

namespace MoonSharp.Interpreter.Interop
{
	/// <summary>
	/// Internal type used by <see cref="AnonWrapper{T}"/> for registration
	/// </summary>
	public class AnonWrapper
	{
	}

	/// <summary>
	/// Wrapper which allows for easier management of userdata without registering a new userdata type - useful 
	/// if a type which is not exposed to scripts but can be managed as a "black box" by scripts is desired.
	/// </summary>
	/// <typeparam name="T">The type to wrap</typeparam>
	public class AnonWrapper<T> : AnonWrapper
	{
		/// <summary>
		/// Initializes a new instance of the <see cref="AnonWrapper{T}"/> class.
		/// </summary>
		public AnonWrapper()
		{
		}

		/// <summary>
		/// Initializes a new instance of the <see cref="AnonWrapper{T}"/> class.
		/// </summary>
		/// <param name="o">The o.</param>
		public AnonWrapper(T o)
		{
			Value = o;
		}

		/// <summary>
		/// Gets or sets the value this instance wraps.
		/// </summary>
		public T Value { get; set; }
	}

}
