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
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using CustomWebSocketSharp.Net;

namespace CustomWebSocketSharp.Server;

public class WebSocketServiceManager
{
	private volatile bool _clean;

	private Dictionary<string, WebSocketServiceHost> _hosts;

	private Logger _logger;

	private volatile ServerState _state;

	private object _sync;

	private TimeSpan _waitTime;

	public int Count
	{
		get
		{
			lock (_sync)
			{
				return _hosts.Count;
			}
		}
	}

	public IEnumerable<WebSocketServiceHost> Hosts
	{
		get
		{
			lock (_sync)
			{
				return _hosts.Values.ToList();
			}
		}
	}

	public WebSocketServiceHost this[string path]
	{
		get
		{
			if (path == null)
			{
				throw new ArgumentNullException("path");
			}
			if (path.Length == 0)
			{
				throw new ArgumentException("An empty string.", "path");
			}
			if (path[0] != '/')
			{
				throw new ArgumentException("Not an absolute path.", "path");
			}
			if (path.IndexOfAny(new char[2] { '?', '#' }) > -1)
			{
				throw new ArgumentException("It includes either or both query and fragment components.", "path");
			}
			InternalTryGetServiceHost(path, out var host);
			return host;
		}
	}

	public bool KeepClean
	{
		get
		{
			return _clean;
		}
		internal set
		{
			lock (_sync)
			{
				if (!(value ^ _clean))
				{
					return;
				}
				_clean = value;
				foreach (WebSocketServiceHost value2 in _hosts.Values)
				{
					value2.KeepClean = value;
				}
			}
		}
	}

	public IEnumerable<string> Paths
	{
		get
		{
			lock (_sync)
			{
				return _hosts.Keys.ToList();
			}
		}
	}

	[Obsolete("This property will be removed.")]
	public int SessionCount
	{
		get
		{
			int num = 0;
			foreach (WebSocketServiceHost host in Hosts)
			{
				if (_state != ServerState.Start)
				{
					break;
				}
				num += host.Sessions.Count;
			}
			return num;
		}
	}

	public TimeSpan WaitTime
	{
		get
		{
			return _waitTime;
		}
		internal set
		{
			lock (_sync)
			{
				if (value == _waitTime)
				{
					return;
				}
				_waitTime = value;
				foreach (WebSocketServiceHost value2 in _hosts.Values)
				{
					value2.WaitTime = value;
				}
			}
		}
	}

	internal WebSocketServiceManager()
		: this(new Logger())
	{
	}

	internal WebSocketServiceManager(Logger logger)
	{
		_logger = logger;
		_clean = true;
		_hosts = new Dictionary<string, WebSocketServiceHost>();
		_state = ServerState.Ready;
		_sync = ((ICollection)_hosts).SyncRoot;
		_waitTime = TimeSpan.FromSeconds(1.0);
	}

	private void broadcast(Opcode opcode, byte[] data, Action completed)
	{
		Dictionary<CompressionMethod, byte[]> dictionary = new Dictionary<CompressionMethod, byte[]>();
		try
		{
			foreach (WebSocketServiceHost host in Hosts)
			{
				if (_state == ServerState.Start)
				{
					host.Sessions.Broadcast(opcode, data, dictionary);
					continue;
				}
				break;
			}
			completed?.Invoke();
		}
		catch (Exception ex)
		{
			_logger.Fatal(ex.ToString());
		}
		finally
		{
			dictionary.Clear();
		}
	}

	private void broadcast(Opcode opcode, Stream stream, Action completed)
	{
		Dictionary<CompressionMethod, Stream> dictionary = new Dictionary<CompressionMethod, Stream>();
		try
		{
			foreach (WebSocketServiceHost host in Hosts)
			{
				if (_state == ServerState.Start)
				{
					host.Sessions.Broadcast(opcode, stream, dictionary);
					continue;
				}
				break;
			}
			completed?.Invoke();
		}
		catch (Exception ex)
		{
			_logger.Fatal(ex.ToString());
		}
		finally
		{
			foreach (Stream value in dictionary.Values)
			{
				value.Dispose();
			}
			dictionary.Clear();
		}
	}

	private void broadcastAsync(Opcode opcode, byte[] data, Action completed)
	{
		ThreadPool.QueueUserWorkItem(delegate
		{
			broadcast(opcode, data, completed);
		});
	}

	private void broadcastAsync(Opcode opcode, Stream stream, Action completed)
	{
		ThreadPool.QueueUserWorkItem(delegate
		{
			broadcast(opcode, stream, completed);
		});
	}

