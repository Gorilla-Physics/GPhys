namespace Bhaptics.Tact;

public class HapticFeedback
{
	public PositionType Position { get; set; }

	public byte[] Values { get; set; }

	public HapticFeedback(PositionType position, byte[] values)
	{
		Position = position;
		Values = values;
	}

	public override string ToString()
	{
		return string.Concat("HapticFeedback {Position=", Position, ", Values=}");
	}
}
