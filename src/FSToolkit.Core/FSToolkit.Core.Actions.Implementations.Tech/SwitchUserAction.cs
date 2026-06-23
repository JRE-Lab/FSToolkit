namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class SwitchUserAction : ScriptAction
{
	public override string Id => "tech.switch-user";

	public override string DisplayName => "Switch user";

	public override string Description => "Lock the current session and show the logon screen, without signing the user out.";

	public override string Category => "Session & Profiles";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/switch-user.ps1";
}
