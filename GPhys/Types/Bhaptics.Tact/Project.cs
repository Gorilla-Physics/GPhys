namespace Bhaptics.Tact;

public class Project
{
	public Track[] Tracks { get; set; }

	public Layout Layout { get; set; }

	public override string ToString()
	{
		return string.Concat("Project { Tracks=", Tracks, ", Layout=", Layout, "}");
	}
}
