namespace Bhaptics.Tact;

public class PathModeObjectCollection
{
	public PlaybackType PlaybackType;

	public PathMovingPattern MovingPattern = PathMovingPattern.CONST_TDM;

	public PathModeObject[] PointList { get; set; }
}
