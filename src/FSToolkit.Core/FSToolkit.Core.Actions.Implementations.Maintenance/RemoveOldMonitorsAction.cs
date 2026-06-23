namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class RemoveOldMonitorsAction : ScriptAction
{
	public override string Id => "maint.remove-old-monitors";

	public override string DisplayName => "Remove old monitors from registry";

	public override string Description => "Clean stale monitor entries in DISPLAY registry keys so Windows re-detects cleanly.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/remove-old-monitors.ps1";
}
