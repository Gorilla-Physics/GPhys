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

public class PathPoint
{
	public float X { get; set; }

	public float Y { get; set; }

	public int Intensity { get; set; }

	public int MotorCount { get; set; }

	public PathPoint(float x, float y, int intensity, int motorCount = 3)
	{
		X = CommonUtils.Clamp(x, 0f, 1f);
		Y = CommonUtils.Clamp(y, 0f, 1f);
		Intensity = CommonUtils.Clamp(intensity, 0, 100);
		MotorCount = CommonUtils.Clamp(motorCount, 0, 3);
	}

	public override string ToString()
	{
		return "PathPoint { X=" + X + ", Y=" + Y + ", MotorCount=" + MotorCount + ", Intensity=" + Intensity + "}";
	}
}
