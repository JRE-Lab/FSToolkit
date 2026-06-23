namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class EnablePsRemotingAction : ScriptAction
{
	public override string Id => "maint.enable-psremoting";

	public override string DisplayName => "Enable PowerShell remoting";

	public override string Description => "Run Enable-PSRemoting -Force on the target. Needs existing admin access (WMI / PsExec) to reach it.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/enable-psremoting.ps1";
}
