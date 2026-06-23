namespace FSToolkit.Core.Actions.Implementations.Maintenance;

public sealed class FixBginfoAction : ScriptAction
{
	public override string Id => "maint.fix-bginfo";

	public override string DisplayName => "Fix BGInfo display";

	public override string Description => "Repair BGInfo when the wallpaper info shows garbled or is blank.";

	public override string Category => "Software";

	protected override string ScriptRelativePath => "maintenance/fix-bginfo.ps1";
}
