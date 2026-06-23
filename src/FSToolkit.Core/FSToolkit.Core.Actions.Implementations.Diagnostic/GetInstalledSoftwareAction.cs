namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class GetInstalledSoftwareAction : ScriptAction
{
	public override string Id => "diag.installed-software";

	public override string DisplayName => "Get installed software";

	public override string Description => "Enumerate installed applications from both 32-bit and 64-bit uninstall registry keys.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "diagnostic/get-installed-software.ps1";
}
