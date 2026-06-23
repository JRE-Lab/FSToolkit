using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class RemoveUserProfileAction : ScriptAction
{
	public override string Id => "tech.remove-user-profile";

	public override string DisplayName => "Remove user profile(s)";

	public override string Description => "Delete one or more user profiles fully — registry + filesystem. Specify usernames comma-separated.";

	public override string Category => "Session & Profiles";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/remove-user-profile.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("ProfilesToRemove", "Profiles (comma-separated usernames)", ActionParameterKind.Text, Required: true, null, "E.g. jsmith,mjones — will match C:\\Users\\jsmith and C:\\Users\\mjones.")
	};
}
