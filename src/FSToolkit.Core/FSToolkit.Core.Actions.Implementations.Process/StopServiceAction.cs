using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Process;

public sealed class StopServiceAction : ScriptAction
{
	public override string Id => "process.stop-service";

	public override string DisplayName => "Stop service";

	public override string Description => "Stop a Windows service on the target (does not disable it).";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "processes/stop-service.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("ServiceName", "Service name", ActionParameterKind.Text)
	};
}
