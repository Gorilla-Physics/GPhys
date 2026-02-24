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
using Bhaptics.fastJSON;

namespace Bhaptics.Tact;

public class CommonUtils
{
	public static string TypeRight = "Right";

	public static string TypeLeft = "Left";

	public static string TypeVest = "Vest";

	public static string TypeTactosy = "Tactosy";

	public static long GetCurrentMillis()
	{
		return DateTime.Now.Ticks / 10000;
	}

	public static T Clamp<T>(T aValue, T aMin, T aMax) where T : IComparable<T>
	{
		T result = aValue;
		if (aValue.CompareTo(aMax) > 0)
		{
			result = aMax;
		}
		else if (aValue.CompareTo(aMin) < 0)
		{
			result = aMin;
		}
		return result;
	}

	public static HapticFeedbackFile ConvertJsonStringToTactosyFile(string json)
	{
		return Parse(json);
	}

	private static HapticFeedbackFile Parse(string json)
	{
		return JSON.ToObject<HapticFeedbackFile>(json);
	}

	public static Project ReflectLeftRight(string projectStr)
	{
		Project project = ConvertJsonStringToTactosyFile(projectStr).Project;
		Track[] tracks = project.Tracks;
		for (int i = 0; i < tracks.Length; i++)
		{
			HapticEffect[] effects = tracks[i].Effects;
			foreach (HapticEffect hapticEffect in effects)
			{
				HapticEffectMode value = null;
				HapticEffectMode value2 = null;
				if (hapticEffect.Modes.ContainsKey(TypeRight))
				{
					value = hapticEffect.Modes[TypeRight];
				}
				if (hapticEffect.Modes.ContainsKey(TypeLeft))
				{
					value2 = hapticEffect.Modes[TypeLeft];
				}
				hapticEffect.Modes[TypeLeft] = value;
				hapticEffect.Modes[TypeRight] = value2;
			}
		}
		return project;
	}
}
