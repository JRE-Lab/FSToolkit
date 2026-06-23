using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Process;

public sealed class RestartServiceAction : ScriptAction
{
	public override string Id => "process.restart-service";

	public override string DisplayName => "Restart service";

	public override string Description => "Stop and re-start a Windows service on the target.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "processes/restart-service.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("ServiceName", "Service name", ActionParameterKind.Text, Required: true, null, "Short name (Name, not DisplayName). E.g. Spooler, ccmexec, wuauserv.")
	};
}
