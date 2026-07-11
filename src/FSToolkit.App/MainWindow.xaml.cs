using System.Collections.Generic;
using System.Linq;
using MessageBoxButton = System.Windows.MessageBoxButton;
using MessageBox = System.Windows.MessageBox;
using MenuItem = System.Windows.Controls.MenuItem;
using Button = System.Windows.Controls.Button;
using System;
using System.CodeDom.Compiler;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using FSToolkit.App.Services;
using FSToolkit.App.ViewModels;
using FSToolkit.App.Views;
using FSToolkit.Core;
using FSToolkit.Core.Actions;
using FSToolkit.Core.PowerShell;
using FSToolkit.Core.Audit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using Wpf.Ui.Controls;

namespace FSToolkit.App;

public partial class MainWindow : FluentWindow
{


	private MainViewModel Vm => (MainViewModel)DataContext;

	public MainWindow()
	{
		//IL_0014: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Expected O, but got Unknown
		InitializeComponent();
		DataContextChanged += new DependencyPropertyChangedEventHandler(OnDataContextChanged);
	}

	private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
	{
		if (e.OldValue is MainViewModel mainViewModel)
		{
			mainViewModel.FocusSearchRequested -= HandleFocusSearch;
		}
		if (e.NewValue is MainViewModel mainViewModel2)
		{
			mainViewModel2.FocusSearchRequested += HandleFocusSearch;
		}
	}

	private void HandleFocusSearch(object? sender, EventArgs e)
	{
		((UIElement)SearchBox).Focus();
		((TextBoxBase)SearchBox).SelectAll();
	}

	// The target ComboBox is editable. Commit each keystroke straight to the bound TargetComputer
	// so a fast Run click never sees a stale/partial value, and disable text-search autocomplete
	// (which was truncating "WS-1234" to a matched prefix and resolving the wrong host).
	private async void TargetComputerBox_KeyUp(object sender, System.Windows.Input.KeyEventArgs e)
	{
		if (sender is ComboBox cb)
		{
			var be = cb.GetBindingExpression(ComboBox.TextProperty);
			be?.UpdateSource();

			// Enter = commit the typed asset tag and immediately populate preflight + overview.
			if (e.Key == System.Windows.Input.Key.Enter || e.Key == System.Windows.Input.Key.Return)
			{
				cb.IsDropDownOpen = false;
				if (DataContext is MainViewModel vm)
					await vm.LoadTargetAsync();
				e.Handled = true;
			}
		}
	}

	private void OnToggleFavoriteClick(object sender, RoutedEventArgs e)
	{
		Button val = (Button)((sender is Button) ? sender : null);
		if (val != null && ((FrameworkElement)val).Tag is string text)
		{
			IAction val2 = App.Services.GetRequiredService<ActionRegistry>().Find(text);
			if (val2 != null)
			{
				Vm.ToggleFavoriteCommand.Execute(val2);
			}
		}
	}

	// Hovering an action shows, step by step, exactly what it will do before the technician runs it.
	private void OnActionItemHover(object sender, System.Windows.Input.MouseEventArgs e)
	{
		if (sender is FrameworkElement fe && fe.DataContext is IAction a)
			ShowActionDetail(a);
	}

