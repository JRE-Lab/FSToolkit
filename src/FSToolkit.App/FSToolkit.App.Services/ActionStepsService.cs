using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace FSToolkit.App.Services;

// Per-action "what this does, step by step" metadata, loaded from action-steps.json (shipped next to
// the exe). Used by the main window's hover/detail panel so a technician can see exactly what an
// action will do before running it.
public sealed class ActionStepInfo
{
	public string Summary { get; set; } = "";
	public List<string> Steps { get; set; } = new List<string>();
	public string Impact { get; set; } = "";   // read-only | reversible | disruptive | destructive
	public string Warning { get; set; } = "";
}

public static class ActionStepsService
{
	private static Dictionary<string, ActionStepInfo>? _map;

	private static Dictionary<string, ActionStepInfo> Map
	{
		get
		{
			if (_map != null) return _map;
			var dict = new Dictionary<string, ActionStepInfo>(StringComparer.OrdinalIgnoreCase);
			try
			{
				string path = Path.Combine(AppContext.BaseDirectory, "action-steps.json");
				if (File.Exists(path))
				{
					var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
					var loaded = JsonSerializer.Deserialize<Dictionary<string, ActionStepInfo>>(File.ReadAllText(path), opts);
					if (loaded != null)
						foreach (var kv in loaded) dict[kv.Key] = kv.Value;
				}
			}
			catch
			{
				// Missing/corrupt data file is non-fatal — the panel just falls back to the description.
			}
			_map = dict;
			return _map;
		}
	}

	public static ActionStepInfo? TryGet(string? actionId)
		=> actionId != null && Map.TryGetValue(actionId, out var v) ? v : null;

	// True if the action's detailed summary or any of its step descriptions contain the query.
	// Lets the main search match the rich "what this does" text, not just name/description/category.
	public static bool Matches(string? actionId, string query)
	{
		var info = TryGet(actionId);
		if (info == null || string.IsNullOrEmpty(query))
			return false;
		if (!string.IsNullOrEmpty(info.Summary) && info.Summary.Contains(query, StringComparison.OrdinalIgnoreCase))
			return true;
		if (info.Steps != null)
			foreach (var s in info.Steps)
				if (!string.IsNullOrEmpty(s) && s.Contains(query, StringComparison.OrdinalIgnoreCase))
					return true;
		return false;
	}
}
