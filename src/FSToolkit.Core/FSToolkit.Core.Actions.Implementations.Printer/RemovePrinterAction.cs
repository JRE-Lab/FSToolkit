using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Printer;

public sealed class RemovePrinterAction : ScriptAction
{
	public override string Id => "printer.remove";

	public override string DisplayName => "Remove printer(s)";

	public override string Description => "Remove one or more installed printers from the target. Comma-separated names.";

	public override string Category => "Printers";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "printer/remove-printer.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("PrinterNames", "Printer names (comma-separated)", ActionParameterKind.Text)
	};
}
