namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class OneDriveSyncFixAction : ScriptAction
{
	public override string Id => "software.onedrive-sync-fix";

	public override string DisplayName => "OneDrive sync fix";

	public override string Description => "Reset the OneDrive sync client and clear cached state.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/onedrive-sync-fix.ps1";
}
