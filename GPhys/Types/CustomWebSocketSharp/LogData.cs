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
using System.Diagnostics;
using System.Reflection;
using System.Text;

namespace CustomWebSocketSharp;

public class LogData
{
	private StackFrame _caller;

	private DateTime _date;

	private LogLevel _level;

	private string _message;

	public StackFrame Caller => _caller;

	public DateTime Date => _date;

	public LogLevel Level => _level;

	public string Message => _message;

	internal LogData(LogLevel level, StackFrame caller, string message)
	{
		_level = level;
		_caller = caller;
		_message = message ?? string.Empty;
		_date = DateTime.Now;
	}

	public override string ToString()
	{
		string text = $"{_date}|{_level,-5}|";
		MethodBase method = _caller.GetMethod();
		Type declaringType = method.DeclaringType;
		string arg = $"{text}{declaringType.Name}.{method.Name}|";
		string[] array = _message.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');
		if (array.Length <= 1)
		{
			return $"{arg}{_message}";
		}
		StringBuilder stringBuilder = new StringBuilder($"{arg}{array[0]}\n", 64);
		string format = $"{{0,{text.Length}}}{{1}}\n";
		for (int i = 1; i < array.Length; i++)
		{
			stringBuilder.AppendFormat(format, "", array[i]);
		}
		stringBuilder.Length--;
		return stringBuilder.ToString();
	}
}
