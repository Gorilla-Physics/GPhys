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
using System.Text;

namespace MoonSharp.Interpreter.Interop.Converters
{
	internal static class StringConversions
	{
		internal enum StringSubtype
		{
			None,
			String,
			StringBuilder,
			Char
		}

		internal static StringSubtype GetStringSubtype(Type desiredType)
		{
			if (desiredType == typeof(string))
				return StringSubtype.String;
			else if (desiredType == typeof(StringBuilder))
				return StringSubtype.StringBuilder;
			else if (desiredType == typeof(char))
				return StringSubtype.Char;
			else
				return StringSubtype.None;
		}


		internal static object ConvertString(StringSubtype stringSubType, string str, Type desiredType, DataType dataType)
		{
			switch (stringSubType)
			{
				case StringSubtype.String:
					return str;
				case StringSubtype.StringBuilder:
					return new StringBuilder(str);
				case StringSubtype.Char:
				if (!string.IsNullOrEmpty(str))
					return str[0];
				break;
				case StringSubtype.None:
				default:
					break;
			}

			throw ScriptRuntimeException.ConvertObjectFailed(dataType, desiredType);
		}
	}
}
