namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class GetSystemInfoAction : ScriptAction
{
	public override string Id => "diag.system-info";

	public override string DisplayName => "Get system info";

	public override string Description => "Hardware model, OS version, RAM, serial, BitLocker status.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "diagnostic/get-system-info.ps1";
}
