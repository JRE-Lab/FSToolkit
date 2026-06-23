namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class IdUsbDevicesAction : ScriptAction
{
	public override string Id => "tech.id-usb-devices";

	public override string DisplayName => "ID USB devices";

	public override string Description => "Enumerate every USB device attached to the target with status.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "tech/id-usb-devices.ps1";
}
