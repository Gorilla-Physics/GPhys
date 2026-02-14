using System;

namespace Bhaptics.Tact;

public class HapticException : Exception
{
	public HapticException()
	{
	}

	public HapticException(string message)
		: base(message)
	{
	}

	public HapticException(string message, Exception exception)
		: base(message, exception)
	{
	}
}
