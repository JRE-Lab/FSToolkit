namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class GetLoggedInUsersAction : ScriptAction
{
	public override string Id => "diag.logged-in-users";

	public override string DisplayName => "Get logged-in users";

	public override string Description => "All active and disconnected user sessions on the target.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "diagnostic/get-logged-in-users.ps1";
}
