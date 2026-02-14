using System.Collections.Generic;

namespace Bhaptics.Tact;

public class Layout
{
	public string Type { get; set; }

	public Dictionary<string, LayoutObject[]> Layouts { get; set; }
}
