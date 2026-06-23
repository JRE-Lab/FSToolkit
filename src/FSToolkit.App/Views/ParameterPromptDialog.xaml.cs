using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using FSToolkit.Core.Actions;

namespace FSToolkit.App.Views;

public partial class ParameterPromptDialog : Window
{
	private sealed class ParameterEditor
	{
		public ActionParameter Parameter { get; }

		public FrameworkElement Editor { get; }

		public string Label => Parameter.Label;

		public string HelpText => Parameter.HelpText ?? "";

		public Visibility HelpVis
		{
			get
			{
				if (string.IsNullOrEmpty(Parameter.HelpText))
				{
					return (Visibility)2;
				}
				return (Visibility)0;
			}
		}

		public Visibility RequiredVis
		{
			get
			{
				if (Parameter.Required)
				{
					return (Visibility)0;
				}
				return (Visibility)2;
			}
		}

		public ParameterEditor(ActionParameter p)
		{
			Parameter = p;
			Editor = BuildEditor(p);
		}

		private static FrameworkElement BuildEditor(ActionParameter p)
		{
			//IL_0001: Unknown result type (might be due to invalid IL or missing references)
			//IL_0006: Unknown result type (might be due to invalid IL or missing references)
			//IL_0007: Unknown result type (might be due to invalid IL or missing references)
			//IL_0029: Expected I4, but got Unknown
			//IL_00ca: Unknown result type (might be due to invalid IL or missing references)
			//IL_00cf: Unknown result type (might be due to invalid IL or missing references)
			//IL_002e: Unknown result type (might be due to invalid IL or missing references)
			//IL_0034: Expected O, but got Unknown
			//IL_0034: Unknown result type (might be due to invalid IL or missing references)
			//IL_0039: Unknown result type (might be due to invalid IL or missing references)
			//IL_0046: Expected O, but got Unknown
			//IL_005c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0061: Unknown result type (might be due to invalid IL or missing references)
			//IL_006d: Expected O, but got Unknown
			//IL_0092: Unknown result type (might be due to invalid IL or missing references)
			//IL_0097: Unknown result type (might be due to invalid IL or missing references)
			//IL_009e: Unknown result type (might be due to invalid IL or missing references)
			//IL_00a5: Unknown result type (might be due to invalid IL or missing references)
			//IL_00b4: Unknown result type (might be due to invalid IL or missing references)
			//IL_00e5: Expected O, but got Unknown
			//IL_00ca: Expected O, but got Unknown
			ActionParameterKind kind = p.Kind;
			switch ((int)kind)
			{
			case 1:
				return (FrameworkElement)new PasswordBox();
			case 4:
			{
				ComboBox val2 = new ComboBox
				{
					ItemsSource = p.Choices
				};
				if (p.DefaultValue != null)
				{
					((Selector)val2).SelectedItem = p.DefaultValue;
				}
				return (FrameworkElement)(object)val2;
			}
			case 5:
			{
				CheckBox val = new CheckBox
				{
					Content = "Enabled"
				};
				if (p.DefaultValue != null && bool.TryParse(p.DefaultValue, out var result))
				{
					((ToggleButton)val).IsChecked = result;
				}
				return (FrameworkElement)(object)val;
			}
			case 6:
				return (FrameworkElement)new TextBox
				{
					AcceptsReturn = true,
					TextWrapping = (TextWrapping)2,
					MinHeight = 72.0,
					Text = (p.DefaultValue ?? "")
				};
			default:
				return (FrameworkElement)new TextBox
				{
					Text = (p.DefaultValue ?? "")
				};
			}
		}

		public bool TryGetValue(out object? value, out string? error)
		{
			//IL_00dd: Unknown result type (might be due to invalid IL or missing references)
			//IL_00e2: Unknown result type (might be due to invalid IL or missing references)
			//IL_00e4: Unknown result type (might be due to invalid IL or missing references)
			//IL_00e7: Invalid comparison between Unknown and I4
			//IL_00e9: Unknown result type (might be due to invalid IL or missing references)
			//IL_00ec: Invalid comparison between Unknown and I4
			value = null;
			error = null;
			FrameworkElement editor = Editor;
			TextBox val = (TextBox)(object)((editor is TextBox) ? editor : null);
			string text;
			if (val == null)
			{
				PasswordBox val2 = (PasswordBox)(object)((editor is PasswordBox) ? editor : null);
				if (val2 == null)
				{
					ComboBox val3 = (ComboBox)(object)((editor is ComboBox) ? editor : null);
					if (val3 == null)
					{
						CheckBox val4 = (CheckBox)(object)((editor is CheckBox) ? editor : null);
						text = ((val4 == null) ? null : ((ToggleButton)val4).IsChecked?.ToString());
					}
					else
					{
						text = ((Selector)val3).SelectedItem?.ToString();
					}
				}
				else
				{
					text = val2.Password;
				}
			}
			else
			{
				text = val.Text;
			}
			string text2 = text;
			if (Parameter.Required && string.IsNullOrWhiteSpace(text2))
			{
				error = "'" + Parameter.Label + "' is required.";
				return false;
			}
			if (string.IsNullOrWhiteSpace(text2))
			{
				value = null;
				return true;
			}
			ActionParameterKind kind = Parameter.Kind;
			if ((int)kind != 2)
			{
				if ((int)kind == 5)
				{
					value = bool.TryParse(text2, out var result) && result;
					return true;
				}
				value = text2;
				return true;
			}
			if (!int.TryParse(text2, out var result2))
			{
				error = "'" + Parameter.Label + "' must be a number.";
				return false;
			}
			value = result2;
			return true;
		}
	}

	private readonly List<ParameterEditor> _editors = new List<ParameterEditor>();





	public Dictionary<string, object?> Values { get; } = new Dictionary<string, object>();


	public ParameterPromptDialog(IAction action)
	{
		InitializeComponent();
		TitleBlock.Text = action.DisplayName;
		DescBlock.Text = action.Description;
		foreach (ActionParameter parameter in action.Parameters)
		{
			_editors.Add(new ParameterEditor(parameter));
		}
		ParamItems.ItemsSource = _editors;
	}

	private void OnCancel(object sender, RoutedEventArgs e)
	{
		DialogResult = false;
		Close();
	}

	private void OnConfirm(object sender, RoutedEventArgs e)
	{
		//IL_002b: Unknown result type (might be due to invalid IL or missing references)
		foreach (ParameterEditor editor in _editors)
		{
			if (!editor.TryGetValue(out object value, out string error))
			{
				MessageBox.Show(error, "Invalid input", (MessageBoxButton)0, (MessageBoxImage)48);
				return;
			}
			if (value != null)
			{
				Values[editor.Parameter.Name] = value;
			}
		}
		DialogResult = true;
		Close();
	}

}
