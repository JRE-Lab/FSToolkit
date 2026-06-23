namespace FSToolkit.Core.Actions.Implementations.Printer;

public sealed class PrinterQueueAction : ScriptAction
{
	public override string Id => "printer.queue";

	public override string DisplayName => "Check printer queue";

	public override string Description => "List all currently queued print jobs on the target, across every installed printer.";

	public override string Category => "Printers";

	protected override string ScriptRelativePath => "printer/printer-queue.ps1";
}
