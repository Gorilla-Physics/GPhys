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
	/// Exception thrown when a dynamic expression is invalid
	/// </summary>
	[Serializable]
	public class DynamicExpressionException : ScriptRuntimeException
	{
		/// <summary>
		/// Initializes a new instance of the <see cref="DynamicExpressionException"/> class.
		/// </summary>
		/// <param name="format">The format.</param>
		/// <param name="args">The arguments.</param>
		public DynamicExpressionException(string format, params object[] args)
			: base("<dynamic>: " + format, args)
		{

		}
		/// <summary>
		/// Initializes a new instance of the <see cref="DynamicExpressionException"/> class.
		/// </summary>
		/// <param name="message">The message.</param>
		public DynamicExpressionException(string message)
			: base("<dynamic>: " + message)
		{

		}
	}
}
