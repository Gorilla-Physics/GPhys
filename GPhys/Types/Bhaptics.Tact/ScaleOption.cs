namespace Bhaptics.Tact;

public class ScaleOption
{
	public float Intensity { get; set; }

	public float Duration { get; set; }

	public ScaleOption(float intensity, float duration)
	{
		Intensity = intensity;
		Duration = duration;
	}
}
