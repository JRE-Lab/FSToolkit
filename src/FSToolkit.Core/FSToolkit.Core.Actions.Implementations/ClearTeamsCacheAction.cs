namespace FSToolkit.Core.Actions.Implementations;

public sealed class ClearTeamsCacheAction : ScriptAction
{
	public override string Id => "maint.clear-teams-cache";

	public override string DisplayName => "Clear Teams cache";

	public override string Description => "Kill the Teams process and clear its cache folders to fix sync / login issues.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/clear-teams-cache.ps1";
}
