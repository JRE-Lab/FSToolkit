namespace FSToolkit.Core.Actions.Implementations.Printer;

public sealed class PrintManagementAction : ScriptAction
{
	public override string Id => "printer.print-management";

	public override string DisplayName => "Print Management (remote)";

	public override string Description => "Open printmanagement.msc pointed at the target for adding/removing printers and cancelling jobs.";

	public override string Category => "Printers";

	protected override string ScriptRelativePath => "printer/print-management.ps1";
}
