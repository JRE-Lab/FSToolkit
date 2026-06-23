using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class PullFileCShareAction : ScriptAction
{
	public override string Id => "tech.pull-file-cshare";

	public override string DisplayName => "Pull file from \\\\target\\c$";

	public override string Description => "Copy a file from the target's admin share back to your workstation. Verifies SHA-256. Useful for grabbing logs, crash dumps, ProcMon traces, etc.";

	public override string Category => "Files & Storage";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/pull-file-cshare.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[3]
	{
		new ActionParameter("SourcePath", "Source path (relative to target C:\\)", ActionParameterKind.Path, Required: true, null, "E.g. 'Windows\\Temp\\crash.dmp' → reads from \\\\target\\c$\\Windows\\Temp\\crash.dmp."),
		new ActionParameter("DestinationPath", "Destination file (local)", ActionParameterKind.Path, Required: true, null, "Absolute path on the admin workstation."),
		new ActionParameter("Overwrite", "Overwrite if exists", ActionParameterKind.Boolean, Required: false, "false")
	};
}
