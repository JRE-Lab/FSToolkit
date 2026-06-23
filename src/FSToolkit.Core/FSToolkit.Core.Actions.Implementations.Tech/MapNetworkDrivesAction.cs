namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class MapNetworkDrivesAction : ScriptAction
{
	public override string Id => "tech.map-network-drives";

	public override string DisplayName => "Map network drives (create desktop shortcut)";

	public override string Description => "Creates a MapNetworkDrives.lnk on the target's desktop that remaps the user's standard drives.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/map-network-drives.ps1";
}
