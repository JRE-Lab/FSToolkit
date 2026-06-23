using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Process;

public sealed class EndProcessAction : ScriptAction
{
	public override string Id => "process.end";

	public override string DisplayName => "End process(es)";

	public override string Description => "Kill one or more processes by name on the target. Comma-separated.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "processes/end-process.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("ProcessNames", "Process names (comma-separated, no .exe)", ActionParameterKind.Text, Required: true, null, "E.g. teams, outlook")
	};
}
