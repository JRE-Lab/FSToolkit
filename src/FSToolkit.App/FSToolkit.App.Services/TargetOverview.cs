using System;
using System.Collections.Generic;

namespace FSToolkit.App.Services;

public sealed record TargetOverview(string Target, IDictionary<string, object?>? System, IDictionary<string, object?>? Network, IDictionary<string, object?>? Gpo, IDictionary<string, object?>? Sessions, DateTimeOffset LoadedAt)
{
	public string? SystemLine(string key)
	{
		IDictionary<string, object?>? system = System;
		if (system == null || !system.TryGetValue(key, out object value))
		{
			return null;
		}
		return value?.ToString();
	}

	public string? NetworkLine(string key)
	{
		IDictionary<string, object?>? network = Network;
		if (network == null || !network.TryGetValue(key, out object value))
		{
			return null;
		}
		return value?.ToString();
	}

	public string? GpoLine(string key)
	{
		IDictionary<string, object?>? gpo = Gpo;
		if (gpo == null || !gpo.TryGetValue(key, out object value))
		{
			return null;
		}
		return value?.ToString();
	}

	public string? SessionsLine(string key)
	{
		IDictionary<string, object?>? sessions = Sessions;
		if (sessions == null || !sessions.TryGetValue(key, out object value))
		{
			return null;
		}
		return value?.ToString();
	}
}
