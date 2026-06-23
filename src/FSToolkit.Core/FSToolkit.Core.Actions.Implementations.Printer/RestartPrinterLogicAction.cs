namespace FSToolkit.Core.Actions.Implementations.Printer;

public sealed class RestartPrinterLogicAction : ScriptAction
{
	public override string Id => "printer.restart-printerlogic";

	public override string DisplayName => "Restart PrinterLogic service";

	public override string Description => "Restart the PrinterInstallerClientService. Use instead of a full reboot for PrinterLogic issues.";

	public override string Category => "Printers";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "printer/restart-printerlogic.ps1";
}
