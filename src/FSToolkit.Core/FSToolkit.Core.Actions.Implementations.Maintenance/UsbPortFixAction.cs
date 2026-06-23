namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class UsbPortFixAction : ScriptAction
{
	public override string Id => "maint.usb-port-fix";

	public override string DisplayName => "USB port fix (restart req'd)";

	public override string Description => "Remove USB bus enumerator devices so Windows rebuilds them. Workstation will restart.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/usb-port-fix.ps1";
}
