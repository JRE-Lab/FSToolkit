namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class PageFileDefaultAction : ScriptAction
{
	public override string Id => "maint.pagefile-default";

	public override string DisplayName => "Page file — reset to default";

	public override string Description => "Set page file configuration back to system-managed default.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/pagefile-default.ps1";
}
