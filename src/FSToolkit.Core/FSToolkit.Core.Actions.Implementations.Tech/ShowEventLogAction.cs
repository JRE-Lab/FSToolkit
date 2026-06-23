namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class ShowEventLogAction : ScriptAction
{
	public override string Id => "tech.show-eventlog";

	public override string DisplayName => "Show event log";

	public override string Description => "Open eventvwr.msc connected to the target for live event inspection.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "tech/show-eventlog.ps1";
}
