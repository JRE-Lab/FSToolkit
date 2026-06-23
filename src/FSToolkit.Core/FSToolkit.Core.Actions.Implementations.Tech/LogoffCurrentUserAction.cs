namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class LogoffCurrentUserAction : ScriptAction
{
	public override string Id => "tech.logoff-user";

	public override string DisplayName => "Logoff current user";

	public override string Description => "Force logoff of the currently active session on the target.";

	public override string Category => "Session & Profiles";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/logoff-current-user.ps1";
}
