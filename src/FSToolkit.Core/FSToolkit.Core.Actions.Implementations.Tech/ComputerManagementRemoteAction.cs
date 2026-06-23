namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class ComputerManagementRemoteAction : ScriptAction
{
	public override string Id => "tech.computer-management-remote";

	public override string DisplayName => "Computer management (remote)";

	public override string Description => "Open compmgmt.msc pointed at the target computer — users, groups, event viewer, services.";

	public override string Category => "System & Network";

	public override bool RequiresTarget => true;

	protected override string ScriptRelativePath => "tech/computer-management-remote.ps1";
}
