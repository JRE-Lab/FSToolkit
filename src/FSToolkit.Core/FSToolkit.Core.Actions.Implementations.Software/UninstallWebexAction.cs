namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class UninstallWebexAction : ScriptAction
{
	public override string Id => "software.uninstall-webex";

	public override string DisplayName => "Uninstall Webex";

	public override string Description => "Uninstall every trace of Cisco Webex.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/uninstall-webex.ps1";
}
