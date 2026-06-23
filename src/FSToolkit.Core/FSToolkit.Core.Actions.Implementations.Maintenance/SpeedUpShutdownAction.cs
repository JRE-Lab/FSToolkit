namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class SpeedUpShutdownAction : ScriptAction
{
	public override string Id => "maint.speed-up-shutdown";

	public override string DisplayName => "Speed up shutdown";

	public override string Description => "Lower WaitToKillServiceTimeout + HungAppTimeout so shutdowns complete faster.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/speed-up-shutdown.ps1";
}
