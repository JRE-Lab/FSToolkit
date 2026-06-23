namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class AutoLogonCredsCleanupAction : ScriptAction
{
	public override string Id => "maint.autologon-creds-cleanup";

	public override string DisplayName => "AutoLogon user creds cleanup";

	public override string Description => "Clears cached credentials that prevent O365 accounts from signing out cleanly.";

	public override string Category => "Session & Profiles";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/autologon-creds-cleanup.ps1";
}
