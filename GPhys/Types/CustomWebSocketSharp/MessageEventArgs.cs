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

public class MessageEventArgs : EventArgs
{
	private string _data;

	private bool _dataSet;

	private Opcode _opcode;

	private byte[] _rawData;

	internal Opcode Opcode => _opcode;

	public string Data
	{
		get
		{
			setData();
			return _data;
		}
	}

	public bool IsBinary => _opcode == Opcode.Binary;

	public bool IsPing => _opcode == Opcode.Ping;

	public bool IsText => _opcode == Opcode.Text;

	public byte[] RawData
	{
		get
		{
			setData();
			return _rawData;
		}
	}

	internal MessageEventArgs(WebSocketFrame frame)
	{
		_opcode = frame.Opcode;
		_rawData = frame.PayloadData.ApplicationData;
	}

	internal MessageEventArgs(Opcode opcode, byte[] rawData)
	{
		if ((ulong)rawData.LongLength > PayloadData.MaxLength)
		{
			throw new WebSocketException(CloseStatusCode.TooBig);
		}
		_opcode = opcode;
		_rawData = rawData;
	}

	private void setData()
	{
		if (!_dataSet)
		{
			if (_opcode == Opcode.Binary)
			{
				_dataSet = true;
				return;
			}
			_data = _rawData.UTF8Decode();
			_dataSet = true;
		}
	}
}
