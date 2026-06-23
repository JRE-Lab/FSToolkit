namespace FSToolkit.Core.Actions.Implementations;

public sealed class ResetPrintSpoolerAction : ScriptAction
{
	public override string Id => "printer.reset-spooler";

	public override string DisplayName => "Reset print spooler and queue";

	public override string Description => "Stop the spooler, clear pending jobs, restart the service.";

	public override string Category => "Printers";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "printer/reset-print-spooler.ps1";
}
