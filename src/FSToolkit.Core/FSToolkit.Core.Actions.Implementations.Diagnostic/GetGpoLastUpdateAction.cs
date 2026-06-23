namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class GetGpoLastUpdateAction : ScriptAction
{
	public override string Id => "diag.gpo-last-update";

	public override string DisplayName => "Get GPO last update";

	public override string Description => "Timestamp of the most recent successful Group Policy refresh on the target.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "diagnostic/get-gpo-last-update.ps1";
}
