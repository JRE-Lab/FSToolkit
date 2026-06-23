using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Diagnostic;

public sealed class GetUserContactInfoAction : ScriptAction
{
	public override string Id => "diag.user-contact-info";

	public override string DisplayName => "Get user contact info";

	public override string Description => "Pull user's email, phone, department, title, and manager from AD.";

	public override string Category => "Diagnostics";

	public override bool RequiresTarget => false;

	protected override string ScriptRelativePath => "diagnostic/get-user-contact-info.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("UserName", "AD username (sAMAccountName)", ActionParameterKind.Text, Required: true, null, "E.g. jsmith")
	};
}
