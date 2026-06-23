using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class SccmOptionsAction : ScriptAction
{
	public override string Id => "tech.sccm-options";

	public override string DisplayName => "SCCM actions menu";

	public override string Description => "Trigger SCCM client actions (Machine Policy, Application Evaluation, etc.) + gpupdate /force.";

	public override string Category => "System & Network";

	protected override string ScriptRelativePath => "tech/sccm-options.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("Cycle", "SCCM cycle to trigger", ActionParameterKind.Choice, Required: true, "MachinePolicy", null, new string[7] { "MachinePolicy", "ApplicationEvaluation", "HardwareInventory", "SoftwareInventory", "UpdateScan", "UpdateDeployment", "All" })
	};
}
