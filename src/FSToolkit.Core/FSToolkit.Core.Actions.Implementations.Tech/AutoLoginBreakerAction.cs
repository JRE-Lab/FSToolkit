namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class AutoLoginBreakerAction : ScriptAction
{
	public override string Id => "tech.auto-login-breaker";

	public override string DisplayName => "Auto-login breaker";

	public override string Description => "Break the autologon / team-workstation login so you can use your own creds to sign in.";

	public override string Category => "Session & Profiles";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/auto-login-breaker.ps1";
}
