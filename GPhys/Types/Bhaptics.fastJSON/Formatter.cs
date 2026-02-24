// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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

using System.Text;

namespace Bhaptics.fastJSON;

internal static class Formatter
{
	private static string _indent = "   ";

	public static void AppendIndent(StringBuilder sb, int count)
	{
		while (count > 0)
		{
			sb.Append(_indent);
			count--;
		}
	}

	public static string PrettyPrint(string input)
	{
		return PrettyPrint(input, "   ");
	}

	public static string PrettyPrint(string input, string spaces)
	{
		_indent = spaces;
		StringBuilder stringBuilder = new StringBuilder();
		int num = 0;
		int length = input.Length;
		char[] array = input.ToCharArray();
		for (int i = 0; i < length; i++)
		{
			char c = array[i];
			if (c == '"')
			{
				bool flag = true;
				while (flag)
				{
					stringBuilder.Append(c);
					c = array[++i];
					switch (c)
					{
					case '\\':
						stringBuilder.Append(c);
						c = array[++i];
						break;
					case '"':
						flag = false;
						break;
					}
				}
			}
			switch (c)
			{
			case '[':
			case '{':
				stringBuilder.Append(c);
				stringBuilder.AppendLine();
				AppendIndent(stringBuilder, ++num);
				break;
			case ']':
			case '}':
				stringBuilder.AppendLine();
				AppendIndent(stringBuilder, --num);
				stringBuilder.Append(c);
				break;
			case ',':
				stringBuilder.Append(c);
				stringBuilder.AppendLine();
				AppendIndent(stringBuilder, num);
				break;
			case ':':
				stringBuilder.Append(" : ");
				break;
			default:
				if (!char.IsWhiteSpace(c))
				{
					stringBuilder.Append(c);
				}
				break;
			}
		}
		return stringBuilder.ToString();
	}
}
