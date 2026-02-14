using System.Collections.Generic;

namespace Bhaptics.Tact;

public class SubmitRequest
{
	public string Type { get; set; }

	public string Key { get; set; }

	public Dictionary<string, object> Parameters { get; set; }

	public Frame Frame { get; set; }
}
