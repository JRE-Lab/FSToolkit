using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class RestoreUserProfileAction : ScriptAction
{
	public override string Id => "maint.restore-user-profile";

	public override string DisplayName => "Restore user profile";

	public override string Description => "Copy a user's folders / files from the backup share back into C:\\Users\\<name>.";

	public override string Category => "Session & Profiles";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/restore-user-profile.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("BackupPath", "Backup source (UNC)", ActionParameterKind.Path)
	};
}
