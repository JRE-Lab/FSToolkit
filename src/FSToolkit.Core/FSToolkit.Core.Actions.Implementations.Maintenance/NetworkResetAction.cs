namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class NetworkResetAction : ScriptAction
{
	public override string Id => "maint.network-reset";

	public override string DisplayName => "Network — reset (restart req'd)";

	public override string Description => "netsh int ip reset + winsock reset + flush DNS. Fixes most 'no internet' issues. Restart required.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/network-reset.ps1";
}
