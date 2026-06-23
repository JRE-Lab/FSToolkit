using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace FSToolkit.App.Services;

public static class TargetListParser
{
	private static readonly Regex ValidName = new Regex("^[A-Za-z0-9][A-Za-z0-9\\-\\.]{0,63}$", RegexOptions.Compiled);

	public static ParseResult Parse(string input)
	{
		List<string> list = new List<string>();
		List<string> list2 = new List<string>();
		if (string.IsNullOrWhiteSpace(input))
		{
			return new ParseResult(list, list2);
		}
		foreach (string item in (from t in input.Split(new char[6] { '\r', '\n', ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)
			select t.Trim() into t
			where !string.IsNullOrWhiteSpace(t)
			select t).Distinct<string>(StringComparer.OrdinalIgnoreCase))
		{
			if (ValidName.IsMatch(item))
			{
				list.Add(item);
			}
			else
			{
				list2.Add(item);
			}
		}
		return new ParseResult(list, list2);
	}
}
