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

public class ErrorEventArgs : EventArgs
{
	private Exception _exception;

	private string _message;

	public Exception Exception => _exception;

	public string Message => _message;

	internal ErrorEventArgs(string message)
		: this(message, null)
	{
	}

	internal ErrorEventArgs(string message, Exception exception)
	{
		_message = message;
		_exception = exception;
	}
}
