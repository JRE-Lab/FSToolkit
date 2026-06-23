using System.Collections.Generic;

namespace FSToolkit.App.Services;

public sealed record ParseResult(IReadOnlyList<string> Valid, IReadOnlyList<string> Invalid)
{
	public bool IsEmpty
	{
		get
		{
			if (Valid.Count == 0)
			{
				return Invalid.Count == 0;
			}
			return false;
		}
	}

	public bool HasInvalid => Invalid.Count > 0;
}
