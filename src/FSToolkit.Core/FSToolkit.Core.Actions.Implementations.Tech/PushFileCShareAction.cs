using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class PushFileCShareAction : ScriptAction
{
	public override string Id => "tech.push-file-cshare";

	public override string DisplayName => "Push file to \\\\target\\c$";

	public override string Description => "Copy a file from your workstation to the target's admin share. Verifies SHA-256 after copy. Uses SMB (445), not WinRM — works on boxes where PSRemoting is broken.";

	public override string Category => "Files & Storage";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/push-file-cshare.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[3]
	{
		new ActionParameter("SourcePath", "Source file (local)", ActionParameterKind.Path, Required: true, null, "Absolute path on the admin workstation."),
		new ActionParameter("DestinationPath", "Destination path (relative to target C:\\)", ActionParameterKind.Path, Required: true, null, "E.g. 'Temp\\installer.msi' → ends up at C:\\Temp\\installer.msi on the target."),
		new ActionParameter("Overwrite", "Overwrite if exists", ActionParameterKind.Boolean, Required: false, "false")
	};
}
