namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class AdvancedDiskCleanupAction : ScriptAction
{
	public override string Id => "maint.disk-cleanup-advanced";

	public override string DisplayName => "Advanced disk cleanup";

	public override string Description => "Run cleanmgr with every cleanup preset + clear common temp + WinSxS component cleanup.";

	public override string Category => "Files & Storage";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/disk-cleanup-advanced.ps1";
}
