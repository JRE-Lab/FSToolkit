using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class GetTopProgramsBySizeAction : ScriptAction
{
	public override string Id => "diag.top-programs-by-size";

	public override string DisplayName => "Top installed programs by size";

	public override string Description => "List the largest installed programs by EstimatedSize from the uninstall registry hive (HKLM, both 32 + 64 bit). Useful companion to the disk usage scan for 'what could I uninstall?'.";

	public override string Category => "Files & Storage";

	protected override string ScriptRelativePath => "diagnostic/get-top-programs-by-size.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("TopN", "Show top N programs", ActionParameterKind.Integer, Required: false, "25")
	};
}
