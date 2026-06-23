namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class LaptopBatteryStatusAction : ScriptAction
{
	public override string Id => "maint.laptop-battery-status";

	public override string DisplayName => "Laptop battery status";

	public override string Description => "Report laptop battery design vs current capacity, charge state, and cycle count.";

	public override string Category => "Diagnostics";

	protected override string ScriptRelativePath => "maintenance/laptop-battery-status.ps1";
}
