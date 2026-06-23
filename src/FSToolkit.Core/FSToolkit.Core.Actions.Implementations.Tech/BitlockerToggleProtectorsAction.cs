namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class BitlockerToggleProtectorsAction : ScriptAction
{
	public override string Id => "tech.bitlocker-toggle-protectors";

	public override string DisplayName => "BitLocker disable+re-enable protectors";

	public override string Description => "Suspend BitLocker key protectors and re-enable — the standard 'BitLocker won't unlock' fix.";

	public override string Category => "Security & Audit";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "tech/bitlocker-toggle-protectors.ps1";
}
