namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class SnmpInstallAction : ScriptAction
{
	public override string Id => "software.snmp-install";

	public override string DisplayName => "SNMP install";

	public override string Description => "Install the SNMP optional feature for managing SNMP-aware network devices.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/snmp-install.ps1";
}
