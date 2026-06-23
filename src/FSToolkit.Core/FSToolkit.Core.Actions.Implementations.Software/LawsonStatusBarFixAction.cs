namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class LawsonStatusBarFixAction : ScriptAction
{
	public override string Id => "software.lawson-status-bar";

	public override string DisplayName => "Lawson status bar fix";

	public override string Description => "Apply the Lawson status bar registry values fix.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/lawson-status-bar.ps1";
}
