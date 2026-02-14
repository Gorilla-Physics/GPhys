using System.Collections.Generic;

namespace Bhaptics.Tact;

public class HapticEffect
{
	public int StartTime { get; set; }

	public int OffsetTime { get; set; }

	public Dictionary<string, HapticEffectMode> Modes { get; set; }

	public override string ToString()
	{
		return string.Concat("HapticEffect { StartTime=", StartTime, ", OffsetTime=", OffsetTime, ", Modes=", Modes, "}");
	}
}
