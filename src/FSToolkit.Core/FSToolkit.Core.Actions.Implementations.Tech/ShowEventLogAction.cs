namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class ShowEventLogAction : ScriptAction
{
	public override string Id => "tech.show-eventlog";

	public override string DisplayName => "Show event log";

	public override string Description => "List the target's recent Critical/Error events from the System and Application logs (default last 24h, up to MaxEvents rows) in the results table.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "tech/show-eventlog.ps1";
}
