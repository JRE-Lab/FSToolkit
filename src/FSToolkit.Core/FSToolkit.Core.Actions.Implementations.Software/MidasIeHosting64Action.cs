namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class MidasIeHosting64Action : ScriptAction
{
	public override string Id => "software.midas-ie-hosting";

	public override string DisplayName => "Midas — enable IE hosting 64-bit";

	public override string Description => "Enable 64-bit IE hosting for Midas by setting the required registry values.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/midas-ie-hosting.ps1";
}
