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

public interface IHapticPlayer : IDisposable
{
	event Action<PlayerResponse> StatusReceived;

	void Enable();

	void Disable();

	bool IsActive(PositionType type);

	bool IsPlaying(string key);

	bool IsPlaying();

	void Register(string key, Project project);

	void Submit(string key, PositionType position, byte[] motorBytes, int durationMillis);

	void Submit(string key, PositionType position, List<DotPoint> points, int durationMillis);

	void Submit(string key, PositionType position, DotPoint point, int durationMillis);

	void Submit(string key, PositionType position, List<PathPoint> points, int durationMillis);

	void Submit(string key, PositionType position, PathPoint point, int durationMillis);

	void SubmitRegistered(string key, ScaleOption option);

	void SubmitRegistered(string key, string altKey, ScaleOption option);

	void SubmitRegisteredVestRotation(string key, RotationOption option);

	void SubmitRegisteredVestRotation(string key, string altKey, RotationOption option);

	void SubmitRegisteredVestRotation(string key, string altKey, RotationOption rOption, ScaleOption sOption);

	void SubmitRegistered(string key);

	void SubmitRegistered(string key, float duration);

	void TurnOff(string key);

	void TurnOff();
}
