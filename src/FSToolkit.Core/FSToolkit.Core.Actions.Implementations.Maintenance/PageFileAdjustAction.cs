namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class PageFileAdjustAction : ScriptAction
{
	public override string Id => "maint.pagefile-adjust";

	public override string DisplayName => "Page file — adjust for RAM (restart req'd)";

	public override string Description => "Right-size the page file based on installed RAM. Helps performance. Restart required.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/pagefile-adjust.ps1";
}
