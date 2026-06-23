using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class GetUserAdGroupsAction : ScriptAction
{
	public override string Id => "diag.user-ad-groups";

	public override string DisplayName => "Get user AD groups";

	public override string Description => "List all AD group memberships for a given user.";

	public override string Category => "Diagnostics";

	public override bool RequiresTarget => false;

	protected override string ScriptRelativePath => "diagnostic/get-user-ad-groups.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("UserName", "AD username (sAMAccountName)", ActionParameterKind.Text, Required: true, null, "E.g. jsmith")
	};
}
