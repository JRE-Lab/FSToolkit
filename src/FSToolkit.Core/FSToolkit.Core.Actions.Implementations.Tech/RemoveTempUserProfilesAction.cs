namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class RemoveTempUserProfilesAction : ScriptAction
{
	public override string Id => "tech.remove-temp-profiles";

	public override string DisplayName => "Remove TEMP user profiles";

	public override string Description => "Delete 'TEMP' user profiles from both the filesystem and the ProfileList registry.";

	public override string Category => "Session & Profiles";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/remove-temp-profiles.ps1";
}
