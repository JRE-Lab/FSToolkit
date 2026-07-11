namespace FSToolkit.Core.Actions.Implementations.Printer;

public sealed class PrintManagementAction : ScriptAction
{
	public override string Id => "printer.print-management";

	public override string DisplayName => "Print Management (remote)";

	public override string Description => "Summarize the target's printers and queues (status, port, stuck jobs, default). Opens printmanagement.msc only when the target is the local machine (the snap-in cannot be retargeted to a remote box).";

	public override string Category => "Printers";

	protected override string ScriptRelativePath => "printer/print-management.ps1";
}