	private Dictionary<string, Dictionary<string, bool>> broadping(byte[] frameAsBytes, TimeSpan timeout)
	{
		Dictionary<string, Dictionary<string, bool>> dictionary = new Dictionary<string, Dictionary<string, bool>>();
		foreach (WebSocketServiceHost host in Hosts)
		{
			if (_state != ServerState.Start)
			{
				break;
			}
			dictionary.Add(host.Path, host.Sessions.Broadping(frameAsBytes, timeout));
		}
		return dictionary;
	}

	internal void Add<TBehavior>(string path, Func<TBehavior> creator) where TBehavior : WebSocketBehavior
	{
		path = HttpUtility.UrlDecode(path).TrimSlashFromEnd();
		lock (_sync)
		{
			if (_hosts.TryGetValue(path, out var value))
			{
				throw new ArgumentException("Already in use.", "path");
			}
			value = new WebSocketServiceHost<TBehavior>(path, creator, null, _logger);
			if (!_clean)
			{
				value.KeepClean = false;
			}
			if (_waitTime != value.WaitTime)
			{
				value.WaitTime = _waitTime;
			}
			if (_state == ServerState.Start)
			{
				value.Start();
			}
			_hosts.Add(path, value);
		}
	}

	internal bool InternalTryGetServiceHost(string path, out WebSocketServiceHost host)
	{
		path = HttpUtility.UrlDecode(path).TrimSlashFromEnd();
		lock (_sync)
		{
			return _hosts.TryGetValue(path, out host);
		}
	}

	internal bool Remove(string path)
	{
		path = HttpUtility.UrlDecode(path).TrimSlashFromEnd();
		WebSocketServiceHost value;
		lock (_sync)
		{
			if (!_hosts.TryGetValue(path, out value))
			{
				return false;
			}
			_hosts.Remove(path);
		}
		if (value.State == ServerState.Start)
		{
			value.Stop(1001, string.Empty);
		}
		return true;
	}

	internal void Start()
	{
		lock (_sync)
		{
			foreach (WebSocketServiceHost value in _hosts.Values)
			{
				value.Start();
			}
			_state = ServerState.Start;
		}
	}

	internal void Stop(ushort code, string reason)
	{
		lock (_sync)
		{
			_state = ServerState.ShuttingDown;
			foreach (WebSocketServiceHost value in _hosts.Values)
			{
				value.Stop(code, reason);
			}
			_state = ServerState.Stop;
		}
	}

	internal void Stop(CloseEventArgs e, bool send, bool receive)
	{
		lock (_sync)
		{
			_state = ServerState.ShuttingDown;
			byte[] frameAsBytes = (send ? WebSocketFrame.CreateCloseFrame(e.PayloadData, mask: false).ToArray() : null);
			foreach (WebSocketServiceHost value in _hosts.Values)
			{
				value.Sessions.Stop(e, frameAsBytes, receive);
			}
			_hosts.Clear();
			_state = ServerState.Stop;
		}
	}

	public void AddService<TBehavior>(string path, Action<TBehavior> initializer) where TBehavior : WebSocketBehavior, new()
	{
		if (path == null)
		{
			throw new ArgumentNullException("path");
		}
		if (path.Length == 0)
		{
			throw new ArgumentException("An empty string.", "path");
		}
		if (path[0] != '/')
		{
			throw new ArgumentException("Not an absolute path.", "path");
		}
		if (path.IndexOfAny(new char[2] { '?', '#' }) > -1)
		{
			throw new ArgumentException("It includes either or both query and fragment components.", "path");
		}
		path = HttpUtility.UrlDecode(path).TrimSlashFromEnd();
		lock (_sync)
		{
			if (_hosts.TryGetValue(path, out var value))
			{
				throw new ArgumentException("Already in use.", "path");
			}
			value = new WebSocketServiceHost<TBehavior>(path, () => new TBehavior(), initializer, _logger);
			if (!_clean)
			{
				value.KeepClean = false;
			}
			if (_waitTime != value.WaitTime)
			{
				value.WaitTime = _waitTime;
			}
			if (_state == ServerState.Start)
			{
				value.Start();
			}
			_hosts.Add(path, value);
		}
	}

	public void Broadcast(byte[] data)
	{
		string text = _state.CheckIfAvailable(ready: false, start: true, shutting: false) ?? WebSocket.CheckSendParameter(data);
		if (text != null)
		{
			_logger.Error(text);
		}
		else if (data.LongLength <= WebSocket.FragmentLength)
		{
			broadcast(Opcode.Binary, data, null);
		}
		else
		{
			broadcast(Opcode.Binary, new MemoryStream(data), null);
		}
	}

