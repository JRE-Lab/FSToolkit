namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class GoogleChromeRemovalAction : ScriptAction
{
	public override string Id => "maint.chrome-removal";

	public override string DisplayName => "Google Chrome — uninstall + cleanup";

	public override string Description => "Uninstall Chrome for all users and remove residual profile folders.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/chrome-removal.ps1";
}