	private void OnActionSelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (sender is ListBox lb && lb.SelectedItem is IAction a)
			ShowActionDetail(a);
	}

	private void ShowActionDetail(IAction? action)
	{
		if (action == null || ActionDetailName == null)
			return;
		ActionDetailName.Text = action.DisplayName;
		ActionStepInfo? info = ActionStepsService.TryGet(action.Id);
		if (info != null)
		{
			ActionDetailSummary.Text = info.Summary;
			ActionDetailSteps.ItemsSource = info.Steps;
			ApplyImpactBadge(info.Impact);
			if (!string.IsNullOrWhiteSpace(info.Warning))
			{
				ActionDetailWarning.Text = info.Warning;
				ActionDetailWarnBox.Visibility = Visibility.Visible;
			}
			else
			{
				ActionDetailWarnBox.Visibility = Visibility.Collapsed;
			}
		}
		else
		{
			ActionDetailSummary.Text = string.IsNullOrWhiteSpace(action.Description) ? "(no step description available)" : action.Description;
			ActionDetailSteps.ItemsSource = null;
			ActionDetailImpactBadge.Visibility = Visibility.Collapsed;
			ActionDetailWarnBox.Visibility = Visibility.Collapsed;
		}
	}

	private void ApplyImpactBadge(string? impact)
	{
		string key;
		string label;
		switch ((impact ?? "").ToLowerInvariant())
		{
			case "destructive": key = "Error"; label = "DESTRUCTIVE"; break;
			case "disruptive": key = "Warning"; label = "DISRUPTIVE"; break;
			case "reversible": key = "Accent"; label = "REVERSIBLE"; break;
			case "read-only": key = "Success"; label = "READ-ONLY"; break;
			default: ActionDetailImpactBadge.Visibility = Visibility.Collapsed; return;
		}
		var brush = (System.Windows.Media.Brush)FindResource(key);
		ActionDetailImpact.Text = label;
		ActionDetailImpact.Foreground = brush;
		ActionDetailImpactBadge.BorderBrush = brush;
		ActionDetailImpactBadge.Visibility = Visibility.Visible;
	}

	private void OnOpenFleet(object sender, RoutedEventArgs e)
	{
		IServiceProvider services = App.Services;
		FleetWindow fleetWindow = new FleetWindow(services.GetRequiredService<FleetViewModel>(), services.GetRequiredService<ActionRegistry>(), services.GetRequiredService<IDialogService>());
		((Window)fleetWindow).Owner = (Window)(object)this;
		((Window)fleetWindow).Show();
	}

	private void OnNetworkSettings(object sender, RoutedEventArgs e)
	{
		PreflightService.RefreshDetectedSuffixes();
		var settings = App.Services.GetRequiredService<UserSettings>();

		var win = new Window
		{
			Title = "Network / DNS settings",
			Width = 460,
			Height = 360,
			Owner = this,
			WindowStartupLocation = WindowStartupLocation.CenterOwner,
			Background = (System.Windows.Media.Brush)FindResource("Bg"),
			ResizeMode = ResizeMode.NoResize,
		};
		var panel = new System.Windows.Controls.StackPanel { Margin = new Thickness(18) };

		panel.Children.Add(new System.Windows.Controls.TextBlock
		{
			Text = "Hostname resolution",
			Foreground = (System.Windows.Media.Brush)FindResource("Accent"),
			FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4),
		});
		panel.Children.Add(new System.Windows.Controls.TextBlock
		{
			Text = "When you type a short computer name, it's resolved by appending these DNS suffixes. The tool reads them from this PC's network automatically; add an override if you're at a site where detection misses or you need a different domain.",
			Foreground = (System.Windows.Media.Brush)FindResource("TextSecondary"),
			FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14),
		});

		panel.Children.Add(new System.Windows.Controls.TextBlock { Text = "DETECTED FROM THIS PC", Foreground = (System.Windows.Media.Brush)FindResource("TextTertiary"), FontSize = 10, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
		var detected = PreflightService.DetectedSuffixes;
		panel.Children.Add(new System.Windows.Controls.TextBlock
		{
			Text = detected.Count > 0 ? string.Join("\n", detected) : "(none detected — this PC may be in a workgroup)",
			Foreground = (System.Windows.Media.Brush)FindResource("TextPrimary"),
			FontFamily = (System.Windows.Media.FontFamily)FindResource("FontMono"),
			FontSize = 12, Margin = new Thickness(0, 0, 0, 14),
		});

		panel.Children.Add(new System.Windows.Controls.TextBlock { Text = "OVERRIDE (comma or space separated)", Foreground = (System.Windows.Media.Brush)FindResource("TextTertiary"), FontSize = 10, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
		var tb = new System.Windows.Controls.TextBox
		{
			Text = settings.DnsSuffixOverride ?? "",
			Padding = new Thickness(6, 4, 6, 4),
			FontFamily = (System.Windows.Media.FontFamily)FindResource("FontMono"),
		};
		panel.Children.Add(tb);
		panel.Children.Add(new System.Windows.Controls.TextBlock
		{
			Text = "e.g.  hospital.org   or   site1.corp.local, ad.hospital.org",
			Foreground = (System.Windows.Media.Brush)FindResource("TextTertiary"),
			FontSize = 10, Margin = new Thickness(0, 4, 0, 14),
		});

		var btnRow = new System.Windows.Controls.StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
		var save = new Button { Content = "Save", Padding = new Thickness(16, 5, 16, 5), Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
		var cancel = new Button { Content = "Cancel", Padding = new Thickness(16, 5, 16, 5), IsCancel = true };
		save.Click += (_, _) =>
		{
			string val = tb.Text?.Trim() ?? "";
			settings.DnsSuffixOverride = string.IsNullOrWhiteSpace(val) ? null : val;
			settings.Save();
			PreflightService.SuffixOverride = settings.DnsSuffixOverride;
			win.DialogResult = true;
		};
		cancel.Click += (_, _) => win.DialogResult = false;
		btnRow.Children.Add(save);
		btnRow.Children.Add(cancel);
		panel.Children.Add(btnRow);

		win.Content = panel;
		win.ShowDialog();
	}

	private void OnOpenAdHocShell(object sender, RoutedEventArgs e)
	{
		AdHocShellWindow adHocShellWindow = new AdHocShellWindow(App.Services.GetRequiredService<ActionOrchestrator>(), Vm.TargetComputer);
		((Window)adHocShellWindow).Owner = (Window)(object)this;
		((Window)adHocShellWindow).Show();
	}

	// The "Graph view" button now toggles an embedded graph panel over the right pane. The full
	// standalone graph window (monitor / snapshot / subnet scan) is still available via "Full graph ↗".
	private void OnOpenGraph(object sender, RoutedEventArgs e)
	{
		string target = Vm.TargetComputer;
		if (string.IsNullOrWhiteSpace(target))
		{
			MessageBox.Show("Enter a target computer first.", "Graph view", MessageBoxButton.OK, MessageBoxImage.Information);
			return;
		}
		if (EmbeddedGraphPanel.Visibility == Visibility.Visible)
		{
			EmbeddedGraphPanel.Visibility = Visibility.Collapsed;
			return;
		}
		EmbeddedGraphPanel.Visibility = Visibility.Visible;
		_ = LoadEmbeddedGraphAsync(target);
	}

	private void OnEmbeddedGraphClose(object sender, RoutedEventArgs e)
		=> EmbeddedGraphPanel.Visibility = Visibility.Collapsed;

	private void OnEmbeddedGraphRefresh(object sender, RoutedEventArgs e)
	{
		string target = Vm.TargetComputer;
		if (!string.IsNullOrWhiteSpace(target)) _ = LoadEmbeddedGraphAsync(target);
	}

	private void OnEmbeddedGraphPopout(object sender, RoutedEventArgs e)
	{
		string target = Vm.TargetComputer;
		if (string.IsNullOrWhiteSpace(target)) return;
		var graph = new Views.GraphWindow(
			App.Services.GetRequiredService<PowerShellHost>(),
			target,
			App.Services.GetRequiredService<ActionRegistry>(),
			App.Services.GetRequiredService<ActionOrchestrator>());
		graph.Owner = this;
		graph.ActionRequested += OnGraphActionRequested;
		graph.Show();
	}

	private GraphModel? _embeddedGraphModel;

	private async Task LoadEmbeddedGraphAsync(string target)
	{
		EmbeddedGraphTarget.Text = target;
		EmbeddedGraphDetails.Text = "Collecting graph for " + target + " …";
		EmbeddedGraphCanvas.Children.Clear();
		try
		{
			var ps = App.Services.GetRequiredService<PowerShellHost>();
			var svc = new GraphDataService(ps);
			var model = await svc.CollectAsync(target, new Progress<ActionOutput>(), System.Threading.CancellationToken.None);
			_embeddedGraphModel = model;
			// Open consolidated: collapse EVERY category cluster so the first view is just the
			// machine + category hubs. Click a category (▸) to expand it.
			foreach (var n in model.Nodes)
				if (n.Kind == NodeKind.Cluster) n.IsCollapsed = true;
			model.ApplyCollapseState();
			RenderEmbeddedGraph();
			UpdateEmbeddedGraphStatus();
		}
		catch (Exception ex)
		{
			EmbeddedGraphDetails.Text = "Graph failed: " + ex.Message;
		}
	}

	private void UpdateEmbeddedGraphStatus()
	{
		if (_embeddedGraphModel == null) return;
		int vis = _embeddedGraphModel.Nodes.Count(n => n.Visible);
		int total = _embeddedGraphModel.Nodes.Count;
		int cats = _embeddedGraphModel.Nodes.Count(n => n.Kind == NodeKind.Cluster);
		EmbeddedGraphDetails.Text = $"{vis} of {total} nodes shown · {cats} categories · click a category (▸) to expand it, or any node for details.";
	}

	// Header "Expand all / Collapse all" toggle — stateless: if anything is collapsed, expand
	// everything; otherwise collapse everything.
	private void OnEmbeddedGraphToggleAll(object sender, RoutedEventArgs e)
	{
		if (_embeddedGraphModel == null) return;
		bool anyCollapsed = _embeddedGraphModel.Nodes.Any(n => n.Kind == NodeKind.Cluster && n.IsCollapsed);
		foreach (var n in _embeddedGraphModel.Nodes)
			if (n.Kind == NodeKind.Cluster) n.IsCollapsed = !anyCollapsed;
		_embeddedGraphModel.ApplyCollapseState();
		if (sender is System.Windows.Controls.Button b) b.Content = anyCollapsed ? "Collapse all" : "Expand all";
		RenderEmbeddedGraph();
		UpdateEmbeddedGraphStatus();
	}

	private void OnEmbeddedGraphCanvasSizeChanged(object sender, SizeChangedEventArgs e)
		=> RenderEmbeddedGraph();

	private void RenderEmbeddedGraph()
	{
		if (_embeddedGraphModel == null)
			return;
		var canvas = EmbeddedGraphCanvas;
		double w = canvas.ActualWidth, h = canvas.ActualHeight;
		if (w < 40 || h < 40)
			return;
		canvas.Children.Clear();
		var nodes = _embeddedGraphModel.Nodes.Where(n => n.Visible).ToList();
		if (nodes.Count == 0)
			return;
		var machine = nodes.FirstOrDefault(n => n.Kind == NodeKind.Machine) ?? nodes[0];
		double cx = w / 2, cy = h / 2;
		machine.X = cx;
		machine.Y = cy;
		var others = nodes.Where(n => n != machine).ToList();
		double maxR = Math.Min(w, h) / 2 - 70;
		if (maxR < 60) maxR = 60;
		int perRing = 14;
		int rings = (others.Count / perRing) + 1;
		for (int i = 0; i < others.Count; i++)
		{
			int ring = i / perRing;
			int inRing = i % perRing;
			int ringCount = Math.Min(perRing, others.Count - ring * perRing);
			double r = maxR * (0.45 + 0.55 * (ring + 1) / (double)rings);
			double ang = 2 * Math.PI * inRing / Math.Max(1, ringCount) - Math.PI / 2 + ring * 0.35;
			others[i].X = cx + r * Math.Cos(ang);
			others[i].Y = cy + r * Math.Sin(ang);
		}
		var borderBrush = (System.Windows.Media.Brush)FindResource("Border");
		foreach (var edge in _embeddedGraphModel.Edges)
		{
			if (!edge.A.Visible || !edge.B.Visible)
				continue;
			canvas.Children.Add(new System.Windows.Shapes.Line
			{
				X1 = edge.A.X, Y1 = edge.A.Y, X2 = edge.B.X, Y2 = edge.B.Y,
				StrokeThickness = 1, Stroke = borderBrush,
			});
		}
		foreach (var node in nodes)
		{
			bool isMachine = node == machine;
			bool isCluster = node.Kind == NodeKind.Cluster;
			System.Windows.Media.Brush accent = node.Health switch
			{
				HealthState.Critical => (System.Windows.Media.Brush)FindResource("Error"),
				HealthState.Warning => (System.Windows.Media.Brush)FindResource("Warning"),
				_ => (System.Windows.Media.Brush)FindResource(isMachine ? "Accent" : isCluster ? "Accent2" : "BorderStrong"),
			};
			var label = new System.Windows.Controls.TextBlock
			{
				Text = isCluster ? (node.IsCollapsed ? "▸ " : "▾ ") + node.Label : node.Label,
				Foreground = (System.Windows.Media.Brush)FindResource("TextPrimary"),
				FontSize = isMachine ? 12 : isCluster ? 11 : 10.5,
				FontWeight = (isMachine || isCluster) ? FontWeights.SemiBold : FontWeights.Normal,
			};
			var box = new System.Windows.Controls.Border
			{
				Background = (System.Windows.Media.Brush)FindResource(isMachine || isCluster ? "BgElevated" : "BgCard"),
				BorderBrush = accent,
				BorderThickness = new Thickness(isMachine || isCluster ? 2 : 1),
				CornerRadius = new CornerRadius(isMachine ? 6 : isCluster ? 4 : 11),
				Padding = new Thickness(isCluster ? 10 : 8, isCluster ? 5 : 4, isCluster ? 10 : 8, isCluster ? 5 : 4),
				Cursor = System.Windows.Input.Cursors.Hand,
				Tag = node,
				Child = label,
			};
			box.MouseLeftButtonUp += OnEmbeddedNodeClick;
			box.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
			System.Windows.Controls.Canvas.SetLeft(box, node.X - box.DesiredSize.Width / 2);
			System.Windows.Controls.Canvas.SetTop(box, node.Y - box.DesiredSize.Height / 2);
			canvas.Children.Add(box);
		}
	}

	private void OnEmbeddedNodeClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
	{
		if (sender is System.Windows.Controls.Border b && b.Tag is GraphNode node)
		{
			// Clicking a category hub expands/collapses it in place.
			if (node.Kind == NodeKind.Cluster && _embeddedGraphModel != null)
			{
				node.IsCollapsed = !node.IsCollapsed;
				_embeddedGraphModel.ApplyCollapseState();
				RenderEmbeddedGraph();
				UpdateEmbeddedGraphStatus();
				return;
			}
			var sb = new System.Text.StringBuilder();
			sb.Append(node.Label).Append("  (").Append(node.Kind).Append(')');
			if (node.Health != HealthState.Normal)
				sb.Append("  ·  ").Append(node.Health);
			foreach (var kv in node.Details)
				sb.Append("      ").Append(kv.Key).Append(": ").Append(kv.Value);
			EmbeddedGraphDetails.Text = sb.ToString();
		}
	}

	private async void OnGraphActionRequested(object? sender, Views.NodeActionRequest req)
	{
		var registry = App.Services.GetRequiredService<ActionRegistry>();
		var action = registry.All.FirstOrDefault(a => a.Id == req.ActionId);
		if (action == null)
		{
			MessageBox.Show("Action not found: " + req.ActionId, "Graph action", MessageBoxButton.OK, MessageBoxImage.Warning);
			return;
		}
		// Set the target + any known parameter, then run via the main VM so output/audit flow normally.
		Vm.TargetComputer = req.Target;
		var parameters = new Dictionary<string, object?>();
		if (!string.IsNullOrEmpty(req.ServiceName))
			parameters["ServiceName"] = req.ServiceName;
		await Vm.RunActionFromExternalAsync(action, parameters);
	}

	private void OnExportMenu(object sender, RoutedEventArgs e)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_0017: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Expected O, but got Unknown
		//IL_0030: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Expected O, but got Unknown
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Unknown result type (might be due to invalid IL or missing references)
		//IL_004c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0058: Expected O, but got Unknown
		//IL_0060: Unknown result type (might be due to invalid IL or missing references)
		//IL_006a: Expected O, but got Unknown
		//IL_006a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0077: Unknown result type (might be due to invalid IL or missing references)
		//IL_007d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0087: Expected O, but got Unknown
		//IL_0088: Unknown result type (might be due to invalid IL or missing references)
		//IL_008d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0099: Expected O, but got Unknown
		//IL_00a1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ab: Expected O, but got Unknown
		//IL_00ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ca: Expected O, but got Unknown
		//IL_00d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00dd: Expected O, but got Unknown
		//IL_00dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_00eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fb: Expected O, but got Unknown
		//IL_00fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0101: Unknown result type (might be due to invalid IL or missing references)
		//IL_010e: Expected O, but got Unknown
		//IL_0117: Unknown result type (might be due to invalid IL or missing references)
		//IL_0121: Expected O, but got Unknown
		//IL_0121: Unknown result type (might be due to invalid IL or missing references)
		//IL_012f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0134: Unknown result type (might be due to invalid IL or missing references)
		//IL_0141: Expected O, but got Unknown
		//IL_014a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0154: Expected O, but got Unknown
		//IL_0154: Unknown result type (might be due to invalid IL or missing references)
		//IL_0162: Unknown result type (might be due to invalid IL or missing references)
		//IL_0168: Unknown result type (might be due to invalid IL or missing references)
		//IL_0172: Expected O, but got Unknown
		//IL_0173: Unknown result type (might be due to invalid IL or missing references)
		//IL_0178: Unknown result type (might be due to invalid IL or missing references)
		//IL_0185: Expected O, but got Unknown
		//IL_018e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0198: Expected O, but got Unknown
		//IL_0198: Unknown result type (might be due to invalid IL or missing references)
		Button val = (Button)((sender is Button) ? sender : null);
		if (val != null)
		{
			ContextMenu val2 = new ContextMenu
			{
				PlacementTarget = (UIElement)(object)val
			};
			MenuItem val3 = new MenuItem
			{
				Header = "Output to .txt..."
			};
			val3.Click += (RoutedEventHandler)delegate
			{
				ExportOutput("txt");
			};
			((ItemsControl)val2).Items.Add((object)val3);
			MenuItem val4 = new MenuItem
			{
				Header = "Output to .csv..."
			};
			val4.Click += (RoutedEventHandler)delegate
			{
				ExportOutput("csv");
			};
			((ItemsControl)val2).Items.Add((object)val4);
			((ItemsControl)val2).Items.Add((object)new Separator());
			MenuItem val5 = new MenuItem
			{
				Header = "Audit log to .csv (full)..."
			};
			val5.Click += (RoutedEventHandler)async delegate
			{
				await ExportAudit(null);
			};
			((ItemsControl)val2).Items.Add((object)val5);
			MenuItem val6 = new MenuItem
			{
				Header = "Audit log to .csv (last 30 days)..."
			};
			val6.Click += (RoutedEventHandler)async delegate
			{
				await ExportAudit(DateTimeOffset.UtcNow.AddDays(-30.0));
			};
			((ItemsControl)val2).Items.Add((object)val6);
			((ItemsControl)val2).Items.Add((object)new Separator());
			MenuItem val7 = new MenuItem
			{
				Header = "Session report (markdown)..."
			};
			val7.Click += (RoutedEventHandler)async delegate
			{
				await ExportSessionReport();
			};
			((ItemsControl)val2).Items.Add((object)val7);
			MenuItem val8 = new MenuItem
			{
				Header = "Diagnostic bundle (.zip — for support)..."
			};
			val8.Click += (RoutedEventHandler)delegate
			{
				ExportDiagnosticBundle();
			};
			((ItemsControl)val2).Items.Add((object)val8);
			((ItemsControl)val2).Items.Add((object)new Separator());
			MenuItem val9 = new MenuItem
			{
				Header = "Archive audit log + start fresh chain..."
			};
			val9.Click += (RoutedEventHandler)async delegate
			{
				await ArchiveAuditLog();
			};
			((ItemsControl)val2).Items.Add((object)val9);
			val2.IsOpen = true;
		}
	}

	private async Task ExportSessionReport()
	{
		SaveFileDialog dlg = new SaveFileDialog
		{
			FileName = $"fstoolkit-session-{DateTime.Now:yyyyMMdd-HHmmss}.md",
			Filter = "Markdown|*.md"
		};
		if (!((CommonDialog)dlg).ShowDialog((Window)(object)this).GetValueOrDefault())
		{
			return;
		}
		try
		{
			int value = await ExportService.ExportSessionReportAsync(Vm.CurrentSessionId, ((FileDialog)dlg).FileName, Environment.UserName, Vm.TargetComputer);
			MessageBox.Show($"Wrote {value} action(s) to:\n{((FileDialog)dlg).FileName}\n\nA session covers everything you ran since the last target change. Paste the markdown into ServiceNow / Jira work notes for a clean ticket trail.", "Session report ready", (MessageBoxButton)0, (MessageBoxImage)64);
		}
		catch (Exception ex)
		{
			MessageBox.Show(ex.Message, "Session report failed", (MessageBoxButton)0, (MessageBoxImage)16);
		}
	}

	private async Task ArchiveAuditLog()
	{
		if ((int)MessageBox.Show("This rotates the live audit chain:\n\n  1. The current audit.db is moved to an archive file you choose.\n  2. A brand-new empty audit.db is created in its place.\n  3. The new chain starts fresh; the archive remains a complete, verifiable record.\n\nUse for monthly/yearly compliance rotation. Not reversible — pick a path that survives.", "Archive audit log", (MessageBoxButton)1, (MessageBoxImage)48) != 1)
		{
			return;
		}
		SaveFileDialog dlg = new SaveFileDialog
		{
			FileName = $"audit-archive-{DateTime.Now:yyyyMMdd-HHmmss}.db",
			Filter = "SQLite database|*.db"
		};
		if (!((CommonDialog)dlg).ShowDialog((Window)(object)this).GetValueOrDefault())
		{
			return;
		}
		try
		{
			AuditLogger audit = App.Services.GetRequiredService<AuditLogger>();
			await audit.ArchiveAndRotateAsync(((FileDialog)dlg).FileName);
			MessageBox.Show("Audit log archived to:\n" + ((FileDialog)dlg).FileName + "\n\nLive audit DB has been re-initialized at:\n" + audit.DbPath, "Archive complete", (MessageBoxButton)0, (MessageBoxImage)64);
		}
		catch (Exception ex)
		{
			MessageBox.Show(ex.Message, "Archive failed", (MessageBoxButton)0, (MessageBoxImage)16);
		}
	}

	private void ExportDiagnosticBundle()
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Expected O, but got Unknown
		//IL_009d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0088: Unknown result type (might be due to invalid IL or missing references)
		SaveFileDialog val = new SaveFileDialog
		{
			FileName = $"fstoolkit-diag-{DateTime.Now:yyyyMMdd-HHmmss}.zip",
			Filter = "Zip archive|*.zip"
		};
		if (!((CommonDialog)val).ShowDialog((Window)(object)this).GetValueOrDefault())
		{
			return;
		}
		try
		{
			string text = ExportService.CollectDiagnosticBundle(((FileDialog)val).FileName);
			MessageBox.Show("Diagnostic bundle written to:\n" + text + "\n\nIncludes: Serilog files, audit.db snapshot, settings.json, environment snapshot.\nSafe to email/share — password-kind parameters are redacted at audit-write time.", "Bundle ready", (MessageBoxButton)0, (MessageBoxImage)64);
		}
		catch (Exception ex)
		{
			MessageBox.Show(ex.Message, "Bundle failed", (MessageBoxButton)0, (MessageBoxImage)16);
		}
	}

	private void ExportOutput(string ext)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_004d: Unknown result type (might be due to invalid IL or missing references)
		//IL_006d: Expected O, but got Unknown
		//IL_00d2: Unknown result type (might be due to invalid IL or missing references)
		SaveFileDialog val = new SaveFileDialog
		{
			FileName = $"fstoolkit-output-{DateTime.Now:yyyyMMdd-HHmmss}.{ext}",
			Filter = ((ext == "txt") ? "Text|*.txt" : "CSV|*.csv")
		};
		if (((CommonDialog)val).ShowDialog((Window)(object)this).GetValueOrDefault())
		{
			if (ext == "txt")
			{
				ExportService.ExportOutputToText(Vm.OutputLog, ((FileDialog)val).FileName);
			}
			else
			{
				ExportService.ExportOutputToCsv(Vm.OutputLog, ((FileDialog)val).FileName);
			}
			MessageBox.Show("Exported to " + ((FileDialog)val).FileName, "Export complete", (MessageBoxButton)0, (MessageBoxImage)64);
		}
	}

	private async Task ExportAudit(DateTimeOffset? since)
	{
		SaveFileDialog dlg = new SaveFileDialog
		{
			FileName = $"fstoolkit-audit-{DateTime.Now:yyyyMMdd}.csv",
			Filter = "CSV|*.csv"
		};
		if (!((CommonDialog)dlg).ShowDialog((Window)(object)this).GetValueOrDefault())
		{
			return;
		}
		try
		{
			await ExportService.ExportAuditLogAsync(((FileDialog)dlg).FileName, since);
			MessageBox.Show("Audit log exported to " + ((FileDialog)dlg).FileName, "Export complete", (MessageBoxButton)0, (MessageBoxImage)64);
		}
		catch (Exception ex)
		{
			MessageBox.Show(ex.Message, "Export failed", (MessageBoxButton)0, (MessageBoxImage)16);
		}
	}

}
