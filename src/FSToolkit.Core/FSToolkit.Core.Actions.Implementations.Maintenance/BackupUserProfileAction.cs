using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class BackupUserProfileAction : ScriptAction
{
	public override string Id => "maint.backup-user-profile";

	public override string DisplayName => "Backup user profile";

	public override string Description => "Copy a user's folders + files to the designated backup share. Skips root of C:.";

	public override string Category => "Session & Profiles";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/backup-user-profile.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("BackupPath", "Backup destination (UNC)", ActionParameterKind.Path)
	};
}
