namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class UninstallTeamsAction : ScriptAction
{
	public override string Id => "software.uninstall-teams";

	public override string DisplayName => "Uninstall Microsoft Teams";

	public override string Description => "Uninstall MS Teams (classic + new) and remove residual user-profile state.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/uninstall-teams.ps1";
}
