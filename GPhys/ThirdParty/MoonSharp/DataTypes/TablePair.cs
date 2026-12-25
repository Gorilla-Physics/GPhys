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
	/// A class representing a key/value pair for Table use
	/// </summary>
	public struct TablePair
	{
		private static TablePair s_NilNode = new TablePair(DynValue.Nil, DynValue.Nil);
		private DynValue key, value;

		/// <summary>
		/// Gets the key.
		/// </summary>
		public DynValue Key 
		{
			get { return key; }
			private set { Key = key; }
		}

		/// <summary>
		/// Gets or sets the value.
		/// </summary>
		public DynValue Value
		{
			get { return value; }
			set { if (key.IsNotNil()) Value = value; }
		}


		/// <summary>
		/// Initializes a new instance of the <see cref="TablePair"/> struct.
		/// </summary>
		/// <param name="key">The key.</param>
		/// <param name="val">The value.</param>
		public TablePair(DynValue key, DynValue val) 
		{
			this.key = key;
			this.value = val;
		}

		/// <summary>
		/// Gets the nil pair
		/// </summary>
		public static TablePair Nil { get { return s_NilNode; } }
	}
}
