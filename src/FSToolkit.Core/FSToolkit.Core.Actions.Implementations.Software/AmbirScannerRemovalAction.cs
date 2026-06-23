namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class AmbirScannerRemovalAction : ScriptAction
{
	public override string Id => "software.ambir-removal";

	public override string DisplayName => "Ambir scanner — remove all";

	public override string Description => "Remove every trace of Ambir scanner software, files and folders.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/ambir-scanner-removal.ps1";
}
