namespace FSToolkit.Core.Actions.Implementations;

public sealed class GetDefaultPrinterAction : ScriptAction
{
	public override string Id => "printer.get-default";

	public override string DisplayName => "Get default printer";

	public override string Description => "Show the current default printer for the logged-in user.";

	public override string Category => "Printers";

	protected override string ScriptRelativePath => "printer/get-default-printer.ps1";
}
