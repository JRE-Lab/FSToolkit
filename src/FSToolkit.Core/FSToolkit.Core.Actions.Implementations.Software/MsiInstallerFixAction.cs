namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class MsiInstallerFixAction : ScriptAction
{
	public override string Id => "software.msi-installer-fix";

	public override string DisplayName => "MS Windows Installer fix (restart req'd)";

	public override string Description => "Re-register the Windows Installer service. Fixes install / remove / repair failures. Restart required.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/msi-installer-fix.ps1";
}
