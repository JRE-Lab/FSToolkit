using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Printer;

public sealed class RemovePrinterDriverAction : ScriptAction
{
	public override string Id => "printer.remove-driver";

	public override string DisplayName => "Remove printer driver";

	public override string Description => "Remove a printer driver from the print server's driver store. Target: the print server.";

	public override string Category => "Printers";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "printer/remove-printer-driver.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("DriverName", "Driver name", ActionParameterKind.Text)
	};
}
