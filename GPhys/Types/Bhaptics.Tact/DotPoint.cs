namespace Bhaptics.Tact;

public class DotPoint
{
	public int Index { get; set; }

	public int Intensity { get; set; }

	public DotPoint(int index, int intensity)
	{
		if (index < 0)
		{
			throw new HapticException("Invalid argument index : " + index);
		}
		Intensity = CommonUtils.Clamp(intensity, 0, 100);
		Index = index;
	}

	public override string ToString()
	{
		return "DotPoint { Index=" + Index + ", Intensity=" + Intensity + "}";
	}
}
