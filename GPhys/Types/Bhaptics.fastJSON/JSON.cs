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

namespace Bhaptics.fastJSON;

public static class JSON
{
	public static JSONParameters Parameters = new JSONParameters();

	public static string ToNiceJSON(object obj)
	{
		return Beautify(ToJSON(obj, Parameters));
	}

	public static string ToNiceJSON(object obj, JSONParameters param)
	{
		return Beautify(ToJSON(obj, param), param.FormatterIndentSpaces);
	}

	public static string ToJSON(object obj)
	{
		return ToJSON(obj, Parameters);
	}

	public static string ToJSON(object obj, JSONParameters param)
	{
		param.FixValues();
		Type type = null;
		if (obj == null)
		{
			return "null";
		}
		if (obj.GetType().IsGenericType)
		{
			type = Reflection.Instance.GetGenericTypeDefinition(obj.GetType());
		}
		if (type == typeof(Dictionary<, >) || type == typeof(List<>))
		{
			param.UsingGlobalTypes = false;
		}
		if (param.EnableAnonymousTypes)
		{
			param.UseExtensions = false;
			param.UsingGlobalTypes = false;
		}
		return new JSONSerializer(param).ConvertToJSON(obj);
	}

	public static object Parse(string json)
	{
		return new JsonParser(json).Decode();
	}

	public static T ToObject<T>(string json)
	{
		return new deserializer(Parameters).ToObject<T>(json);
	}

	public static T ToObject<T>(string json, JSONParameters param)
	{
		return new deserializer(param).ToObject<T>(json);
	}

	public static object ToObject(string json)
	{
		return new deserializer(Parameters).ToObject(json, null);
	}

	public static object ToObject(string json, JSONParameters param)
	{
		return new deserializer(param).ToObject(json, null);
	}

	public static object ToObject(string json, Type type)
	{
		return new deserializer(Parameters).ToObject(json, type);
	}

	public static object ToObject(string json, Type type, JSONParameters par)
	{
		return new deserializer(par).ToObject(json, type);
	}

	public static object FillObject(object input, string json)
	{
		if (!(new JsonParser(json).Decode() is Dictionary<string, object> d))
		{
			return null;
		}
		return new deserializer(Parameters).ParseDictionary(d, null, input.GetType(), input);
	}

	public static object DeepCopy(object obj)
	{
		return new deserializer(Parameters).ToObject(ToJSON(obj));
	}

	public static T DeepCopy<T>(T obj)
	{
		return new deserializer(Parameters).ToObject<T>(ToJSON(obj));
	}

	public static string Beautify(string input)
	{
		string spaces = new string(' ', Parameters.FormatterIndentSpaces);
		return Formatter.PrettyPrint(input, spaces);
	}

	public static string Beautify(string input, byte spaces)
	{
		string spaces2 = new string(' ', spaces);
		return Formatter.PrettyPrint(input, spaces2);
	}

	public static void RegisterCustomType(Type type, Serialize serializer, Deserialize deserializer)
	{
		Reflection.Instance.RegisterCustomType(type, serializer, deserializer);
	}

	public static void ClearReflectionCache()
	{
		Reflection.Instance.ClearReflectionCache();
	}

	internal static long CreateLong(string s, int index, int count)
	{
		long num = 0L;
		bool flag = false;
		int num2 = 0;
		while (num2 < count)
		{
			char c = s[index];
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
			num2++;
			index++;
		}
		if (flag)
		{
			num = -num;
		}
		return num;
	}
}
