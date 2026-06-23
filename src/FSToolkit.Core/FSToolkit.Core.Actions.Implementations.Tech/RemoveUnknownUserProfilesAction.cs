namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class RemoveUnknownUserProfilesAction : ScriptAction
{
	public override string Id => "tech.remove-unknown-profiles";

	public override string DisplayName => "Remove unknown user profiles";

	public override string Description => "Delete unresolvable / orphaned SID profiles left behind after AD changes.";

	public override string Category => "Session & Profiles";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/remove-unknown-profiles.ps1";
}
