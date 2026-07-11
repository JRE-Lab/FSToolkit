namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class StartTaskManagerAction : ScriptAction
{
	public override string Id => "tech.start-taskmgr";

	public override string DisplayName => "Start Task Manager (remote)";

	public override string Description => "Launches taskmgr in the target's interactive session using a one-shot scheduled task (registered with an INTERACTIVE principal, started, then removed).";

	public override string Category => "System & Network";

	protected override string ScriptRelativePath => "tech/start-taskmgr.ps1";
}
