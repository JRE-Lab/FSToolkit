using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class ResetBrowserAction : ScriptAction
{
	public override string Id => "maint.reset-browser";

	public override string DisplayName => "Reset browser to default";

	public override string Description => "Reset Chrome, IE, or Edge settings to defaults (clears extensions / cache / prefs).";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/reset-browser.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("Browser", "Browser", ActionParameterKind.Choice, Required: true, "Chrome", null, new string[3] { "Chrome", "IE", "Edge" })
	};
}
