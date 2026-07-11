using System;

namespace FSToolkit.App.ViewModels;

// Equality is by Name only (case-insensitive) so the SelectedItem binding still matches even when
// two instances differ by Count — the count is display-only metadata, not identity. (Was a record;
// a record would fold Count into equality and break category selection.)
public sealed class CategoryItem
{
	public CategoryItem(string name, string iconSymbol, int count = 0)
	{
		Name = name;
		IconSymbol = iconSymbol;
		Count = count;
	}

	public string Name { get; }

	public string IconSymbol { get; }

	public int Count { get; }

	public bool HasCount => Count > 0;

	public override string ToString() => Name;

	public override bool Equals(object? obj) =>
		obj is CategoryItem other && string.Equals(other.Name, Name, StringComparison.OrdinalIgnoreCase);

	public override int GetHashCode() =>
		Name?.ToLowerInvariant().GetHashCode() ?? 0;
}
