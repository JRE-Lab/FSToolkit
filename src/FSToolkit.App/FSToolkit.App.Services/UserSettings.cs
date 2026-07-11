using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FSToolkit.App.Services;

public sealed class UserSettings
{
	public HashSet<string> FavoriteActionIds { get; set; } = new HashSet<string>();


	public List<string> RecentTargets { get; set; } = new List<string>();


	public bool AutoPreflightOnTargetChange { get; set; } = true;


	public string? LastSelectedCategory { get; set; }

	public string? LastTargetComputer { get; set; }

	// User-supplied DNS suffix(es) for hostname resolution, comma/space separated. Overrides the
	// host-detected suffixes so the tool works at any site. Null/empty = use auto-detected only.
	public string? DnsSuffixOverride { get; set; }

	private static string DefaultSettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FSToolkit.Next", "settings.json");

	[JsonIgnore]
	public string? SourcePath { get; set; }

	public static UserSettings Load()
	{
		return LoadFromPath(DefaultSettingsPath);
	}

	public static UserSettings LoadFromPath(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				UserSettings userSettings = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(path));
				if (userSettings != null)
				{
					userSettings.SourcePath = path;
					return userSettings;
				}
			}
		}
		catch
		{
		}
		return new UserSettings
		{
			SourcePath = path
		};
	}

	public void Save()
	{
		string path = SourcePath ?? DefaultSettingsPath;
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			string contents = JsonSerializer.Serialize(this, new JsonSerializerOptions
			{
				WriteIndented = true
			});
			File.WriteAllText(path, contents);
		}
		catch (Exception ex)
		{
			// Don't silently lose the user's settings — surface a failed save to the log so it's diagnosable.
			Serilog.Log.Warning(ex, "Failed to save user settings to {Path}", path);
		}
	}

	public void RememberTarget(string computer)
	{
		string computer2 = computer;
		if (!string.IsNullOrWhiteSpace(computer2))
		{
			RecentTargets.RemoveAll((string t) => t.Equals(computer2, StringComparison.OrdinalIgnoreCase));
			RecentTargets.Insert(0, computer2);
			if (RecentTargets.Count > 15)
			{
				RecentTargets.RemoveRange(15, RecentTargets.Count - 15);
			}
		}
	}

	public void ToggleFavorite(string actionId)
	{
		if (!FavoriteActionIds.Add(actionId))
		{
			FavoriteActionIds.Remove(actionId);
		}
	}
}
