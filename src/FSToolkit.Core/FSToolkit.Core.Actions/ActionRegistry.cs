using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace FSToolkit.Core.Actions;

public sealed class ActionRegistry
{
	private readonly Dictionary<string, IAction> _byId;

	private readonly ILookup<string, IAction> _byCategory;

	public IReadOnlyCollection<IAction> All => _byId.Values;

	public IReadOnlyCollection<string> Categories => _byCategory.Select((IGrouping<string, IAction> g) => g.Key).OrderBy<string, string>((string c) => c, StringComparer.OrdinalIgnoreCase).ToList();

	public ActionRegistry(IEnumerable<IAction> actions)
	{
		List<IAction> source = actions.ToList();
		List<string> list = (from a in source
			group a by a.Id into g
			where g.Count() > 1
			select g.Key).ToList();
		if (list.Count > 0)
		{
			throw new InvalidOperationException("Duplicate action IDs registered: " + string.Join(", ", list));
		}
		_byId = source.ToDictionary<IAction, string>((IAction a) => a.Id, StringComparer.OrdinalIgnoreCase);
		_byCategory = source.ToLookup<IAction, string>((IAction a) => a.Category, StringComparer.OrdinalIgnoreCase);
	}

	public IAction? Find(string id)
	{
		if (!_byId.TryGetValue(id, out IAction value))
		{
			return null;
		}
		return value;
	}

	public IEnumerable<IAction> InCategory(string category)
	{
		return _byCategory[category].OrderBy<IAction, string>((IAction a) => a.DisplayName, StringComparer.OrdinalIgnoreCase);
	}

	public IEnumerable<IAction> Search(string query)
	{
		string query2 = query;
		if (string.IsNullOrWhiteSpace(query2))
		{
			return All;
		}
		return All.Where((IAction a) => a.DisplayName.Contains(query2, StringComparison.OrdinalIgnoreCase) || a.Description.Contains(query2, StringComparison.OrdinalIgnoreCase) || a.Category.Contains(query2, StringComparison.OrdinalIgnoreCase));
	}

	public static ActionRegistry FromAssembly(Assembly assembly)
	{
		return new ActionRegistry((from t in assembly.GetTypes()
			where !t.IsAbstract && !t.IsInterface && typeof(IAction).IsAssignableFrom(t)
			where t.GetConstructor(Type.EmptyTypes) != null
			select (IAction)Activator.CreateInstance(t)).ToList());
	}
}
