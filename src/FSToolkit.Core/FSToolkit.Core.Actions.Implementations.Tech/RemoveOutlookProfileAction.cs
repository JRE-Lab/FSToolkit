namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class RemoveOutlookProfileAction : ScriptAction
{
	public override string Id => "tech.remove-outlook-profile";

	public override string DisplayName => "Remove Outlook profile";

	public override string Description => "Delete a user's Outlook profile so they re-create it on next launch. Fixes most OST corruption issues.";

	public override string Category => "Session & Profiles";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/remove-outlook-profile.ps1";
}
