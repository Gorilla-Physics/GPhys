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

namespace CustomWebSocketSharp.Net;

internal class Chunk
{
	private byte[] _data;

	private int _offset;

	public int ReadLeft => _data.Length - _offset;

	public Chunk(byte[] data)
	{
		_data = data;
	}

	public int Read(byte[] buffer, int offset, int count)
	{
		int num = _data.Length - _offset;
		if (num == 0)
		{
			return num;
		}
		if (count > num)
		{
			count = num;
		}
		Buffer.BlockCopy(_data, _offset, buffer, offset, count);
		_offset += count;
		return count;
	}
}
