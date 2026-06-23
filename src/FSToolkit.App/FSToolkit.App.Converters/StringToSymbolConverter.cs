using System;
using System.Globalization;
using System.Windows.Data;
using Wpf.Ui.Controls;

namespace FSToolkit.App.Converters;

public sealed class StringToSymbolConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		if (value is string value2 && Enum.TryParse<SymbolRegular>(value2, ignoreCase: true, out SymbolRegular result))
		{
			return result;
		}
		return (object)(SymbolRegular)62702;
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		throw new NotSupportedException();
	}
}
