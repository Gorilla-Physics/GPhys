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

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Bhaptics.fastJSON;

internal sealed class JsonParser
{
	private enum Token
	{
		None = -1,
		Curly_Open,
		Curly_Close,
		Squared_Open,
		Squared_Close,
		Colon,
		Comma,
		String,
		Number,
		True,
		False,
		Null
	}

	private readonly string json;

	private readonly StringBuilder s = new StringBuilder();

	private Token lookAheadToken = Token.None;

	private int index;

	internal JsonParser(string json)
	{
		this.json = json;
	}

	public object Decode()
	{
		return ParseValue();
	}

	private Dictionary<string, object> ParseObject()
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		ConsumeToken();
		while (true)
		{
			switch (LookAhead())
			{
			case Token.Comma:
				ConsumeToken();
				continue;
			case Token.Curly_Close:
				ConsumeToken();
				return dictionary;
			}
			string key = ParseString();
			if (NextToken() != Token.Colon)
			{
				throw new Exception("Expected colon at index " + index);
			}
			object value = ParseValue();
			dictionary[key] = value;
		}
	}

	private List<object> ParseArray()
	{
		List<object> list = new List<object>();
		ConsumeToken();
		while (true)
		{
			switch (LookAhead())
			{
			case Token.Comma:
				ConsumeToken();
				break;
			case Token.Squared_Close:
				ConsumeToken();
				return list;
			default:
				list.Add(ParseValue());
				break;
			}
		}
	}

	private object ParseValue()
	{
		switch (LookAhead())
		{
		case Token.Number:
			return ParseNumber();
		case Token.String:
			return ParseString();
		case Token.Curly_Open:
			return ParseObject();
		case Token.Squared_Open:
			return ParseArray();
		case Token.True:
			ConsumeToken();
			return true;
		case Token.False:
			ConsumeToken();
			return false;
		case Token.Null:
			ConsumeToken();
			return null;
		default:
			throw new Exception("Unrecognized token at index" + index);
		}
	}

	private string ParseString()
	{
		ConsumeToken();
		s.Length = 0;
		int num = -1;
		int length = json.Length;
		string text = json;
		while (index < length)
		{
			switch (text[index++])
			{
			case '"':
				if (num != -1)
				{
					if (s.Length == 0)
					{
						return json.Substring(num, index - num - 1);
					}
					s.Append(json, num, index - num - 1);
				}
				return s.ToString();
			default:
				if (num == -1)
				{
					num = index - 1;
				}
				continue;
			case '\\':
				break;
			}
			if (index == length)
			{
				break;
			}
			if (num != -1)
			{
				s.Append(json, num, index - num - 1);
				num = -1;
			}
			switch (text[index++])
			{
			case '"':
				s.Append('"');
				break;
			case '\\':
				s.Append('\\');
				break;
			case '/':
				s.Append('/');
				break;
			case 'b':
				s.Append('\b');
				break;
			case 'f':
				s.Append('\f');
				break;
			case 'n':
				s.Append('\n');
				break;
			case 'r':
				s.Append('\r');
				break;
			case 't':
				s.Append('\t');
				break;
			case 'u':
				if (length - index >= 4)
				{
					uint num2 = ParseUnicode(text[index], text[index + 1], text[index + 2], text[index + 3]);
					s.Append((char)num2);
					index += 4;
				}
				break;
			}
		}
		throw new Exception("Unexpectedly reached end of string");
	}

	private uint ParseSingleChar(char c1, uint multipliyer)
	{
		uint result = 0u;
		if (c1 >= '0' && c1 <= '9')
		{
			result = (uint)(c1 - 48) * multipliyer;
		}
		else if (c1 >= 'A' && c1 <= 'F')
		{
			result = (uint)(c1 - 65 + 10) * multipliyer;
		}
		else if (c1 >= 'a' && c1 <= 'f')
		{
			result = (uint)(c1 - 97 + 10) * multipliyer;
		}
		return result;
	}

	private uint ParseUnicode(char c1, char c2, char c3, char c4)
	{
		uint num = ParseSingleChar(c1, 4096u);
		uint num2 = ParseSingleChar(c2, 256u);
		uint num3 = ParseSingleChar(c3, 16u);
		uint num4 = ParseSingleChar(c4, 1u);
		return num + num2 + num3 + num4;
	}

	private long CreateLong(string s)
	{
		long num = 0L;
		bool flag = false;
		foreach (char c in s)
		{
			switch (c)
			{
			case '-':
				flag = true;
				break;
			case '+':
				flag = false;
				break;
			default:
				num *= 10;
				num += c - 48;
				break;
			}
		}
		if (!flag)
		{
			return num;
		}
		return -num;
	}

	private object ParseNumber()
	{
		ConsumeToken();
		int num = index - 1;
		bool flag = false;
		while (index != json.Length)
		{
			char c = json[index];
			if ((c < '0' || c > '9') && c != '.' && c != '-' && c != '+' && c != 'e' && c != 'E')
			{
				break;
			}
			if (c == '.' || c == 'e' || c == 'E')
			{
				flag = true;
			}
			if (++index == json.Length)
			{
				break;
			}
		}
		if (flag)
		{
			return double.Parse(json.Substring(num, index - num), NumberFormatInfo.InvariantInfo);
		}
		if (index - num < 20 && json[num] != '-')
		{
			return JSON.CreateLong(json, num, index - num);
		}
		return decimal.Parse(json.Substring(num, index - num), NumberFormatInfo.InvariantInfo);
	}

	private Token LookAhead()
	{
		if (lookAheadToken != Token.None)
		{
			return lookAheadToken;
		}
		return lookAheadToken = NextTokenCore();
	}

	private void ConsumeToken()
	{
		lookAheadToken = Token.None;
	}

	private Token NextToken()
	{
		Token result = ((lookAheadToken != Token.None) ? lookAheadToken : NextTokenCore());
		lookAheadToken = Token.None;
		return result;
	}

	private Token NextTokenCore()
	{
		char c;
		do
		{
			c = json[index];
			if (c == '/' && json[index + 1] == '/')
			{
				index++;
				index++;
				do
				{
					c = json[index];
				}
				while (c != '\r' && c != '\n' && ++index < json.Length);
			}
			switch (c)
			{
			case '\t':
			case '\n':
			case '\r':
			case ' ':
				continue;
			}
			break;
		}
		while (++index < json.Length);
		if (index == json.Length)
		{
			throw new Exception("Reached end of string unexpectedly");
		}
		c = json[index];
		index++;
		switch (c)
		{
		case '{':
			return Token.Curly_Open;
		case '}':
			return Token.Curly_Close;
		case '[':
			return Token.Squared_Open;
		case ']':
			return Token.Squared_Close;
		case ',':
			return Token.Comma;
		case '"':
			return Token.String;
		case '+':
		case '-':
		case '.':
		case '0':
		case '1':
		case '2':
		case '3':
		case '4':
		case '5':
		case '6':
		case '7':
		case '8':
		case '9':
			return Token.Number;
		case ':':
			return Token.Colon;
		case 'f':
			if (json.Length - index >= 4 && json[index] == 'a' && json[index + 1] == 'l' && json[index + 2] == 's' && json[index + 3] == 'e')
			{
				index += 4;
				return Token.False;
			}
			break;
		case 't':
			if (json.Length - index >= 3 && json[index] == 'r' && json[index + 1] == 'u' && json[index + 2] == 'e')
			{
				index += 3;
				return Token.True;
			}
			break;
		case 'n':
			if (json.Length - index >= 3 && json[index] == 'u' && json[index + 1] == 'l' && json[index + 2] == 'l')
			{
				index += 3;
				return Token.Null;
			}
			break;
		}
		throw new Exception("Could not find token at index " + --index);
	}
}
