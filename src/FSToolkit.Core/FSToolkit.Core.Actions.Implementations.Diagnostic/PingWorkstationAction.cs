using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class PingWorkstationAction : ScriptAction
{
	public override string Id => "diag.ping";

	public override string DisplayName => "Ping workstation";

	public override string Description => "Test network reachability and return round-trip latency.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "diagnostic/ping-workstation.ps1";

	protected override string BuildSummary(IReadOnlyList<object> results)
	{
		if (results.Count == 0)
		{
			return "No response";
		}
		dynamic val = results[0];
		try
		{
			return (val.Online) ? $"Online · {(object?)val.LatencyMs}ms" : "Offline";
		}
		catch
		{
			return "Completed";
		}
	}
}
