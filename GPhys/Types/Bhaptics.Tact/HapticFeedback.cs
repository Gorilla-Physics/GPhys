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

namespace Bhaptics.Tact;

public class HapticFeedback
{
	public PositionType Position { get; set; }

	public byte[] Values { get; set; }

	public HapticFeedback(PositionType position, byte[] values)
	{
		Position = position;
		Values = values;
	}

	public override string ToString()
	{
		return string.Concat("HapticFeedback {Position=", Position, ", Values=}");
	}
}
