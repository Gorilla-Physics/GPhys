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

namespace Bhaptics.Tact;

public class HapticPlayer : IHapticPlayer, IDisposable
{
	private readonly WebSocketSender _sender;

	private readonly List<string> _activeKeys = new List<string>();

	private readonly List<PositionType> _activePosition = new List<PositionType>();

	public event Action<PlayerResponse> StatusReceived;

	public HapticPlayer(Action<bool> connectionChanged, bool tryReconnect = true)
	{
		HapticPlayer hapticPlayer = this;
		_sender = new WebSocketSender();
		_sender.StatusReceived += delegate(PlayerResponse feedback)
		{
			hapticPlayer.StatusReceived?.Invoke(feedback);
			lock (hapticPlayer._activeKeys)
			{
				hapticPlayer._activeKeys.Clear();
				hapticPlayer._activeKeys.AddRange(feedback.ActiveKeys);
			}
			lock (hapticPlayer._activePosition)
			{
				hapticPlayer._activePosition.Clear();
				hapticPlayer._activePosition.AddRange(feedback.ConnectedPositions);
			}
		};
		_sender.ConnectionChanged += delegate(bool isConn)
		{
			connectionChanged?.Invoke(isConn);
		};
		_sender.Initialize(tryReconnect);
	}

	public HapticPlayer(bool tryReconnect = true)
		: this(null, tryReconnect)
	{
	}

	public void Dispose()
	{
		_sender.TurnOff();
		_sender.Dispose();
	}

	public void Enable()
	{
		_sender.Enable();
	}

	public void Disable()
	{
		_sender.Disable();
	}

	public bool IsActive(PositionType type)
	{
		lock (_activePosition)
		{
			return _activePosition.Contains(type);
		}
	}

	public bool IsPlaying(string key)
	{
		lock (_activeKeys)
		{
			return _activeKeys.Contains(key);
		}
	}

	public bool IsPlaying()
	{
		return _activeKeys.Count > 0;
	}

	public void Register(string key, Project project)
	{
		_sender.Register(key, project);
	}

	public void Submit(string key, PositionType position, byte[] motorBytes, int durationMillis)
	{
		List<DotPoint> list = new List<DotPoint>();
		for (int i = 0; i < motorBytes.Length; i++)
		{
			if (motorBytes[i] > 0)
			{
				list.Add(new DotPoint(i, motorBytes[i]));
			}
		}
		Submit(key, position, list, durationMillis);
	}

	public void Submit(string key, PositionType position, List<DotPoint> points, int durationMillis)
	{
		Frame frame = new Frame();
		frame.DurationMillis = durationMillis;
		frame.Position = position;
		frame.DotPoints = points;
		frame.PathPoints = new List<PathPoint>();
		_sender.Submit(key, frame);
	}

	public void Submit(string key, PositionType position, DotPoint point, int durationMillis)
	{
		Submit(key, position, new List<DotPoint> { point }, durationMillis);
	}

	public void Submit(string key, PositionType position, List<PathPoint> points, int durationMillis)
	{
		Frame frame = new Frame();
		frame.DurationMillis = durationMillis;
		frame.Position = position;
		frame.DotPoints = new List<DotPoint>();
		frame.PathPoints = points;
		_sender.Submit(key, frame);
	}

	public void Submit(string key, PositionType position, PathPoint point, int durationMillis)
	{
		Submit(key, position, new List<PathPoint> { point }, durationMillis);
	}

	public void SubmitRegistered(string key, ScaleOption option)
	{
		SubmitRegistered(key, key, option);
	}

	public void SubmitRegistered(string key, string altKey, ScaleOption option)
	{
		if (option != null && !(option.Duration < 0.01f) && !(option.Duration > 100f) && !(option.Intensity < 0.01f) && !(option.Intensity > 100f))
		{
			_sender.SubmitRegistered(key, altKey, option);
		}
	}

	public void SubmitRegisteredVestRotation(string key, string altKey, RotationOption option)
	{
		SubmitRegisteredVestRotation(key, altKey, option, new ScaleOption(1f, 1f));
	}

	public void SubmitRegisteredVestRotation(string key, RotationOption option)
	{
		SubmitRegisteredVestRotation(key, key, option);
	}

	public void SubmitRegisteredVestRotation(string key, string altKey, RotationOption option, ScaleOption sOption)
	{
		_sender.SubmitRegistered(key, altKey, option, sOption);
	}

	public void SubmitRegistered(string key)
	{
		_sender.SubmitRegistered(key);
	}

	public void SubmitRegistered(string key, float ratio)
	{
		if (!(ratio < 0f) && !(ratio > 1f))
		{
			_sender.SubmitRegistered(key, ratio);
		}
	}

	public void TurnOff(string key)
	{
		_sender.TurnOff(key);
	}

	public void TurnOff()
	{
		_sender.TurnOff();
	}
}
