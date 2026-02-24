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

namespace CustomWebSocketSharp;

public class WebSocketException : Exception
{
	private CloseStatusCode _code;

	public CloseStatusCode Code => _code;

	internal WebSocketException()
		: this(CloseStatusCode.Abnormal, null, null)
	{
	}

	internal WebSocketException(Exception innerException)
		: this(CloseStatusCode.Abnormal, null, innerException)
	{
	}

	internal WebSocketException(string message)
		: this(CloseStatusCode.Abnormal, message, null)
	{
	}

	internal WebSocketException(CloseStatusCode code)
		: this(code, null, null)
	{
	}

	internal WebSocketException(string message, Exception innerException)
		: this(CloseStatusCode.Abnormal, message, innerException)
	{
	}

	internal WebSocketException(CloseStatusCode code, Exception innerException)
		: this(code, null, innerException)
	{
	}

	internal WebSocketException(CloseStatusCode code, string message)
		: this(code, message, null)
	{
	}

	internal WebSocketException(CloseStatusCode code, string message, Exception innerException)
		: base(message ?? code.GetMessage(), innerException)
	{
		_code = code;
	}
}
