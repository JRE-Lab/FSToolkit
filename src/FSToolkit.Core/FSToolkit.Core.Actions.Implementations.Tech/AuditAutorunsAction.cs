using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Tech;

public sealed class AuditAutorunsAction : ScriptAction
{
	public override string Id => "tech.autoruns-audit";

	public override string DisplayName => "Autoruns audit (flag suspicious entries)";

	public override string Description => "Same data as tech.autoruns plus a SuspicionLevel (None/Low/Medium/High) per entry. Flags binaries from %APPDATA% or %TEMP%, unsigned executables, random/GUID-style filenames, and WMI permanent event subscriptions. Use when something feels off on a user's box.";

	public override string Category => "Security & Audit";

	public override bool IsSensitive => true;

	protected override string ScriptRelativePath => "tech/audit-autoruns.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("Show", "Show", ActionParameterKind.Choice, Required: true, "All", "'Suspicious' = only rows with score > 0. 'All' = every persistence entry.", new string[2] { "All", "Suspicious" })
	};
}
