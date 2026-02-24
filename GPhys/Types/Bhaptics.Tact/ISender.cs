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

namespace Bhaptics.Tact;

public interface ISender
{
	event Action<PlayerResponse> StatusReceived;

	event Action<bool> ConnectionChanged;

	event Action<string> LogReceived;

	void TurnOff(string key);

	void TurnOff();

	void Register(string key, Project project);

	void SubmitRegistered(string key);

	void SubmitRegistered(string key, float ratio);

	void SubmitRegistered(string key, string altKey, ScaleOption option);

	void SubmitRegistered(string key, string altKey, RotationOption option, ScaleOption sOption);

	void Submit(string key, Frame req);

	void Dispose();

	void Enable();

	void Disable();
}
