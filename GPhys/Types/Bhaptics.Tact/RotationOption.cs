namespace Bhaptics.Tact;

public class RotationOption
{
	public float OffsetAngleX { get; set; }

	public float OffsetY { get; set; }

	public RotationOption(float offsetAngleX, float offsetY)
	{
		OffsetAngleX = offsetAngleX;
		OffsetY = offsetY;
	}
}
