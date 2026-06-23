namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class BitlockerStatusAction : ScriptAction
{
	public override string Id => "tech.bitlocker-status";

	public override string DisplayName => "BitLocker status";

	public override string Description => "Report BitLocker encryption state for every fixed volume on the target.";

	public override string Category => "Security & Audit";

	protected override string ScriptRelativePath => "tech/bitlocker-status.ps1";
}
