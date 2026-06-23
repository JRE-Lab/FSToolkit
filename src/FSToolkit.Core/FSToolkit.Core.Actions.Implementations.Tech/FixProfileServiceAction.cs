namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class FixProfileServiceAction : ScriptAction
{
	public override string Id => "tech.fix-profile-service";

	public override string DisplayName => "Unable to load User Profile Service — FIX";

	public override string Description => "Repair the Default profile to fix the 'User Profile Service failed the sign-in' error. Reboot required after.";

	public override string Category => "Session & Profiles";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/fix-profile-service.ps1";
}
