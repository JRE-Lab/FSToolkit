namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class MacessCryptoFixAction : ScriptAction
{
	public override string Id => "software.macess-crypto";

	public override string DisplayName => "Macess crypto fix (restart req'd)";

	public override string Description => "Fix Macess application errors like LDAP/crypto failures. Restart required after.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/macess-crypto.ps1";
}
