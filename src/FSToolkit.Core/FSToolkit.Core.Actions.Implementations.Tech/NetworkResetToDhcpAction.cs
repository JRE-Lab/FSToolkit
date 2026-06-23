namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class NetworkResetToDhcpAction : ScriptAction
{
	public override string Id => "tech.network-reset-dhcp";

	public override string DisplayName => "Network — reset all to DHCP";

	public override string Description => "Clear static IP config on every enabled adapter and fall back to DHCP.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/network-reset-dhcp.ps1";
}
