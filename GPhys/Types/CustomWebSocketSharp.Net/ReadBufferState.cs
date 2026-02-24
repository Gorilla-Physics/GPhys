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

namespace CustomWebSocketSharp.Net;

internal class ReadBufferState
{
	private HttpStreamAsyncResult _asyncResult;

	private byte[] _buffer;

	private int _count;

	private int _initialCount;

	private int _offset;

	public HttpStreamAsyncResult AsyncResult
	{
		get
		{
			return _asyncResult;
		}
		set
		{
			_asyncResult = value;
		}
	}

	public byte[] Buffer
	{
		get
		{
			return _buffer;
		}
		set
		{
			_buffer = value;
		}
	}

	public int Count
	{
		get
		{
			return _count;
		}
		set
		{
			_count = value;
		}
	}

	public int InitialCount
	{
		get
		{
			return _initialCount;
		}
		set
		{
			_initialCount = value;
		}
	}

	public int Offset
	{
		get
		{
			return _offset;
		}
		set
		{
			_offset = value;
		}
	}

	public ReadBufferState(byte[] buffer, int offset, int count, HttpStreamAsyncResult asyncResult)
	{
		_buffer = buffer;
		_offset = offset;
		_count = count;
		_initialCount = count;
		_asyncResult = asyncResult;
	}
}
