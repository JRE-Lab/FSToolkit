namespace FSToolkit.Core.Actions.Implementations.Software;

public sealed class WavesMaxxAudioAction : ScriptAction
{
	public override string Id => "software.waves-maxxaudio";

	public override string DisplayName => "Waves MaxxAudio Pro fix";

	public override string Description => "Repair the Waves MaxxAudio Pro service / app — fixes Dell headset audio issues.";

	public override string Category => "Software";

	public override bool RequiresConfirmation => true;

	protected override string ScriptRelativePath => "software/waves-maxxaudio.ps1";
}
