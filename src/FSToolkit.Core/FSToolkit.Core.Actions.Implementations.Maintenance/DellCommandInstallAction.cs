namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class DellCommandInstallAction : ScriptAction
{
	public override string Id => "maint.dell-command-install";

	public override string DisplayName => "DELL Command Update — install";

	public override string Description => "Install Dell Command | Update so driver scans can be triggered.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/dell-command-install.ps1";
}
