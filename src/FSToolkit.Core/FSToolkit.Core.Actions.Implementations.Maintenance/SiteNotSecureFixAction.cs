namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class SiteNotSecureFixAction : ScriptAction
{
	public override string Id => "maint.site-not-secure-fix";

	public override string DisplayName => "Site not secure — fix (no restart)";

	public override string Description => "Fix the 'site not secure' certificate issue affecting all browsers.";

	public override string Category => "System & Network";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/site-not-secure-fix.ps1";
}
