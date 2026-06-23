using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class GetDiskUsageAction : ScriptAction
{
	public override string Id => "diag.disk-usage";

	public override string DisplayName => "Disk usage — top folders by size";

	public override string Description => "Scan a drive/path and report the top N folders by recursive size. Answers 'what's eating C:\\?'. Large volumes can take several minutes; use Depth=1 for a fast top-level view.";

	public override string Category => "Files & Storage";

	protected override string ScriptRelativePath => "diagnostic/get-disk-usage.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[3]
	{
		new ActionParameter("Path", "Path to scan", ActionParameterKind.Path, Required: false, "C:\\", "Absolute path on the target. Defaults to C:\\."),
		new ActionParameter("Depth", "Folder depth", ActionParameterKind.Integer, Required: false, "2", "1 = top-level folders only. 2 or 3 drills deeper but costs scan time."),
		new ActionParameter("TopN", "Show top N rows", ActionParameterKind.Integer, Required: false, "25")
	};
}
