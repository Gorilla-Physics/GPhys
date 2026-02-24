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

public class CloseEventArgs : EventArgs
{
	private bool _clean;

	private PayloadData _payloadData;

	internal PayloadData PayloadData => _payloadData;

	public ushort Code => _payloadData.Code;

	public string Reason => _payloadData.Reason ?? string.Empty;

	public bool WasClean
	{
		get
		{
			return _clean;
		}
		internal set
		{
			_clean = value;
		}
	}

	internal CloseEventArgs()
	{
		_payloadData = PayloadData.Empty;
	}

	internal CloseEventArgs(ushort code)
		: this(code, null)
	{
	}

	internal CloseEventArgs(CloseStatusCode code)
		: this((ushort)code, null)
	{
	}

	internal CloseEventArgs(PayloadData payloadData)
	{
		_payloadData = payloadData;
	}

	internal CloseEventArgs(ushort code, string reason)
	{
		_payloadData = new PayloadData(code, reason);
	}

	internal CloseEventArgs(CloseStatusCode code, string reason)
		: this((ushort)code, reason)
	{
	}
}
