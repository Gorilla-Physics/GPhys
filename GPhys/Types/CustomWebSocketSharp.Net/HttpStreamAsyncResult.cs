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
using System.Threading;

namespace CustomWebSocketSharp.Net;

internal class HttpStreamAsyncResult : IAsyncResult
{
	private byte[] _buffer;

	private AsyncCallback _callback;

	private bool _completed;

	private int _count;

	private Exception _exception;

	private int _offset;

	private object _state;

	private object _sync;

	private int _syncRead;

	private ManualResetEvent _waitHandle;

	internal byte[] Buffer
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

	internal int Count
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

	internal Exception Exception => _exception;

	internal bool HasException => _exception != null;

	internal int Offset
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

	internal int SyncRead
	{
		get
		{
			return _syncRead;
		}
		set
		{
			_syncRead = value;
		}
	}

	public object AsyncState => _state;

	public WaitHandle AsyncWaitHandle
	{
		get
		{
			lock (_sync)
			{
				return _waitHandle ?? (_waitHandle = new ManualResetEvent(_completed));
			}
		}
	}

	public bool CompletedSynchronously => _syncRead == _count;

	public bool IsCompleted
	{
		get
		{
			lock (_sync)
			{
				return _completed;
			}
		}
	}

	internal HttpStreamAsyncResult(AsyncCallback callback, object state)
	{
		_callback = callback;
		_state = state;
		_sync = new object();
	}

	internal void Complete()
	{
		lock (_sync)
		{
			if (_completed)
			{
				return;
			}
			_completed = true;
			if (_waitHandle != null)
			{
				_waitHandle.Set();
			}
			if (_callback != null)
			{
				_callback.BeginInvoke(this, delegate(IAsyncResult ar)
				{
					_callback.EndInvoke(ar);
				}, null);
			}
		}
	}

	internal void Complete(Exception exception)
	{
		_exception = exception;
		Complete();
	}
}
