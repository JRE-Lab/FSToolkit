namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class RepairWmiAction : ScriptAction
{
	public override string Id => "tech.repair-wmi";

	public override string DisplayName => "Repair WMI";

	public override string Description => "Rebuild the WMI repository. Run this before reinstalling the SCCM client if WMI is broken.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/repair-wmi.ps1";
}
