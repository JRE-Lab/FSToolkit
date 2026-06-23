using System;
using System.Collections.Generic;
using FSToolkit.Core.PowerShell;

namespace FSToolkit.Core.Actions;

public sealed class ActionContext
{
	public required string InvocationId { get; init; }

	public required string TargetComputer { get; init; }

	public string? TargetUser { get; init; }

	public required string Operator { get; init; }

	public required IReadOnlyDictionary<string, object?> Parameters { get; init; }

	public required PowerShellHost PowerShell { get; init; }

	public required IProgress<ActionOutput> Output { get; init; }

	public T? GetParam<T>(string name)
	{
		if (Parameters.TryGetValue(name, out object value) && value is T)
		{
			return (T)value;
		}
		return default(T);
	}

	public string GetParamString(string name, string fallback = "")
	{
		if (!Parameters.TryGetValue(name, out object value) || !(value is string result))
		{
			return fallback;
		}
		return result;
	}
}
