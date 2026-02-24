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

public class DotPoint
{
	public int Index { get; set; }

	public int Intensity { get; set; }

	public DotPoint(int index, int intensity)
	{
		if (index < 0)
		{
			throw new HapticException("Invalid argument index : " + index);
		}
		Intensity = CommonUtils.Clamp(intensity, 0, 100);
		Index = index;
	}

	public override string ToString()
	{
		return "DotPoint { Index=" + Index + ", Intensity=" + Intensity + "}";
	}
}
