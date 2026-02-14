namespace Bhaptics.Tact;

public class DotModeObjectCollection
{
	public PlaybackType PlaybackType;

	public int StartTime { get; set; }

	public int EndTime { get; set; }

	public DotModeObject[] PointList { get; set; }
}
