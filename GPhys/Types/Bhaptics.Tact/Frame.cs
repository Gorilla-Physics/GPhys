using System.Collections.Generic;

namespace Bhaptics.Tact;

public class Frame
{
	public int DurationMillis { get; set; }

	public PositionType Position { get; set; }

	public List<PathPoint> PathPoints { get; set; }

	public List<DotPoint> DotPoints { get; set; }
}
