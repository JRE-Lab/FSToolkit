namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class GetNetworkInfoAction : ScriptAction
{
	public override string Id => "diag.network-info";

	public override string DisplayName => "Get network info";

	public override string Description => "IPv4, MAC, gateway, DNS, DHCP state for all active adapters.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "diagnostic/get-network-info.ps1";
}
