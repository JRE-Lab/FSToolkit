using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class ListCShareAction : ScriptAction
{
	public override string Id => "tech.list-cshare";

	public override string DisplayName => "List \\\\target\\c$ contents";

	public override string Description => "Directory listing of \\\\<target>\\c$\\<SubPath>. Fast inspection without clicking into Explorer. Uses SMB, so works on targets without WinRM as long as the admin share is reachable.";

	public override string Category => "Files & Storage";

	protected override string ScriptRelativePath => "tech/list-cshare.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[3]
	{
		new ActionParameter("SubPath", "Sub-path under C:\\", ActionParameterKind.Path, Required: false, "Users", "E.g. 'Users' → \\\\target\\c$\\Users. Blank = root of C:\\."),
		new ActionParameter("Recurse", "Recurse into subfolders", ActionParameterKind.Boolean, Required: false, "false"),
		new ActionParameter("MaxRows", "Max rows to return", ActionParameterKind.Integer, Required: false, "500")
	};
}
