namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class WfcRestartAction : ScriptAction
{
	public override string Id => "tech.wfc-restart";

	public override string DisplayName => "WFC restart";

	public override string Description => "Kill RA1000 + WFC processes and relaunch Big RED E. Fixes frozen WFC client sessions.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/wfc-restart.ps1";
}
