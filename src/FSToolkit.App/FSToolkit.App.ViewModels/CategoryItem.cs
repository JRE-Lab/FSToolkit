namespace FSToolkit.App.ViewModels;

public sealed record CategoryItem(string Name, string IconSymbol)
{
	public override string ToString()
	{
		return Name;
	}
}
