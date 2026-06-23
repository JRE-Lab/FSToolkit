using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class UninstallSoftwareAction : ScriptAction
{
	public override string Id => "software.uninstall-generic";

	public override string DisplayName => "Uninstall software (by name)";

	public override string Description => "Find a product by DisplayName and run its MSI uninstall quietly.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/uninstall-generic.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("ProductName", "Product name (DisplayName)", ActionParameterKind.Text, Required: true, null, "Supports wildcards. Case-insensitive match against HKLM uninstall hive.")
	};
}
