using System;
using System.IO;

namespace FSToolkit.App.Services;

public static class PortableMode
{
	private static readonly Lazy<bool> _isPortable = new Lazy<bool>(() => File.Exists(Path.Combine(ExeDirectory, "portable.flag")));

	public static string ExeDirectory { get; } = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;


	public static bool IsPortable => _isPortable.Value;

	public static string AuditDbPath
	{
		get
		{
			if (!IsPortable)
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FSToolkit.Next", "audit.db");
			}
			return Path.Combine(ExeDirectory, "audit.db");
		}
	}

	public static string SettingsPath
	{
		get
		{
			if (!IsPortable)
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FSToolkit.Next", "settings.json");
			}
			return Path.Combine(ExeDirectory, "settings.json");
		}
	}

	public static string LogsDirectory
	{
		get
		{
			if (!IsPortable)
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FSToolkit.Next", "logs");
			}
			return Path.Combine(ExeDirectory, "logs");
		}
	}
}
