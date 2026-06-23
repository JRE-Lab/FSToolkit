namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class RemoveAutologonAction : ScriptAction
{
	public override string Id => "maint.remove-autologon";

	public override string DisplayName => "Remove autologon settings";

	public override string Description => "Delete Winlogon's DefaultUserName / DefaultPassword / AutoAdminLogon — removes kiosk-style autologon.";

	public override string Category => "Session & Profiles";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/remove-autologon.ps1";
}
