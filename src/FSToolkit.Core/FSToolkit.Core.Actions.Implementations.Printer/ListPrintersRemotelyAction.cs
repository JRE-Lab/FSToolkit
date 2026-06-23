namespace FSToolkit.Core.Actions.Implementations.Printer;

public sealed class ListPrintersRemotelyAction : ScriptAction
{
	public override string Id => "printer.list-remote";

	public override string DisplayName => "See printers (remote)";

	public override string Description => "Enumerate every installed printer on the target with driver, port, and default flag.";

	public override string Category => "Printers";

	protected override string ScriptRelativePath => "printer/list-printers-remote.ps1";
}
