namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class FontFolderFixAction : ScriptAction
{
	public override string Id => "software.font-folder-fix";

	public override string DisplayName => "Font folder permission fix";

	public override string Description => "Fix permissions on C:\\Windows\\Fonts for installers that fail with 'Access denied'.";

	public override string Category => "Software";

	protected override string ScriptRelativePath => "software/font-folder-fix.ps1";
}
