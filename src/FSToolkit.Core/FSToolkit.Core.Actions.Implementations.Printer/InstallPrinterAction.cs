using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Printer;

public sealed class InstallPrinterAction : ScriptAction
{
	public override string Id => "printer.install";

	public override string DisplayName => "Install printer";

	public override string Description => "Install a network or local printer. For USB local use port USB001.";

	public override string Category => "Printers";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "printer/install-printer.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[3]
	{
		new ActionParameter("PrinterPath", "Printer path / queue name", ActionParameterKind.Text, Required: true, null, "Network: \\\\printserver\\printername  |  Local: the friendly name for the print queue (NOT the driver name)."),
		new ActionParameter("DriverName", "Driver name (local only)", ActionParameterKind.Text, Required: false, null, "Local printers only: the EXACT driver-store name, e.g. 'HP LaserJet MFP M428f-M429f PCL-6'. Ignored for \\\\server\\queue paths."),
		new ActionParameter("PortName", "Port (local only)", ActionParameterKind.Text, Required: false, "USB001", "Local printers only: an existing port. USB/LPT/DOT4 ports are created by Windows when the device is attached. Ignored for \\\\server\\queue paths.")
	};
}
