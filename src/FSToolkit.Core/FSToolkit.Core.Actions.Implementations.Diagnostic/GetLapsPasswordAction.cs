namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class GetLapsPasswordAction : ScriptAction
{
	public override string Id => "diag.laps-password";

	public override string DisplayName => "Reveal LAPS password";

	public override string Description => "Retrieve the current Local Administrator Password Solution password from AD. Audited.";

	public override string Category => "Security & Audit";

	public override bool IsSensitive => true;

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "diagnostic/get-laps-password.ps1";
}
