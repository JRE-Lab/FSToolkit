namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class GetMonitorInfoAction : ScriptAction
{
	public override string Id => "diag.monitor-info";

	public override string DisplayName => "Get monitor info";

	public override string Description => "Enumerate attached monitors with vendor, model, and EDID date.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "diagnostic/get-monitor-info.ps1";
}
