namespace Bhaptics.Tact;

public class Track
{
	public HapticEffect[] Effects { get; set; }

	public override string ToString()
	{
		return string.Concat("Track {  Effects=", Effects, "}");
	}
}
