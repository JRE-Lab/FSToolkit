namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class ClearWindowsCredentialsAction : ScriptAction
{
	public override string Id => "tech.clear-credentials";

	public override string DisplayName => "Clear Windows credentials (all users)";

	public override string Description => "Clear cached credentials. Useful for resolving account lockouts and stale creds.";

	public override string Category => "Security & Audit";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/clear-windows-credentials.ps1";
}