	public void Broadcast(string data)
	{
		string text = _state.CheckIfAvailable(ready: false, start: true, shutting: false) ?? WebSocket.CheckSendParameter(data);
		if (text != null)
		{
			_logger.Error(text);
			return;
		}
		byte[] array = data.UTF8Encode();
		if (array.LongLength <= WebSocket.FragmentLength)
		{
			broadcast(Opcode.Text, array, null);
		}
		else
		{
			broadcast(Opcode.Text, new MemoryStream(array), null);
		}
	}

	public void BroadcastAsync(byte[] data, Action completed)
	{
		string text = _state.CheckIfAvailable(ready: false, start: true, shutting: false) ?? WebSocket.CheckSendParameter(data);
		if (text != null)
		{
			_logger.Error(text);
		}
		else if (data.LongLength <= WebSocket.FragmentLength)
		{
			broadcastAsync(Opcode.Binary, data, completed);
		}
		else
		{
			broadcastAsync(Opcode.Binary, new MemoryStream(data), completed);
		}
	}

	public void BroadcastAsync(string data, Action completed)
	{
		string text = _state.CheckIfAvailable(ready: false, start: true, shutting: false) ?? WebSocket.CheckSendParameter(data);
		if (text != null)
		{
			_logger.Error(text);
			return;
		}
		byte[] array = data.UTF8Encode();
		if (array.LongLength <= WebSocket.FragmentLength)
		{
			broadcastAsync(Opcode.Text, array, completed);
		}
		else
		{
			broadcastAsync(Opcode.Text, new MemoryStream(array), completed);
		}
	}

	public void BroadcastAsync(Stream stream, int length, Action completed)
	{
		string text = _state.CheckIfAvailable(ready: false, start: true, shutting: false) ?? WebSocket.CheckSendParameters(stream, length);
		if (text != null)
		{
			_logger.Error(text);
			return;
		}
		stream.ReadBytesAsync(length, delegate(byte[] data)
		{
			int num = data.Length;
			if (num == 0)
			{
				_logger.Error("The data cannot be read from 'stream'.");
			}
			else
			{
				if (num < length)
				{
					_logger.Warn($"The data with 'length' cannot be read from 'stream':\n  expected: {length}\n  actual: {num}");
				}
				if (num <= WebSocket.FragmentLength)
				{
					broadcast(Opcode.Binary, data, completed);
				}
				else
				{
					broadcast(Opcode.Binary, new MemoryStream(data), completed);
				}
			}
		}, delegate(Exception ex)
		{
			_logger.Fatal(ex.ToString());
		});
	}

	public Dictionary<string, Dictionary<string, bool>> Broadping()
	{
		string text = _state.CheckIfAvailable(ready: false, start: true, shutting: false);
		if (text != null)
		{
			_logger.Error(text);
			return null;
		}
		return broadping(WebSocketFrame.EmptyPingBytes, _waitTime);
	}

	public Dictionary<string, Dictionary<string, bool>> Broadping(string message)
	{
		if (message == null || message.Length == 0)
		{
			return Broadping();
		}
		byte[] bytes = null;
		string text = _state.CheckIfAvailable(ready: false, start: true, shutting: false) ?? WebSocket.CheckPingParameter(message, out bytes);
		if (text != null)
		{
			_logger.Error(text);
			return null;
		}
		return broadping(WebSocketFrame.CreatePingFrame(bytes, mask: false).ToArray(), _waitTime);
	}

	public bool RemoveService(string path)
	{
		if (path == null)
		{
			throw new ArgumentNullException("path");
		}
		if (path.Length == 0)
		{
			throw new ArgumentException("An empty string.", "path");
		}
		if (path[0] != '/')
		{
			throw new ArgumentException("Not an absolute path.", "path");
		}
		if (path.IndexOfAny(new char[2] { '?', '#' }) > -1)
		{
			throw new ArgumentException("It includes either or both query and fragment components.", "path");
		}
		path = HttpUtility.UrlDecode(path).TrimSlashFromEnd();
		WebSocketServiceHost value;
		lock (_sync)
		{
			if (!_hosts.TryGetValue(path, out value))
			{
				return false;
			}
			_hosts.Remove(path);
		}
		if (value.State == ServerState.Start)
		{
			value.Stop(1001, string.Empty);
		}
		return true;
	}

	public bool TryGetServiceHost(string path, out WebSocketServiceHost host)
	{
		if (path == null)
		{
			throw new ArgumentNullException("path");
		}
		if (path.Length == 0)
		{
			throw new ArgumentException("An empty string.", "path");
		}
		if (path[0] != '/')
		{
			throw new ArgumentException("Not an absolute path.", "path");
		}
		if (path.IndexOfAny(new char[2] { '?', '#' }) > -1)
		{
			throw new ArgumentException("It includes either or both query and fragment components.", "path");
		}
		return InternalTryGetServiceHost(path, out host);
	}
}
