namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class UninstallCitrixAction : ScriptAction
{
	public override string Id => "software.uninstall-citrix";

	public override string DisplayName => "Uninstall Citrix Workspace";

	public override string Description => "Uninstall every trace of Citrix Receiver / Workspace.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/uninstall-citrix.ps1";
}
