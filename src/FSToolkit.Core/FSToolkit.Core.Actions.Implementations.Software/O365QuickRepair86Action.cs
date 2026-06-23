using System.Collections.Generic;
using System.Linq;

namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class O365QuickRepair86Action : ScriptAction
{
	public override string Id => "software.o365-quick-repair-x86";

	public override string DisplayName => "Office 365 quick repair — x86";

	public override string Description => "Trigger Office Click-to-Run quick repair for 32-bit Office. Non-destructive.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/o365-quick-repair.ps1";

	protected override IReadOnlyDictionary<string, object?> BuildScriptParameters(ActionContext ctx)
	{
		Dictionary<string, object> dictionary = base.BuildScriptParameters(ctx).ToDictionary<KeyValuePair<string, object>, string, object>((KeyValuePair<string, object> k) => k.Key, (KeyValuePair<string, object> v) => v.Value);
		dictionary["Architecture"] = "x86";
		return dictionary;
	}
}
