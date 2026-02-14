using System.Collections.Generic;

namespace Bhaptics.Tact;

public class PlayerResponse
{
	public List<string> RegisteredKeys { get; set; }

	public List<string> ActiveKeys { get; set; }

	public int ConnectedDeviceCount { get; set; }

	public List<PositionType> ConnectedPositions { get; set; }

	public Dictionary<string, int[]> Status { get; set; }
}
