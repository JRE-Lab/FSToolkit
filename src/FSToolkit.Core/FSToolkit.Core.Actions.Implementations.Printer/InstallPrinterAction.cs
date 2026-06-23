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

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[2]
	{
		new ActionParameter("PrinterPath", "Printer path", ActionParameterKind.Text, Required: true, null, "Network: \\\\printserver\\printername  |  Local: name of installed printer"),
		new ActionParameter("PortName", "Port (local only)", ActionParameterKind.Text, Required: false, "USB001", "Ignored for \\\\server\\queue paths.")
	};
}
