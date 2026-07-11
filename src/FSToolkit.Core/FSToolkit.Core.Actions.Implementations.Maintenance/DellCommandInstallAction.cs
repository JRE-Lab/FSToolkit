using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class DellCommandInstallAction : ScriptAction
{
	public override string Id => "maint.dell-command-install";

	public override string DisplayName => "DELL Command Update — install";

	public override string Description => "Install Dell Command | Update so driver scans can be triggered.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/dell-command-install.ps1";

	// Expose SourcePath so a UI/CLI value actually reaches the script. Without this override the base
	// BuildScriptParameters forwards only ComputerName/UserName and silently drops --param SourcePath=...,
	// leaving the installer path non-overridable except by editing the .ps1. Not required: when omitted,
	// the script's own default share path applies (same as before).
	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("SourcePath", "DCU installer path", ActionParameterKind.Path, Required: false, "\\\\fileserver\\software\\Dell\\Dell-Command-Update.exe", "UNC or local path to the Dell Command | Update installer. Defaults to the org's file share; override to point at wherever your org stores the package.")
	};
}
