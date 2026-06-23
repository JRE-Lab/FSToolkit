using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class GetConnectedDevicesAction : ScriptAction
{
	public override string Id => "diag.connected-devices";

	public override string DisplayName => "Get connected devices + drivers";

	public override string Description => "Enumerate every attached peripheral (printers, scanners, fax, storage, USB, audio, video, network) with driver provider, version, date, and signed status. Fills the classic 'what's plugged into this PC' ask.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "diagnostic/get-connected-devices.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[2]
	{
		new ActionParameter("Classes", "Device classes (comma-separated, blank = all common)", ActionParameterKind.Text, Required: false, "", "E.g. 'Printer,Image,USB'. Blank returns the default set. Use '*' for every device class."),
		new ActionParameter("IncludeDisabled", "Include disabled devices", ActionParameterKind.Boolean, Required: false, "false")
	};
}
