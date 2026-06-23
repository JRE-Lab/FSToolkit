using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class RestartWorkstationAction : ScriptAction
{
	public override string Id => "tech.restart-workstation";

	public override string DisplayName => "Restart workstation";

	public override string Description => "Force a remote reboot of the target workstation.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/restart-workstation.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("DelaySeconds", "Delay (seconds)", ActionParameterKind.Integer, Required: false, "60", "Time before the restart executes. Gives the end user a chance to save work.")
	};
}
