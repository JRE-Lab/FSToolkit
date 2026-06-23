using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class JavaSiteListAction : ScriptAction
{
	public override string Id => "software.java-site-list";

	public override string DisplayName => "Java — add site to security list";

	public override string Description => "Append a site URL to Java's exception.sites file for the target user.";

	public override string Category => "Software";

	protected override string ScriptRelativePath => "software/java-site-list.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("SiteUrl", "Site URL", ActionParameterKind.Text, Required: true, null, "Full URL incl scheme, e.g. https://intranet.example.com")
	};
}
