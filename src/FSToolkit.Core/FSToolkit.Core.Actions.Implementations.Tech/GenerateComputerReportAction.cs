using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class GenerateComputerReportAction : ScriptAction
{
	public override string Id => "tech.generate-computer-report";

	public override string DisplayName => "Generate computer report";

	public override string Description => "Produce an HTML hardware/software report for the target. Written to $env:TEMP by default.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "tech/generate-computer-report.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("OutputPath", "Output folder (UNC or local)", ActionParameterKind.Path, Required: false, "$env:TEMP", "Where the HTML report is saved on the operator's machine.")
	};
}
