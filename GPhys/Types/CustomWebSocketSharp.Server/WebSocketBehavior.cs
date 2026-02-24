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
using System.IO;
using CustomWebSocketSharp.Net;
using CustomWebSocketSharp.Net.WebSockets;

namespace CustomWebSocketSharp.Server;

public abstract class WebSocketBehavior : IWebSocketSession
{
	private WebSocketContext _context;

	private Func<CookieCollection, CookieCollection, bool> _cookiesValidator;

	private bool _emitOnPing;

	private string _id;

	private bool _ignoreExtensions;

	private Func<string, bool> _originValidator;

	private string _protocol;

	private WebSocketSessionManager _sessions;

	private DateTime _startTime;

	private WebSocket _websocket;

	protected Logger Log
	{
		get
		{
			if (_websocket == null)
			{
				return null;
			}
			return _websocket.Log;
		}
	}

	protected WebSocketSessionManager Sessions => _sessions;

	public WebSocketContext Context => _context;

	public Func<CookieCollection, CookieCollection, bool> CookiesValidator
	{
		get
		{
			return _cookiesValidator;
		}
		set
		{
			_cookiesValidator = value;
		}
	}

	public bool EmitOnPing
	{
		get
		{
			if (_websocket == null)
			{
				return _emitOnPing;
			}
			return _websocket.EmitOnPing;
		}
		set
		{
			if (_websocket != null)
			{
				_websocket.EmitOnPing = value;
			}
			else
			{
				_emitOnPing = value;
			}
		}
	}

	public string ID => _id;

	public bool IgnoreExtensions
	{
		get
		{
			return _ignoreExtensions;
		}
		set
		{
			_ignoreExtensions = value;
		}
	}

	public Func<string, bool> OriginValidator
	{
		get
		{
			return _originValidator;
		}
		set
		{
			_originValidator = value;
		}
	}

	public string Protocol
	{
		get
		{
			string protocol;
			if (_websocket == null)
			{
				protocol = _protocol;
				if (protocol == null)
				{
					return string.Empty;
				}
			}
			else
			{
				protocol = _websocket.Protocol;
			}
			return protocol;
		}
		set
		{
			if (State == WebSocketState.Connecting && (value == null || (value.Length != 0 && value.IsToken())))
			{
				_protocol = value;
			}
		}
	}

	public DateTime StartTime => _startTime;

	public WebSocketState State
	{
		get
		{
			if (_websocket == null)
			{
				return WebSocketState.Connecting;
			}
			return _websocket.ReadyState;
		}
	}

	protected WebSocketBehavior()
	{
		_startTime = DateTime.MaxValue;
	}

	private string checkHandshakeRequest(WebSocketContext context)
	{
		if (_originValidator == null || _originValidator(context.Origin))
		{
			if (_cookiesValidator == null || _cookiesValidator(context.CookieCollection, context.WebSocket.CookieCollection))
			{
				return null;
			}
			return "Includes no cookie, or an invalid cookie exists.";
		}
		return "Includes no Origin header, or it has an invalid value.";
	}

	private void onClose(object sender, CloseEventArgs e)
	{
		if (_id != null)
		{
			_sessions.Remove(_id);
			OnClose(e);
		}
	}

	private void onError(object sender, ErrorEventArgs e)
	{
		OnError(e);
	}

	private void onMessage(object sender, MessageEventArgs e)
	{
		OnMessage(e);
	}

	private void onOpen(object sender, EventArgs e)
	{
		_id = _sessions.Add(this);
		if (_id == null)
		{
			_websocket.Close(CloseStatusCode.Away);
			return;
		}
		_startTime = DateTime.Now;
		OnOpen();
	}

	internal void Start(WebSocketContext context, WebSocketSessionManager sessions)
	{
		if (_websocket != null)
		{
			_websocket.Log.Error("A session instance cannot be reused.");
			context.WebSocket.Close(HttpStatusCode.ServiceUnavailable);
			return;
		}
		_context = context;
		_sessions = sessions;
		_websocket = context.WebSocket;
		_websocket.CustomHandshakeRequestChecker = checkHandshakeRequest;
		_websocket.EmitOnPing = _emitOnPing;
		_websocket.IgnoreExtensions = _ignoreExtensions;
		_websocket.Protocol = _protocol;
		TimeSpan waitTime = sessions.WaitTime;
		if (waitTime != _websocket.WaitTime)
		{
			_websocket.WaitTime = waitTime;
		}
		_websocket.OnOpen += onOpen;
		_websocket.OnMessage += onMessage;
		_websocket.OnError += onError;
		_websocket.OnClose += onClose;
		_websocket.InternalAccept();
	}

	protected void Error(string message, Exception exception)
	{
		if (message != null && message.Length > 0)
		{
			OnError(new ErrorEventArgs(message, exception));
		}
	}

	protected virtual void OnClose(CloseEventArgs e)
	{
	}

	protected virtual void OnError(ErrorEventArgs e)
	{
	}

	protected virtual void OnMessage(MessageEventArgs e)
	{
	}

	protected virtual void OnOpen()
	{
	}

	protected void Send(byte[] data)
	{
		if (_websocket != null)
		{
			_websocket.Send(data);
		}
	}

	protected void Send(FileInfo file)
	{
		if (_websocket != null)
		{
			_websocket.Send(file);
		}
	}

	protected void Send(string data)
	{
		if (_websocket != null)
		{
			_websocket.Send(data);
		}
	}

	protected void SendAsync(byte[] data, Action<bool> completed)
	{
		if (_websocket != null)
		{
			_websocket.SendAsync(data, completed);
		}
	}

	protected void SendAsync(FileInfo file, Action<bool> completed)
	{
		if (_websocket != null)
		{
			_websocket.SendAsync(file, completed);
		}
	}

	protected void SendAsync(string data, Action<bool> completed)
	{
		if (_websocket != null)
		{
			_websocket.SendAsync(data, completed);
		}
	}

	protected void SendAsync(Stream stream, int length, Action<bool> completed)
	{
		if (_websocket != null)
		{
			_websocket.SendAsync(stream, length, completed);
		}
	}
}
