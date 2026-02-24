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
using System.Collections.Generic;
using System.Timers;
using Bhaptics.fastJSON;
using CustomWebSocketSharp;

namespace Bhaptics.Tact;

public class WebSocketSender : ISender
{
	private WebSocket _webSocket;

	private Timer _timer;

	private readonly JSONParameters DEFAULT_PARAM = new JSONParameters
	{
		EnableAnonymousTypes = true,
		UsingGlobalTypes = false,
		UseValuesOfEnums = false,
		SerializeToLowerCaseNames = false,
		UseExtensions = true
	};

	private bool _websocketConnected;

	private readonly string WebsocketUrl = "ws://127.0.0.1:15881/v2/feedbacks";

	private int _retryCount;

	private const int MaxRetryCount = 5;

	private readonly List<RegisterRequest> _registered;

	private bool _enable;

	private PlayerRequest _activeRequest;

	public event Action<PlayerResponse> StatusReceived;

	public event Action<bool> ConnectionChanged;

	public event Action<string> LogReceived;

	private void TimerOnElapsed(object o, ElapsedEventArgs args)
	{
		if (!_websocketConnected && _enable)
		{
			Console.Write("RetryConnect()\n");
			_retryCount++;
			_webSocket.Connect();
			if (_retryCount >= 5)
			{
				_timer.Stop();
			}
		}
	}

	private void MessageReceived(object o, MessageEventArgs args)
	{
		if (_enable)
		{
			PlayerResponse obj = JSON.ToObject<PlayerResponse>(args.Data);
			this.StatusReceived?.Invoke(obj);
		}
	}

	public WebSocketSender()
	{
		_registered = new List<RegisterRequest>();
	}

	public void Initialize(bool tryReconnect)
	{
		if (_webSocket != null)
		{
			Console.Write("Initialized\n");
			return;
		}
		if (tryReconnect)
		{
			_timer = new Timer(3000.0);
			_timer.Elapsed += TimerOnElapsed;
			_timer.Start();
		}
		_webSocket = new WebSocket(WebsocketUrl);
		_webSocket.OnMessage += MessageReceived;
		_webSocket.OnOpen += OnConnected;
		_webSocket.OnError += delegate(object sender, ErrorEventArgs args)
		{
			Console.Write($"OnError {args.Message}\n");
		};
		_webSocket.OnClose += delegate
		{
			Console.Write("Closed.\n");
			_websocketConnected = false;
			this.ConnectionChanged?.Invoke(_websocketConnected);
		};
		_webSocket.Connect();
		_enable = true;
	}

	public void Enable()
	{
		_enable = true;
		_timer.Start();
	}

	public void Disable()
	{
		_enable = false;
		_timer.Stop();
	}

	public void Dispose()
	{
		try
		{
			_webSocket.CloseAsync();
		}
		catch (Exception value)
		{
			Console.WriteLine(value);
		}
	}

	private PlayerRequest GetActiveRequest()
	{
		if (_activeRequest == null)
		{
			_activeRequest = PlayerRequest.Create();
		}
		return _activeRequest;
	}

	private void OnConnected(object o, EventArgs args)
	{
		_websocketConnected = true;
		AddRegister(_registered);
		this.ConnectionChanged?.Invoke(_websocketConnected);
	}

	public void TurnOff(string key)
	{
		if (_enable)
		{
			SubmitRequest submitRequest = new SubmitRequest
			{
				Key = key,
				Type = "turnOff"
			};
			AddSubmit(submitRequest);
		}
	}

	public void TurnOff()
	{
		if (_enable)
		{
			SubmitRequest submitRequest = new SubmitRequest
			{
				Type = "turnOffAll"
			};
			AddSubmit(submitRequest);
		}
	}

	public void Register(string key, Project project)
	{
		RegisterRequest registerRequest = new RegisterRequest
		{
			Key = key,
			Project = project
		};
		_registered.Add(registerRequest);
		AddRegister(registerRequest);
	}

	public void SubmitRegistered(string key)
	{
		if (_enable)
		{
			SubmitRequest submitRequest = new SubmitRequest
			{
				Key = key,
				Type = "key"
			};
			AddSubmit(submitRequest);
		}
	}

	public void SubmitRegistered(string key, float ratio)
	{
		SubmitRequest submitRequest = new SubmitRequest
		{
			Key = key,
			Type = "key",
			Parameters = new Dictionary<string, object> { { "ratio", ratio } }
		};
		AddSubmit(submitRequest);
	}

	public void SubmitRegistered(string key, string altKey, ScaleOption option)
	{
		SubmitRequest submitRequest = new SubmitRequest
		{
			Key = key,
			Type = "key",
			Parameters = new Dictionary<string, object>
			{
				{ "scaleOption", option },
				{ "altKey", altKey }
			}
		};
		AddSubmit(submitRequest);
	}

	public void SubmitRegistered(string key, string altKey, RotationOption option, ScaleOption sOption)
	{
		SubmitRequest submitRequest = new SubmitRequest
		{
			Key = key,
			Type = "key",
			Parameters = new Dictionary<string, object>
			{
				{ "rotationOption", option },
				{ "scaleOption", sOption },
				{ "altKey", altKey }
			}
		};
		AddSubmit(submitRequest);
	}

	public void Submit(string key, Frame req)
	{
		if (_enable)
		{
			SubmitRequest submitRequest = new SubmitRequest
			{
				Frame = req,
				Key = key,
				Type = "frame"
			};
			AddSubmit(submitRequest);
		}
	}

	private void AddSubmit(SubmitRequest submitRequest)
	{
		PlayerRequest activeRequest = GetActiveRequest();
		if (activeRequest != null)
		{
			activeRequest.Submit.Add(submitRequest);
			Send();
		}
	}

	private void AddRegister(RegisterRequest req)
	{
		AddRegister(new List<RegisterRequest> { req });
	}

	private void AddRegister(List<RegisterRequest> req)
	{
		PlayerRequest activeRequest = GetActiveRequest();
		if (activeRequest != null)
		{
			activeRequest.Register.AddRange(req);
			Send();
		}
	}

	private void Send()
	{
		try
		{
			if (!_websocketConnected)
			{
				Console.Write("not connected.\n");
				return;
			}
			string data = JSON.ToJSON(GetActiveRequest(), DEFAULT_PARAM);
			_webSocket.SendAsync(data, delegate
			{
				_activeRequest = null;
			});
		}
		catch (Exception ex)
		{
			Console.Write($"{ex.Message} {ex}\n");
		}
	}
}
