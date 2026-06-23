using System.Collections.Generic;

namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class DellDriversUpdateAction : ScriptAction
{
	public override string Id => "maint.dell-drivers-update";

	public override string DisplayName => "DELL drivers — update (all or category)";

	public override string Description => "Scan + install Dell driver updates. Can scope by Audio / Network / Video / BIOS / All.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "maintenance/dell-drivers-update.ps1";

	public override IReadOnlyList<ActionParameter> Parameters => new ActionParameter[1]
	{
		new ActionParameter("Category", "Category", ActionParameterKind.Choice, Required: true, "All", null, new string[5] { "All", "Audio", "Network", "Video", "BIOS" })
	};
}
