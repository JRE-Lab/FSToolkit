namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class GetPendingUpdatesAction : ScriptAction
{
	public override string Id => "diag.pending-updates";

	public override string DisplayName => "Get pending updates";

	public override string Description => "Count and list approved-but-not-installed Windows updates.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "diagnostic/get-pending-updates.ps1";
}
