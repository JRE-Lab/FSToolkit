using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Printer;

public sealed class RebootNetworkPrinterAction : ScriptAction
{
	public override string Id => "printer.reboot-network";

	public override string DisplayName => "Reboot network printer (HP only)";

	public override string Description => "Soft-reboot a physical HP network printer via SNMP. Requires SNMP community string known.";

	public override string Category => "Printers";

	public override bool RequiresConfirmation => true;

	public override bool RequiresTarget => false;

	protected override string ScriptRelativePath => "printer/reboot-network-printer.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[2]
	{
		new ActionParameter("PrinterHost", "Printer hostname or IP", ActionParameterKind.Text),
		new ActionParameter("Community", "SNMP community", ActionParameterKind.Password, Required: false, "public")
	};
}
