using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class ThinClientWriteFilterAction : ScriptAction
{
	public override string Id => "tech.thinclient-write-filter";

	public override string DisplayName => "Thin client — write filter";

	public override string Description => "Enable, disable, or gpupdate through the Unified Write Filter on thin clients. Reboots unless gpupdate.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/thinclient-write-filter.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("Mode", "Mode", ActionParameterKind.Choice, Required: true, "Gpupdate", "Enable/Disable will reboot the thin client. Gpupdate runs a policy refresh only.", new string[3] { "Enable", "Disable", "Gpupdate" })
	};
}
