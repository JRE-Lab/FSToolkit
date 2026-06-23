using System;
using System.Globalization;
using System.Windows.Data;

namespace FSToolkit.App.Converters;

public sealed class InvertBoolConverter : IValueConverter
{
	public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		return !(value is bool flag) || !flag;
	}

	public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
	{
		return value is bool flag && !flag;
	}
}
