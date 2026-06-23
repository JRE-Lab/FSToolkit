using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class DeploySoftwareAction : ScriptAction
{
	public override string Id => "software.deploy-software";

	public override string DisplayName => "Deploy software (push + silent install)";

	public override string Description => "Push an MSI/EXE installer to the target's C$ share and run it silently — the EUCToolkit/SCCM-style deploy. For one-off and small-batch installs; use SCCM/Intune for fleet-wide governed deployment.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/deploy-software.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[4]
	{
		new ActionParameter("InstallerPath", "Installer path on YOUR machine (.msi or .exe)", ActionParameterKind.Text, Required: true, "", "Full path to the installer on the admin workstation, e.g. C:\\Installers\\7z.msi"),
		new ActionParameter("SilentArgs", "Silent install args", ActionParameterKind.Text, Required: false, "", "MSI auto-uses /qn /norestart. For EXE supply the vendor switch, e.g. /S or /quiet /norestart."),
		new ActionParameter("StagingDir", "Staging folder on target", ActionParameterKind.Text, Required: false, "C:\\Windows\\Temp\\FSDeploy", "Where the installer is copied on the target before running."),
		new ActionParameter("KeepInstaller", "Keep installer on target after running", ActionParameterKind.Boolean, Required: false, "false")
	};
}
