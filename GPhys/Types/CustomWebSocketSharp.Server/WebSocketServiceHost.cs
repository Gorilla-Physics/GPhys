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
using CustomWebSocketSharp.Net.WebSockets;

namespace CustomWebSocketSharp.Server;

public abstract class WebSocketServiceHost
{
	private Logger _log;

	private string _path;

	private WebSocketSessionManager _sessions;

	internal ServerState State => _sessions.State;

	protected Logger Log => _log;

	public bool KeepClean
	{
		get
		{
			return _sessions.KeepClean;
		}
		set
		{
			if (!canSet(out var message))
			{
				_log.Warn(message);
			}
			else
			{
				_sessions.KeepClean = value;
			}
		}
	}

	public string Path => _path;

	public WebSocketSessionManager Sessions => _sessions;

	public abstract Type BehaviorType { get; }

	public TimeSpan WaitTime
	{
		get
		{
			return _sessions.WaitTime;
		}
		set
		{
			if (!value.CheckWaitTime(out var message))
			{
				throw new ArgumentException(message, "value");
			}
			if (!canSet(out message))
			{
				_log.Warn(message);
			}
			else
			{
				_sessions.WaitTime = value;
			}
		}
	}

	protected WebSocketServiceHost(string path, Logger log)
	{
		_path = path;
		_log = log;
		_sessions = new WebSocketSessionManager(log);
	}

	private bool canSet(out string message)
	{
		message = null;
		switch (_sessions.State)
		{
		case ServerState.Start:
			message = "The service has already started.";
			return false;
		case ServerState.ShuttingDown:
			message = "The service is shutting down.";
			return false;
		default:
			return true;
		}
	}

	internal void Start()
	{
		_sessions.Start();
	}

	internal void StartSession(WebSocketContext context)
	{
		CreateSession().Start(context, _sessions);
	}

	internal void Stop(ushort code, string reason)
	{
		_sessions.Stop(code, reason);
	}

	protected abstract WebSocketBehavior CreateSession();
}
internal class WebSocketServiceHost<TBehavior> : WebSocketServiceHost where TBehavior : WebSocketBehavior
{
	private Func<TBehavior> _creator;

	public override Type BehaviorType => typeof(TBehavior);

	internal WebSocketServiceHost(string path, Func<TBehavior> creator, Logger log)
		: this(path, creator, (Action<TBehavior>)null, log)
	{
	}

	internal WebSocketServiceHost(string path, Func<TBehavior> creator, Action<TBehavior> initializer, Logger log)
		: base(path, log)
	{
		_creator = createCreator(creator, initializer);
	}

	private Func<TBehavior> createCreator(Func<TBehavior> creator, Action<TBehavior> initializer)
	{
		if (initializer == null)
		{
			return creator;
		}
		return delegate
		{
			TBehavior val = creator();
			initializer(val);
			return val;
		};
	}

	protected override WebSocketBehavior CreateSession()
	{
		return _creator();
	}
}
