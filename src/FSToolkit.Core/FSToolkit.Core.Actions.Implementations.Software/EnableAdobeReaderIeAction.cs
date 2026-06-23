namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class EnableAdobeReaderIeAction : ScriptAction
{
	public override string Id => "software.adobe-reader-ie";

	public override string DisplayName => "Enable Adobe Reader add-on in IE";

	public override string Description => "Re-enable the Adobe Reader browser helper object in Internet Explorer.";

	public override string Category => "Software";

	protected override string ScriptRelativePath => "software/enable-adobe-reader-ie.ps1";
}
