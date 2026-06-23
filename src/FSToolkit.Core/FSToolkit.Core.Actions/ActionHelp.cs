using System;
using System.IO;
using System.Reflection;

namespace FSToolkit.Core.Actions;

public static class ActionHelp
{
	public static string TryLoad(IAction action)
	{
		if (!(action is ScriptAction action2))
		{
			return "";
		}
		string scriptRelativePath = GetScriptRelativePath(action2);
		if (string.IsNullOrWhiteSpace(scriptRelativePath))
		{
			return "";
		}
		string text = Path.ChangeExtension(scriptRelativePath, ".md");
		string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FSToolkit.Next", "scripts", text);
		if (File.Exists(path))
		{
			return SafeRead(path);
		}
		foreach (string item in ScriptResolver.EnumerateBaseDirectories())
		{
			string path2 = Path.Combine(item, "scripts", text);
			if (File.Exists(path2))
			{
				return SafeRead(path2);
			}
		}
		return "";
	}

	private static string GetScriptRelativePath(ScriptAction action)
	{
		return ((string)action.GetType().GetProperty("ScriptRelativePath", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(action)) ?? "";
	}

	private static string SafeRead(string path)
	{
		try
		{
			return File.ReadAllText(path);
		}
		catch
		{
			return "";
		}
	}
}
