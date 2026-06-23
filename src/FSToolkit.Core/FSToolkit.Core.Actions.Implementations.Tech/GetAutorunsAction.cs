namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class GetAutorunsAction : ScriptAction
{
	public override string Id => "tech.autoruns";

	public override string DisplayName => "Autoruns (boot / login persistence)";

	public override string Description => "Enumerate every boot / login persistence point on the target: Run keys (HKLM + HKCU, 32 + 64 bit), Startup folders, auto-start services, and scheduled tasks that fire at logon / boot. Sysinternals Autoruns equivalent in pure PowerShell — no binary to vendor.";

	public override string Category => "Security & Audit";

	protected override string ScriptRelativePath => "tech/get-autoruns.ps1";
}
