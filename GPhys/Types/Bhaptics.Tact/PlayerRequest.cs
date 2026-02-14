using System.Collections.Generic;

namespace Bhaptics.Tact;

public class PlayerRequest
{
	public List<RegisterRequest> Register;

	public List<SubmitRequest> Submit;

	public static PlayerRequest Create()
	{
		return new PlayerRequest
		{
			Register = new List<RegisterRequest>(),
			Submit = new List<SubmitRequest>()
		};
	}
}
