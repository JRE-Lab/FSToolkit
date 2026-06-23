namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class OfficeRemovalAction : ScriptAction
{
	public override string Id => "software.office-removal";

	public override string DisplayName => "Office — remove + cleanup";

	public override string Description => "Uninstall Office and clean up residual files / registry. Use SaRA-equivalent logic.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/office-removal.ps1";
}
