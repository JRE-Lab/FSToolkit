namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class SoftwareCenterUpdateFixAction : ScriptAction
{
	public override string Id => "software.sw-center-update-fix";

	public override string DisplayName => "Software Center — failed update fix";

	public override string Description => "Clear stuck updates in Software Center and retry evaluation.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/software-center-update-fix.ps1";
}
