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

public class EnumParser
{
	private static Dictionary<string, PositionType> _positionMappings;

	private static Dictionary<string, FeedbackMode> _modeMappings;

	private static Dictionary<string, PlaybackType> _playbackMapping;

	private static Dictionary<string, PathMovingPattern> _movingPatternMapping;

	public static PositionType ToPositionType(string str)
	{
		if (_positionMappings == null)
		{
			_positionMappings = new Dictionary<string, PositionType>();
			foreach (PositionType value3 in Enum.GetValues(typeof(PositionType)))
			{
				_positionMappings[value3.ToString()] = value3;
			}
		}
		if (_positionMappings.TryGetValue(str, out var value2))
		{
			return value2;
		}
		return PositionType.All;
	}

	public static FeedbackMode ToMode(string str)
	{
		if (_modeMappings == null)
		{
			_modeMappings = new Dictionary<string, FeedbackMode>();
			foreach (FeedbackMode value3 in Enum.GetValues(typeof(FeedbackMode)))
			{
				_modeMappings[value3.ToString()] = value3;
			}
		}
		if (_modeMappings.TryGetValue(str, out var value2))
		{
			return value2;
		}
		return FeedbackMode.DOT_MODE;
	}

	public static PlaybackType ToPlaybackType(string str)
	{
		if (_playbackMapping == null)
		{
			_playbackMapping = new Dictionary<string, PlaybackType>();
			foreach (PlaybackType value3 in Enum.GetValues(typeof(PlaybackType)))
			{
				_playbackMapping[value3.ToString()] = value3;
			}
		}
		if (_playbackMapping.TryGetValue(str, out var value2))
		{
			return value2;
		}
		return PlaybackType.NONE;
	}

	public static PathMovingPattern ToMovingPattern(string str)
	{
		if (_movingPatternMapping == null)
		{
			_movingPatternMapping = new Dictionary<string, PathMovingPattern>();
			foreach (PathMovingPattern value3 in Enum.GetValues(typeof(PathMovingPattern)))
			{
				_movingPatternMapping[value3.ToString()] = value3;
			}
		}
		if (_movingPatternMapping.TryGetValue(str, out var value2))
		{
			return value2;
		}
		return PathMovingPattern.CONST_SPEED;
	}
}
