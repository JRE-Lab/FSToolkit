using System;
using System.Collections.Generic;
using System.Dynamic;

namespace FSToolkit.App.ViewModels;

public sealed class HistoryEntry
{
	public DateTime Timestamp { get; set; }

	public string ActionName { get; set; } = "";


	public string Target { get; set; } = "";


	public string Status { get; set; } = "";


	public string Summary { get; set; } = "";


	public int DurationMs { get; set; }

	public IReadOnlyList<ExpandoObject> SavedRows { get; set; } = Array.Empty<ExpandoObject>();


	public string DisplayLine => $"{Timestamp:HH:mm:ss}  {ActionName}  →  {Status}  ({DurationMs}ms)";
}
