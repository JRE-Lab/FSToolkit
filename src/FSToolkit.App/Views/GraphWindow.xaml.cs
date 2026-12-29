using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using FSToolkit.App.Services;
using FSToolkit.Core;
using FSToolkit.Core.Actions;
using FSToolkit.Core.PowerShell;

namespace FSToolkit.App.Views;

public partial class GraphWindow : Window
{
    private readonly PowerShellHost _ps;
    private readonly ActionRegistry? _registry;
    private readonly ActionOrchestrator? _orchestrator;
    private string _target;
    private GraphModel _model = new();

    private readonly Dictionary<int, Border> _nodeVisuals = new();
    private readonly List<Line> _edgeVisuals = new();
    private DispatcherTimer? _layoutTimer;
    private int _layoutTicks;

    // interaction state
    private bool _isPanning;
    private Point _panStart;
    private Matrix _matrixStart;
    private GraphNode? _draggingNode;
    private Point _dragStart;
    private GraphNode? _selectedNode;

    // monitoring / drill-down state
    private DispatcherTimer? _monitorTimer;
    private bool _monitoring;
    private GraphModel? _fullModel;   // saved when drilled into a sub-graph
    private string? _drillLabel;

    public GraphWindow(PowerShellHost ps, string target, ActionRegistry? registry = null, ActionOrchestrator? orchestrator = null)
    {
        InitializeComponent();
        _ps = ps;
        _target = target;
        _registry = registry;
        _orchestrator = orchestrator;
        TargetLabel.Text = target;
        if (SampleData.IsSample(target))
        {
            TargetLabel.Text = target + " (sample data)";
            ScanBtn.IsEnabled = false;
            AllActionsBtn.IsEnabled = false;
        }
        BuildLegend();
        Loaded += async (_, _) => await LoadAsync();
    }

    // Sample mode shows made-up data, so nothing in this window may run a command.
    private bool BlockedInSampleMode()
    {
        if (!SampleData.IsSample(_target)) return false;
        StatusLabel.Text = "Sample data: actions are turned off";
        return true;
    }

    private async Task LoadAsync()
    {
        StatusLabel.Text = "Collecting…";
        var progress = new Progress<ActionOutput>(_ => { });
        try
        {
            _model = await new GraphDataService(_ps).CollectAsync(_target, progress, CancellationToken.None);
            StatusLabel.Text = $"{_model.Nodes.Count} nodes · {_model.Edges.Count} links";
            SeedLayout();
            RenderGraph();
            StartLayout();
            if (SampleData.IsSample(_target))
                ShowDetails(_model.Nodes.First(n => n.Kind == NodeKind.Service && n.Health == HealthState.Critical));
        }
        catch (Exception ex)
        {
            StatusLabel.Text = "Error: " + ex.Message;
        }
    }

    // ---- Layout ----
    private void SeedLayout()
    {
        var rnd = new Random(42);
        double cx = 400, cy = 350;
        foreach (var n in _model.Nodes)
        {
            if (n.Kind == NodeKind.Machine)
            {
                n.X = cx; n.Y = cy; n.Pinned = true;
            }
            else
            {
                double ang = rnd.NextDouble() * Math.PI * 2;
                double r = 120 + rnd.NextDouble() * 220;
                n.X = cx + Math.Cos(ang) * r;
                n.Y = cy + Math.Sin(ang) * r;
            }
        }
    }

    private void StartLayout()
    {
        int nodeCount = _model.Nodes.Count(n => n.Visible);

        // For large graphs (e.g. after a subnet scan adds 100s of neighbor nodes), the O(n^2)
        // force solver is too slow. Place everything with a fast deterministic layout instead and
        // skip the physics animation entirely.
        if (nodeCount > 120)
        {
            DeterministicLayout();
            UpdatePositions();
            Dispatcher.BeginInvoke(new Action(FitToView), DispatcherPriority.Loaded);
            return;
        }

        // Scale the animation length to the graph size: small graphs settle fast, so don't burn
        // 400 ticks on them. Medium graphs get more.
        int maxTicks = nodeCount <= 40 ? 180 : 300;
        _layoutTicks = 0;
        _layoutTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _layoutTimer.Tick += (_, _) =>
        {
            StepLayout();
            UpdatePositions();
            _layoutTicks++;
            if (_layoutTicks > maxTicks) { _layoutTimer!.Stop(); FitToView(); }
        };
        _layoutTimer.Start();
        Dispatcher.BeginInvoke(new Action(FitToView), DispatcherPriority.Loaded);
    }

    // Fast O(n) layout: center node in the middle, everything else on concentric rings grouped by
    // their parent cluster. No physics — instant, used for large (scan) graphs.
    private void DeterministicLayout()
    {
        double cx = 600, cy = 450;
        var center = _model.Nodes.FirstOrDefault(n => n.Kind == NodeKind.Machine) ?? _model.Nodes.FirstOrDefault();
        if (center == null) return;
        center.X = cx; center.Y = cy;

        // Group the rest by their kind so similar nodes ring together.
        var others = _model.Nodes.Where(n => n.Visible && !ReferenceEquals(n, center)).ToList();
        if (others.Count == 0) return;

        // Multiple rings if there are many nodes.
        int perRing = Math.Max(18, (int)Math.Ceiling(Math.Sqrt(others.Count) * 3));
        double baseRadius = 200;
        double ringGap = 150;
        for (int i = 0; i < others.Count; i++)
        {
            int ring = i / perRing;
            int idxInRing = i % perRing;
            int countInRing = Math.Min(perRing, others.Count - ring * perRing);
            double radius = baseRadius + ring * ringGap;
            double angle = (2 * Math.PI * idxInRing) / countInRing;
            others[i].X = cx + radius * Math.Cos(angle);
            others[i].Y = cy + radius * Math.Sin(angle);
            others[i].VX = 0; others[i].VY = 0;
        }
    }

    // Simple force-directed solver: repulsion between all nodes, spring attraction along edges.
    private void StepLayout()
    {
        const double repulsion = 9000;
        const double spring = 0.02;
        const double springLen = 130;
        const double damping = 0.85;

        foreach (var a in _model.Nodes)
        {
            if (!a.Visible || a.Pinned || ReferenceEquals(a, _draggingNode)) continue;
            double fx = 0, fy = 0;
            foreach (var b in _model.Nodes)
            {
                if (ReferenceEquals(a, b) || !b.Visible) continue;
                double dx = a.X - b.X, dy = a.Y - b.Y;
                double d2 = dx * dx + dy * dy + 0.01;
                double d = Math.Sqrt(d2);
                double f = repulsion / d2;
                fx += (dx / d) * f;
                fy += (dy / d) * f;
            }
            a.VX = (a.VX + fx) * damping;
            a.VY = (a.VY + fy) * damping;
        }

        foreach (var e in _model.Edges)
        {
            if (!e.A.Visible || !e.B.Visible) continue;
            double dx = e.B.X - e.A.X, dy = e.B.Y - e.A.Y;
            double d = Math.Sqrt(dx * dx + dy * dy) + 0.01;
            double f = (d - springLen) * spring;
            double ux = dx / d, uy = dy / d;
            if (!e.A.Pinned && !ReferenceEquals(e.A, _draggingNode)) { e.A.VX += ux * f; e.A.VY += uy * f; }
            if (!e.B.Pinned && !ReferenceEquals(e.B, _draggingNode)) { e.B.VX -= ux * f; e.B.VY -= uy * f; }
        }

        foreach (var n in _model.Nodes)
        {
            if (!n.Visible || n.Pinned || ReferenceEquals(n, _draggingNode)) continue;
            n.X += n.VX;
            n.Y += n.VY;
        }
    }

    // ---- Rendering ----
    private static Brush KindBrush(NodeKind k) => k switch
    {
        NodeKind.Machine => new SolidColorBrush(Color.FromRgb(0x00, 0xE5, 0xC7)),
        NodeKind.Adapter => new SolidColorBrush(Color.FromRgb(0x7B, 0x5C, 0xFF)),
        NodeKind.Gateway => new SolidColorBrush(Color.FromRgb(0xFF, 0x4D, 0x9D)),
        NodeKind.Dns => new SolidColorBrush(Color.FromRgb(0x4D, 0x9D, 0xFF)),
        NodeKind.Connection => new SolidColorBrush(Color.FromRgb(0xFF, 0xB1, 0x4D)),
        NodeKind.Usb => new SolidColorBrush(Color.FromRgb(0x2B, 0xE0, 0x8B)),
        NodeKind.Disk => new SolidColorBrush(Color.FromRgb(0x9E, 0xA8, 0xC4)),
        NodeKind.Mapped => new SolidColorBrush(Color.FromRgb(0xC9, 0x7B, 0xFF)),
        NodeKind.User => new SolidColorBrush(Color.FromRgb(0xFF, 0xE0, 0x6B)),
        NodeKind.Printer => new SolidColorBrush(Color.FromRgb(0x5C, 0xD0, 0xFF)),
        NodeKind.Service => new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x5C)),
        NodeKind.Admin => new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0xA8)),
        NodeKind.Neighbor => new SolidColorBrush(Color.FromRgb(0x8A, 0xD0, 0xA8)),
        NodeKind.Task => new SolidColorBrush(Color.FromRgb(0xD0, 0xA8, 0x5C)),
        NodeKind.Port => new SolidColorBrush(Color.FromRgb(0x6B, 0xC4, 0xD0)),
        NodeKind.Software => new SolidColorBrush(Color.FromRgb(0xA8, 0x8A, 0xFF)),
        NodeKind.Cert => new SolidColorBrush(Color.FromRgb(0xFF, 0xD0, 0x6B)),
        NodeKind.Update => new SolidColorBrush(Color.FromRgb(0x5C, 0xB8, 0xFF)),
        NodeKind.Hardware => new SolidColorBrush(Color.FromRgb(0xB0, 0xB8, 0xC8)),
        NodeKind.Cluster => new SolidColorBrush(Color.FromRgb(0xB8, 0xC4, 0xE0)),
        _ => Brushes.Gray,
    };

    private static Brush HealthBrush(HealthState h) => h switch
    {
        HealthState.Critical => new SolidColorBrush(Color.FromRgb(0xFF, 0x3B, 0x6B)),
        HealthState.Warning => new SolidColorBrush(Color.FromRgb(0xFF, 0xB1, 0x4D)),
        _ => Brushes.Transparent,
    };

    private static string KindLabel(NodeKind k) => k switch
    {
        NodeKind.Machine => "Machine",
        NodeKind.Adapter => "Network adapter",
        NodeKind.Gateway => "Gateway",
        NodeKind.Dns => "DNS server",
        NodeKind.Connection => "Active connection",
        NodeKind.Usb => "USB device",
        NodeKind.Disk => "Local disk",
        NodeKind.Mapped => "Mapped drive",
        NodeKind.User => "User session",
        NodeKind.Printer => "Printer",
        NodeKind.Service => "Stopped service",
        NodeKind.Admin => "Local administrator",
        NodeKind.Neighbor => "LAN neighbor",
        NodeKind.Task => "Scheduled task",
        NodeKind.Port => "Listening port",
        NodeKind.Software => "Key software",
        NodeKind.Cert => "Certificate",
        NodeKind.Update => "Pending update",
        NodeKind.Hardware => "Hardware",
        NodeKind.Cluster => "Category",
        _ => k.ToString(),
    };

    private void RenderGraph()
    {
        GraphCanvas.Children.Clear();
        _nodeVisuals.Clear();
        _edgeVisuals.Clear();
        _model.ApplyCollapseState();

        foreach (var e in _model.Edges)
        {
            // Hide edges touching a hidden node.
            bool vis = e.A.Visible && e.B.Visible;
            var line = new Line
            {
                Stroke = new SolidColorBrush(Color.FromArgb(0x55, 0x9E, 0xA8, 0xC4)),
                StrokeThickness = 1.2,
                Visibility = vis ? Visibility.Visible : Visibility.Collapsed,
            };
            GraphCanvas.Children.Add(line);
            _edgeVisuals.Add(line);
        }

        foreach (var n in _model.Nodes)
        {
            if (!n.Visible) { continue; }
            bool isMachine = n.Kind == NodeKind.Machine;
            bool isCluster = n.Kind == NodeKind.Cluster;

            var dot = new Ellipse
            {
                Width = isMachine ? 20 : isCluster ? 16 : 13,
                Height = isMachine ? 20 : isCluster ? 16 : 13,
                Fill = KindBrush(n.Kind),
                Stroke = Brushes.Black,
                StrokeThickness = 1,
            };
            var label = new TextBlock
            {
                Text = isCluster && n.IsCollapsed ? "▸ " + n.Label : isCluster ? "▾ " + n.Label : n.Label,
                Foreground = (Brush)FindResource("TextPrimary"),
                FontSize = isMachine ? 13 : 11,
                FontWeight = (isMachine || isCluster) ? FontWeights.Bold : FontWeights.Normal,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 200,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(dot);
            sp.Children.Add(label);

            // Health border overrides kind border when not normal.
            Brush borderBrush = n.Health != HealthState.Normal ? HealthBrush(n.Health) : KindBrush(n.Kind);
            double borderThick = n.Health != HealthState.Normal ? 2 : (isMachine || isCluster ? 2 : 1);

            var border = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(isCluster ? (byte)0xE0 : (byte)0xCC, 0x15, 0x1A, 0x2B)),
                BorderBrush = borderBrush,
                BorderThickness = new Thickness(borderThick),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(8, 4, 10, 4),
                Child = sp,
                Cursor = Cursors.Hand,
                Tag = n,
            };
            if (n.Health == HealthState.Critical)
                border.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0xFF, 0x3B, 0x6B), BlurRadius = 12, ShadowDepth = 0, Opacity = 0.6 };

            border.MouseLeftButtonDown += OnNodeMouseDown;
            border.MouseRightButtonDown += OnNodeRightClick;
            GraphCanvas.Children.Add(border);
            _nodeVisuals[n.Id] = border;
        }
        UpdatePositions();
        ApplyFilter();
    }

    private void UpdatePositions()
    {
        for (int i = 0; i < _model.Edges.Count && i < _edgeVisuals.Count; i++)
        {
            var e = _model.Edges[i];
            var line = _edgeVisuals[i];
            line.X1 = e.A.X; line.Y1 = e.A.Y;
            line.X2 = e.B.X; line.Y2 = e.B.Y;
        }
        foreach (var n in _model.Nodes)
        {
            if (_nodeVisuals.TryGetValue(n.Id, out var b))
            {
                b.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(b, n.X - b.DesiredSize.Width / 2);
                Canvas.SetTop(b, n.Y - b.DesiredSize.Height / 2);
            }
        }
    }

    // ---- Interaction ----
    private void OnNodeMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is Border b && b.Tag is GraphNode n)
        {
            // Clicking a cluster hub toggles collapse/expand; double-click drills into a sub-graph.
            if (n.Kind == NodeKind.Cluster)
            {
                if (e.ClickCount == 2)
                {
                    DrillInto(n);
                    e.Handled = true;
                    return;
                }
                n.IsCollapsed = !n.IsCollapsed;
                ShowDetails(n);
                RenderGraph();
                StartLayout();
                e.Handled = true;
                return;
            }
            _draggingNode = n;
            _dragStart = e.GetPosition(GraphCanvas);
            ShowDetails(n);
            GraphCanvas.CaptureMouse();
            e.Handled = true;
        }
    }

    private void OnNodeRightClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border b || b.Tag is not GraphNode n) return;
        ShowDetails(n);

        var menu = new ContextMenu();

        // Copy label
        var copy = new MenuItem { Header = "Copy label" };
        copy.Click += (_, _) => { try { Clipboard.SetText(n.Label); } catch { } };
        menu.Items.Add(copy);

        // Copy key detail (first detail value) for convenience
        if (n.Details.Count > 0)
        {
            var first = n.Details.First();
            var copyVal = new MenuItem { Header = $"Copy {first.Key.ToLowerInvariant()}" };
            copyVal.Click += (_, _) => { try { Clipboard.SetText(first.Value); } catch { } };
            menu.Items.Add(copyVal);
        }

        // Cluster expand/collapse
        if (n.Kind == NodeKind.Cluster)
        {
            menu.Items.Add(new Separator());
            var toggle = new MenuItem { Header = n.IsCollapsed ? "Expand" : "Collapse" };
            toggle.Click += (_, _) => { n.IsCollapsed = !n.IsCollapsed; RenderGraph(); StartLayout(); };
            menu.Items.Add(toggle);
        }

        // Action wired to this node (e.g. restart a stopped service)
        if (!string.IsNullOrEmpty(n.ActionId) && !string.IsNullOrEmpty(n.ActionVerb))
        {
            menu.Items.Add(new Separator());
            var act = new MenuItem { Header = n.ActionVerb };
            act.Click += (_, _) => RunNodeAction(n);
            menu.Items.Add(act);
        }

        // Special: service node → also offer restart even if verb wasn't set, using its short name
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void RunNodeAction(GraphNode n)
    {
        if (string.IsNullOrEmpty(n.ActionId)) return;
        string? serviceName = n.Details.TryGetValue("Service", out var s) ? s : null;
        // Run inline through the new path (confirmation handled there).
        RequestActionInline(n.ActionId!, serviceName != null ? "ServiceName" : "", serviceName ?? "", n.ActionVerb ?? n.Label);
    }

    // Event the MainWindow subscribes to, so the graph can trigger real actions through the orchestrator.
    public event EventHandler<NodeActionRequest>? ActionRequested;

    private void OnCanvasMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_draggingNode != null) return;
        _isPanning = true;
        _panStart = e.GetPosition(this);
        _matrixStart = ViewTransform.Matrix;
        GraphCanvas.CaptureMouse();
    }

    private void OnCanvasMouseMove(object sender, MouseEventArgs e)
    {
        if (_draggingNode != null)
        {
            var p = e.GetPosition(GraphCanvas);
            _draggingNode.X = p.X;
            _draggingNode.Y = p.Y;
            _draggingNode.VX = 0; _draggingNode.VY = 0;
            UpdatePositions();
        }
        else if (_isPanning)
        {
            var p = e.GetPosition(this);
            var m = _matrixStart;
            m.Translate(p.X - _panStart.X, p.Y - _panStart.Y);
            ViewTransform.Matrix = m;
        }
    }

    private void OnCanvasMouseUp(object sender, MouseButtonEventArgs e)
    {
        _draggingNode = null;
        _isPanning = false;
        GraphCanvas.ReleaseMouseCapture();
    }

    private void OnCanvasWheel(object sender, MouseWheelEventArgs e)
    {
        double scale = e.Delta > 0 ? 1.1 : 1 / 1.1;
        var pos = e.GetPosition(GraphCanvas);
        var m = ViewTransform.Matrix;
        m.ScaleAtPrepend(scale, scale, pos.X, pos.Y);
        ViewTransform.Matrix = m;
    }

    private void ShowDetails(GraphNode n)
    {
        _selectedNode = n;
        DetailsPanel.Children.Clear();
        DetailsPanel.Children.Add(new TextBlock
        {
            Text = n.Label,
            Foreground = (Brush)FindResource("TextPrimary"),
            FontSize = 15,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 2),
        });
        DetailsPanel.Children.Add(new TextBlock
        {
            Text = KindLabel(n.Kind),
            Foreground = KindBrush(n.Kind),
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 10),
        });

        // Health banner if not normal.
        if (n.Health != HealthState.Normal)
        {
            DetailsPanel.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0x33, n.Health == HealthState.Critical ? (byte)0xFF : (byte)0xFF, n.Health == HealthState.Critical ? (byte)0x3B : (byte)0xB1, n.Health == HealthState.Critical ? (byte)0x6B : (byte)0x4D)),
                BorderBrush = HealthBrush(n.Health),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(0, 0, 0, 10),
                Child = new TextBlock
                {
                    Text = n.Health == HealthState.Critical ? "⚠ CRITICAL" : "⚠ WARNING",
                    Foreground = HealthBrush(n.Health),
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                },
            });
        }

        foreach (var kv in n.Details)
        {
            if (string.IsNullOrWhiteSpace(kv.Value)) continue;
            var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            sp.Children.Add(new TextBlock
            {
                Text = kv.Key.ToUpperInvariant(),
                Foreground = (Brush)FindResource("TextTertiary"),
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
            });
            sp.Children.Add(new TextBlock
            {
                Text = kv.Value,
                Foreground = (Brush)FindResource("TextPrimary"),
                FontSize = 12,
                FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
                TextWrapping = TextWrapping.Wrap,
            });
            DetailsPanel.Children.Add(sp);
        }

        // --- "More info" button: fetch deeper live detail for this node on demand. ---
        var moreActions = GetNodeActions(n);
        if (NodeSupportsLiveDetail(n))
        {
            var moreBtn = new Button
            {
                Content = "↻ Fetch live details",
                Margin = new Thickness(0, 6, 0, 0),
                Padding = new Thickness(8, 4, 8, 4),
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            moreBtn.Click += async (_, _) => await FetchLiveDetailAsync(n);
            DetailsPanel.Children.Add(moreBtn);
        }

        // --- Actions: node-relevant quick actions + the full categorized palette (all 94),
        //     all running INLINE (results appear in the panel below, no leaving the graph). ---
        AppendActionPalette(n, moreActions);
    }

    private static bool NodeSupportsLiveDetail(GraphNode n) => n.Kind switch
    {
        NodeKind.Service or NodeKind.Connection or NodeKind.Disk or NodeKind.Neighbor or NodeKind.User => true,
        _ => false,
    };

    // Map a node to the actions a tech would run on it. Tuple: (button label, action id, param name, param value).
    private static List<(string label, string actionId, string paramName, string paramValue)> GetNodeActions(GraphNode n)
    {
        var list = new List<(string, string, string, string)>();
        string detail(string k) => n.Details.TryGetValue(k, out var v) ? v : "";

        switch (n.Kind)
        {
            case NodeKind.Machine:
                list.Add(("System info", "diag.system-info", "", ""));
                list.Add(("Network info", "diag.network-info", "", ""));
                list.Add(("Pending updates", "diag.pending-updates", "", ""));
                list.Add(("Recent error events", "tech.show-eventlog", "", ""));
                list.Add(("Generate full report", "tech.generate-computer-report", "", ""));
                list.Add(("Disk cleanup (advanced)", "maint.disk-cleanup-advanced", "", ""));
                list.Add(("Repair WMI", "tech.repair-wmi", "", ""));
                list.Add(("SCCM client actions", "tech.sccm-options", "", ""));
                list.Add(("Restart workstation", "tech.restart-workstation", "", ""));
                break;
            case NodeKind.Service:
                list.Add(("Start this service", "__local.start-service", "svc", detail("Service")));
                list.Add(("Restart this service", "process.restart-service", "ServiceName", detail("Service")));
                list.Add(("Stop this service", "process.stop-service", "ServiceName", detail("Service")));
                list.Add(("Set to Automatic", "__local.set-auto", "svc", detail("Service")));
                list.Add(("View recent events", "__local.service-events", "svc", detail("Service")));
                break;
            case NodeKind.User:
                string userName = detail("User");
                list.Add(("Log off this user", "tech.logoff-user", "UserName", userName));
                list.Add(("Lock session (switch user)", "tech.switch-user", "UserName", userName));
                list.Add(("AD group membership", "diag.user-ad-groups", "UserName", userName));
                list.Add(("Contact info", "diag.user-contact-info", "UserName", userName));
                break;
            case NodeKind.Disk:
                list.Add(("Disk usage breakdown", "diag.disk-usage", "Path", detail("Drive")));
                list.Add(("Top programs by size", "diag.top-programs-by-size", "", ""));
                list.Add(("Targeted cleanup (temp)", "__local.disk-cleanup", "drive", detail("Drive")));
                list.Add(("Open in Explorer", "__local.open-explorer", "drive", detail("Drive")));
                break;
            case NodeKind.Printer:
                list.Add(("View print queue", "printer.queue", "", ""));
                list.Add(("Clear stuck jobs", "__local.clear-print-jobs", "printer", detail("Printer")));
                list.Add(("Print test page", "__local.test-page", "printer", detail("Printer")));
                list.Add(("Set as default", "__local.set-default-printer", "printer", detail("Printer")));
                list.Add(("Reset print spooler", "printer.reset-spooler", "", ""));
                list.Add(("Restart PrinterLogic", "printer.restart-printerlogic", "", ""));
                list.Add(("Remove this printer", "printer.remove", "PrinterNames", detail("Printer")));
                break;
            case NodeKind.Usb:
                list.Add(("Re-scan USB devices", "tech.id-usb-devices", "", ""));
                list.Add(("USB port fix", "maint.usb-port-fix", "", ""));
                break;
            case NodeKind.Connection:
            case NodeKind.Neighbor:
                string ipForAction = detail(n.Kind == NodeKind.Connection ? "Remote address" : "IP address");
                if (string.IsNullOrWhiteSpace(ipForAction)) ipForAction = n.Label;
                list.Add(("Ping", "diag.ping", "", ""));
                list.Add(("Trace route", "__local.traceroute", "ip", ipForAction));
                list.Add(("Scan common ports", "__local.portscan", "ip", ipForAction));
                list.Add(("Explore this host →", "__local.reroot", "ip", ipForAction));
                break;
            case NodeKind.Adapter:
                list.Add(("Network info", "diag.network-info", "", ""));
                list.Add(("Reset DHCP lease", "tech.network-reset-dhcp", "", ""));
                break;
            case NodeKind.Admin:
                list.Add(("Clear cached credentials", "tech.clear-credentials", "", ""));
                break;
            case NodeKind.Task:
                list.Add(("View autoruns", "tech.autoruns", "", ""));
                list.Add(("Run task now", "__local.run-task", "task", detail("Task")));
                break;
            case NodeKind.Update:
                list.Add(("List pending updates", "diag.pending-updates", "", ""));
                break;
            case NodeKind.Cluster:
                // Bulk action: restart all stopped services under this hub.
                if (n.Label.StartsWith("Stopped services"))
                    list.Add(("⟳ Restart ALL stopped services", "__local.restart-all-services", "", ""));
                break;
        }
        return list;
    }

    private void RequestAction(string actionId, string paramName, string paramValue, string label)
    {
        if (BlockedInSampleMode()) return;
        // __local.* are handled inside the graph window (network probes, re-root, quick ops),
        // not routed to the main orchestrator.
        if (actionId.StartsWith("__local."))
        {
            HandleLocalAction(actionId, paramValue, label);
            return;
        }

        bool readOnly = label.StartsWith("System") || label.StartsWith("Network info") || label.Contains("info")
            || label.StartsWith("View") || label.StartsWith("Ping") || label.Contains("breakdown")
            || label.Contains("membership") || label.Contains("Recent") || label.Contains("Top ") || label.Contains("usage")
            || label.StartsWith("List");
        if (!readOnly)
        {
            if (MessageBox.Show($"Run '{label}' on {_target}?", "Confirm action", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
        }
        ActionRequested?.Invoke(this, new NodeActionRequest(actionId, _target, string.IsNullOrEmpty(paramName) ? null : paramValue));
        StatusLabel.Text = $"Requested: {label}";
    }

    private async void HandleLocalAction(string actionId, string value, string label)
    {
        if (BlockedInSampleMode()) return;
        // Re-root: rebuild the entire graph centered on a different host.
        if (actionId == "__local.reroot")
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            if (MessageBox.Show($"Rebuild the graph centered on {value}?\n\nThis collects data from that host (requires admin/WinRM access to it).",
                "Explore host", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            _target = value;
            TargetLabel.Text = value;
            await LoadAsync();
            return;
        }

        // State-changing locals confirm first.
        bool readOnly = actionId is "__local.traceroute" or "__local.portscan" or "__local.service-events" or "__local.open-explorer";
        if (!readOnly && MessageBox.Show($"Run '{label}' on {_target}?", "Confirm action", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;

        StatusLabel.Text = $"Running: {label}…";
        try
        {
            string script = BuildLocalActionScript(actionId, value);
            if (string.IsNullOrEmpty(script)) { StatusLabel.Text = "Nothing to run"; return; }
            var progress = new Progress<ActionOutput>(_ => { });
            var results = await _ps.InvokeScriptAsync(script, null, progress, CancellationToken.None);

            // Show the result text in the details panel under the current selection.
            var sb = new System.Text.StringBuilder();
            foreach (var r in results)
            {
                if (r is System.Management.Automation.PSObject pso)
                {
                    if (pso.BaseObject is string s) sb.AppendLine(s);
                    else foreach (var p in pso.Properties) sb.AppendLine($"{p.Name}: {p.Value}");
                }
                else sb.AppendLine(r?.ToString());
            }
            ShowLocalResult(label, sb.ToString().Trim());
            StatusLabel.Text = $"{label} — done";
        }
        catch (Exception ex)
        {
            StatusLabel.Text = $"{label} failed: {ex.Message}";
        }
    }

    private void ShowLocalResult(string title, string body)
    {
        if (_selectedNode != null) ShowDetails(_selectedNode);
        var box = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xCC, 0x10, 0x16, 0x24)),
            BorderBrush = (Brush)FindResource("Accent"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(10),
            Margin = new Thickness(0, 12, 0, 0),
        };
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = title.ToUpperInvariant(), Foreground = (Brush)FindResource("Accent"), FontSize = 10, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
        stack.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(body) ? "(no output)" : body, Foreground = (Brush)FindResource("TextPrimary"), FontSize = 11, FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"), TextWrapping = TextWrapping.Wrap });
        box.Child = stack;
        DetailsPanel.Children.Add(box);
    }

    // ========================= PHASE 1: GRAPH-FIRST ENGINE =========================

    private async Task RunActionInlineAsync(IAction action, IReadOnlyDictionary<string, object?> parameters)
    {
        if (BlockedInSampleMode()) return;
        if (_orchestrator == null)
        {
            ActionRequested?.Invoke(this, new NodeActionRequest(action.Id, _target,
                parameters.TryGetValue("ServiceName", out var sv) ? sv?.ToString() : null));
            return;
        }
        if (action.RequiresConfirmation || action.IsSensitive)
        {
            if (MessageBox.Show($"Run '{action.DisplayName}' on {_target}?\n\n{action.Description}",
                "Confirm action", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;
        }
        ShowResultsHeader(action.DisplayName);
        AppendResultLine($"Running against {_target}…", isInfo: true);
        StatusLabel.Text = $"Running: {action.DisplayName}";

        var request = new FSToolkit.Core.InvocationRequest
        {
            Operator = Environment.UserName,
            Source = FSToolkit.Core.Audit.AuditSource.UI,
            TargetComputer = _target,
            Parameters = parameters,
        };
        var progress = new Progress<ActionOutput>(o =>
        {
            if (o.Kind == ActionOutputKind.Error) AppendResultLine(o.Text, isError: true);
            else if (o.Kind == ActionOutputKind.Warning) AppendResultLine(o.Text, isWarning: true);
            else if (o.Text.StartsWith("[") || o.Text.Length < 200) AppendResultLine(o.Text, isInfo: true);
        });
        try
        {
            var result = await _orchestrator.ExecuteAsync(action, request, progress, CancellationToken.None);
            RenderInlineResult(action, result);
            if (_selectedNode != null && !action.Id.StartsWith("diag."))
                await RefreshSelectedNodeStatusAsync();
            StatusLabel.Text = $"{action.DisplayName} — {result.Status}";
        }
        catch (Exception ex)
        {
            AppendResultLine("Failed: " + ex.Message, isError: true);
            StatusLabel.Text = $"{action.DisplayName} failed";
        }
    }

    private void RenderInlineResult(IAction action, FSToolkit.Core.Actions.ActionResult result)
    {
        AppendResultLine($"── {result.Status} ({result.Duration.TotalSeconds:0.0}s) ──", isInfo: true);
        if (!string.IsNullOrWhiteSpace(result.Summary)) AppendResultLine(result.Summary, isInfo: true);
        if (result.Data != null && result.Data.Count > 0)
        {
            int shown = 0;
            foreach (var row in result.Data)
            {
                if (shown++ >= 40) { AppendResultLine($"… {result.Data.Count - 40} more rows (full table in main window)", isInfo: true); break; }
                if (row is System.Management.Automation.PSObject pso)
                {
                    var parts = pso.Properties.Where(p => p.Value != null).Select(p => $"{p.Name}={p.Value}").Take(6);
                    AppendResultLine(string.Join("  ", parts));
                }
                else AppendResultLine(row?.ToString() ?? "");
            }
        }
        if (result.Error != null) AppendResultLine(result.Error.Message, isError: true);
    }

    private void ShowResultsHeader(string title)
    {
        ResultsContainer.Visibility = Visibility.Visible;
        ResultsTitle.Text = title.ToUpperInvariant();
        ResultsPanel.Children.Clear();
    }

    private void AppendResultLine(string text, bool isError = false, bool isWarning = false, bool isInfo = false)
    {
        var brush = isError ? new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x8B))
            : isWarning ? new SolidColorBrush(Color.FromRgb(0xFF, 0xC1, 0x4D))
            : isInfo ? (Brush)FindResource("TextSecondary")
            : (Brush)FindResource("TextPrimary");
        ResultsPanel.Children.Add(new TextBlock
        {
            Text = text, Foreground = brush, FontSize = 11,
            FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 2),
        });
    }

    private void OnCloseResults(object sender, RoutedEventArgs e) => ResultsContainer.Visibility = Visibility.Collapsed;

    private void OnAllActions(object sender, RoutedEventArgs e)
    {
        if (_registry == null) { StatusLabel.Text = "Action registry unavailable"; return; }
        var menu = new ContextMenu { MaxHeight = 600 };
        foreach (var category in _registry.Categories)
        {
            var catItem = new MenuItem { Header = category };
            foreach (var action in _registry.InCategory(category).OrderBy(a => a.DisplayName))
            {
                var mi = new MenuItem { Header = action.DisplayName, ToolTip = action.Description };
                var act = action;
                mi.Click += async (_, _) => await LaunchActionWithParamsAsync(act);
                catItem.Items.Add(mi);
            }
            menu.Items.Add(catItem);
        }
        // Anchor the menu to the button that opened it (Placement=Bottom) so it stays on-screen.
        // Without this it opened at the mouse point — and the details-panel button sits at the far
        // right edge, which clipped the flyout (left of the category names was cut off).
        if (sender is UIElement target)
        {
            menu.PlacementTarget = target;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        }
        menu.IsOpen = true;
    }

    private void AppendActionPalette(GraphNode n, List<(string label, string actionId, string paramName, string paramValue)> nodeActions)
    {
        if (nodeActions.Count > 0)
        {
            DetailsPanel.Children.Add(new TextBlock
            {
                Text = "QUICK ACTIONS", Foreground = (Brush)FindResource("Accent"),
                FontSize = 10, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 6),
            });
            foreach (var (label, actionId, paramName, paramValue) in nodeActions)
            {
                var btn = new Button
                {
                    Content = label, Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(8, 5, 8, 5),
                    HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
                };
                string aid = actionId, pn = paramName, pv = paramValue, lbl = label;
                btn.Click += (_, _) => RequestActionInline(aid, pn, pv, lbl);
                DetailsPanel.Children.Add(btn);
            }
        }
        if (_registry != null)
        {
            var allBtn = new Button
            {
                Content = "▾ All actions for this machine", Margin = new Thickness(0, 10, 0, 4), Padding = new Thickness(8, 5, 8, 5),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, FontWeight = FontWeights.SemiBold,
            };
            allBtn.Click += (_, _) => OnAllActions(allBtn, new RoutedEventArgs());
            DetailsPanel.Children.Add(allBtn);
        }
    }

    private void RequestActionInline(string actionId, string paramName, string paramValue, string label)
    {
        if (actionId.StartsWith("__local."))
        {
            HandleLocalAction(actionId, paramValue, label);
            return;
        }
        if (_registry == null || _orchestrator == null)
        {
            ActionRequested?.Invoke(this, new NodeActionRequest(actionId, _target, string.IsNullOrEmpty(paramName) ? null : paramValue));
            StatusLabel.Text = $"Requested: {label}";
            return;
        }
        var action = _registry.Find(actionId);
        if (action == null) { StatusLabel.Text = "Action not found: " + actionId; return; }
        var parameters = new Dictionary<string, object?>();
        if (!string.IsNullOrEmpty(paramName) && !string.IsNullOrEmpty(paramValue))
            parameters[paramName] = paramValue;
        _ = RunActionInlineAsync(action, parameters);
    }

    private async Task LaunchActionWithParamsAsync(IAction action)
    {
        var parameters = new Dictionary<string, object?>();
        // Auto-fill from the selected node. Node detail keys don't always match param names, so
        // map common aliases (the user node stores "User" but the script wants "UserName", etc.).
        if (_selectedNode != null)
        {
            foreach (var p in action.Parameters)
            {
                string? v = NodeValueForParam(_selectedNode, p.Name);
                if (!string.IsNullOrWhiteSpace(v)) parameters[p.Name] = v;
            }
        }
        foreach (var p in action.Parameters)
        {
            if (parameters.ContainsKey(p.Name)) continue;
            var val = PromptForParameter(action.DisplayName, p.Name);
            if (val == null) return;
            if (!string.IsNullOrWhiteSpace(val)) parameters[p.Name] = val;
        }
        await RunActionInlineAsync(action, parameters);
    }

    // Resolve a parameter value from a node's details, accounting for name aliases.
    private static string? NodeValueForParam(GraphNode n, string paramName)
    {
        // Exact match first.
        if (n.Details.TryGetValue(paramName, out var exact) && !string.IsNullOrWhiteSpace(exact)) return exact;
        // Aliases: param name -> candidate node-detail keys.
        string[] candidates = paramName switch
        {
            "UserName" => new[] { "User", "UserName", "Member", "Administrator" },
            "Path" => new[] { "Drive", "Path", "MountPoint" },
            "ServiceName" => new[] { "Service", "ServiceName", "Name" },
            "PrinterNames" or "PrinterName" => new[] { "Printer", "PrinterName", "Name" },
            "TaskName" => new[] { "Task", "TaskName", "Name" },
            "ComputerName" => Array.Empty<string>(), // target is supplied separately
            _ => new[] { paramName },
        };
        foreach (var key in candidates)
            if (n.Details.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v)) return v;
        return null;
    }

    private string? PromptForParameter(string actionName, string paramName)
    {
        var dlg = new Window
        {
            Title = actionName, Width = 380, Height = 160,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this,
            Background = (Brush)FindResource("Bg"), ResizeMode = ResizeMode.NoResize,
        };
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = $"Enter {paramName}:", Foreground = (Brush)FindResource("TextPrimary"), Margin = new Thickness(0, 0, 0, 8) });
        var tb = new TextBox { Padding = new Thickness(6, 4, 6, 4) };
        panel.Children.Add(tb);
        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        string? result = null;
        var ok = new Button { Content = "Run", Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 8, 0), IsDefault = true };
        var cancel = new Button { Content = "Cancel", Padding = new Thickness(14, 5, 14, 5), IsCancel = true };
        ok.Click += (_, _) => { result = tb.Text; dlg.DialogResult = true; };
        cancel.Click += (_, _) => { result = null; dlg.DialogResult = false; };
        btnRow.Children.Add(ok); btnRow.Children.Add(cancel);
        panel.Children.Add(btnRow);
        dlg.Content = panel;
        tb.Focus();
        return dlg.ShowDialog() == true ? result : null;
    }

    private async Task RefreshSelectedNodeStatusAsync()
    {
        if (BlockedInSampleMode()) return;
        if (_selectedNode == null) return;
        try
        {
            if (_selectedNode.Kind == NodeKind.Service && _selectedNode.Details.TryGetValue("Service", out var svc) && !string.IsNullOrWhiteSpace(svc))
            {
                string script = $@"Invoke-Command -ComputerName '{_target.Replace("'", "''")}' -ArgumentList '{svc.Replace("'", "''")}' -ScriptBlock {{ param($s) (Get-Service -Name $s -EA SilentlyContinue).Status.ToString() }}";
                var r = await _ps.InvokeScriptAsync(script, null, new Progress<ActionOutput>(_ => { }), CancellationToken.None);
                string status = r.FirstOrDefault()?.ToString() ?? "";
                if (status == "Running")
                {
                    _selectedNode.Health = HealthState.Normal;
                    _selectedNode.Details["State"] = "Running";
                    PulseNode(_selectedNode, true);
                }
                RecolorNode(_selectedNode);
                ShowDetails(_selectedNode);
            }
        }
        catch { }
    }

    private void OnMonitorToggle(object sender, RoutedEventArgs e)
    {
        _monitoring = MonitorToggle.IsChecked == true;
        if (_monitoring)
        {
            _snapshotForMonitor = CaptureState();
            _monitorTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _monitorTimer.Tick += async (_, _) => await MonitorTickAsync();
            _monitorTimer.Start();
            StatusLabel.Text = "Monitoring — auto-refresh every 30s";
        }
        else
        {
            _monitorTimer?.Stop();
            _monitorTimer = null;
            StatusLabel.Text = "Monitoring stopped";
        }
    }

    private Dictionary<string, HashSet<string>>? _snapshotForMonitor;

    private async Task MonitorTickAsync()
    {
        if (!_monitoring) return;
        var before = _snapshotForMonitor ?? CaptureState();
        await LoadAsync();
        var after = CaptureState();
        foreach (var n in _model.Nodes)
        {
            if (n.Kind == NodeKind.Cluster || n.Kind == NodeKind.Machine) continue;
            string key = n.Kind.ToString();
            var beforeSet = before.TryGetValue(key, out var b) ? b : new HashSet<string>();
            if (!beforeSet.Contains(n.Label)) PulseNode(n, false);
        }
        _snapshotForMonitor = after;
    }

    private void PulseNode(GraphNode n, bool good)
    {
        if (!_nodeVisuals.TryGetValue(n.Id, out var border)) return;
        var color = good ? Color.FromRgb(0x2B, 0xE0, 0x8B) : Color.FromRgb(0xFF, 0xC1, 0x4D);
        var glow = new System.Windows.Media.Effects.DropShadowEffect { Color = color, BlurRadius = 28, ShadowDepth = 0, Opacity = 1 };
        border.Effect = glow;
        var anim = new System.Windows.Media.Animation.DoubleAnimation(1, 0, new Duration(TimeSpan.FromSeconds(2.5)));
        glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, anim);
    }

    private void RecolorNode(GraphNode n)
    {
        if (!_nodeVisuals.TryGetValue(n.Id, out var border)) return;
        border.BorderBrush = n.Health == HealthState.Normal ? KindBrush(n.Kind) : HealthBrush(n.Health);
    }

    private void DrillInto(GraphNode cluster)
    {
        if (_drillLabel != null) return;
        _fullModel = _model;
        _drillLabel = cluster.Label;
        var sub = new GraphModel();
        var center = sub.AddNode(cluster.Label, NodeKind.Cluster);
        center.Health = cluster.Health;
        // Members are the nodes connected to this cluster in the full model.
        foreach (var edge in _fullModel.Edges.Where(ed => ed.A == cluster || ed.B == cluster))
        {
            var member = edge.A == cluster ? edge.B : edge.A;
            if (member == cluster) continue;
            var copy = sub.AddNode(member.Label, member.Kind);
            copy.Health = member.Health;
            copy.ActionId = member.ActionId;
            copy.ActionVerb = member.ActionVerb;
            foreach (var kv in member.Details) copy.Details[kv.Key] = kv.Value;
            sub.Edges.Add(new GraphEdge { A = center, B = copy });
        }
        _model = sub;
        SeedLayout();
        RenderGraph();
        FitToView();
        StatusLabel.Text = $"Drilled into '{cluster.Label}' — {sub.Nodes.Count - 1} items.";
        ShowBackButton();
    }

    private void ShowBackButton()
    {
        DetailsPanel.Children.Clear();
        var back = new Button
        {
            Content = "← Back to full graph", Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 10),
            HorizontalAlignment = HorizontalAlignment.Stretch, FontWeight = FontWeights.SemiBold,
        };
        back.Click += (_, _) =>
        {
            if (_fullModel != null) { _model = _fullModel; _fullModel = null; _drillLabel = null; SeedLayout(); RenderGraph(); FitToView(); StatusLabel.Text = $"{_model.Nodes.Count} nodes"; DetailsPanel.Children.Clear(); }
        };
        DetailsPanel.Children.Add(back);
    }

    private string BuildLocalActionScript(string actionId, string value)
    {
        string T = _target.Replace("'", "''");
        string v = (value ?? "").Replace("'", "''");
        return actionId switch
        {
            "__local.start-service" => $@"Invoke-Command -ComputerName '{T}' -ScriptBlock {{ Start-Service -Name '{v}' -EA Stop; ""Started {v}"" }}",
            "__local.set-auto" => $@"Invoke-Command -ComputerName '{T}' -ScriptBlock {{ Set-Service -Name '{v}' -StartupType Automatic -EA Stop; ""{v} set to Automatic"" }}",
            "__local.service-events" => $@"Invoke-Command -ComputerName '{T}' -ArgumentList '{v}' -ScriptBlock {{ param($s) Get-WinEvent -FilterHashtable @{{ LogName='System'; ProviderName='Service Control Manager' }} -MaxEvents 100 -EA SilentlyContinue | Where-Object {{ $_.Message -like ""*$s*"" }} | Select-Object -First 8 | ForEach-Object {{ ""$($_.TimeCreated.ToString('MM-dd HH:mm')) [$($_.LevelDisplayName)] $(($_.Message -split [Environment]::NewLine)[0])"" }} }}",
            "__local.disk-cleanup" => $@"Invoke-Command -ComputerName '{T}' -ArgumentList '{v}' -ScriptBlock {{ param($d) $temp=""$env:TEMP\*"",""$d\Windows\Temp\*""; $before=(Get-PSDrive ($d.TrimEnd(':'))).Free; Remove-Item $temp -Recurse -Force -EA SilentlyContinue; $after=(Get-PSDrive ($d.TrimEnd(':'))).Free; ""Freed approx $([math]::Round(($after-$before)/1MB,0)) MB on $d"" }}",
            "__local.open-explorer" => $@"Start-Process explorer.exe -ArgumentList '\\{T}\{v.Replace(":", "$")}' ; 'Opened admin share in Explorer'",
            "__local.clear-print-jobs" => $@"Invoke-Command -ComputerName '{T}' -ArgumentList '{v}' -ScriptBlock {{ param($p) Get-PrintJob -PrinterName $p -EA SilentlyContinue | Remove-PrintJob -EA SilentlyContinue; ""Cleared queue for $p"" }}",
            "__local.test-page" => $@"Invoke-Command -ComputerName '{T}' -ArgumentList '{v}' -ScriptBlock {{ param($p) $pr=Get-CimInstance Win32_Printer -Filter ""Name='$p'"" -EA SilentlyContinue; if($pr){{ Invoke-CimMethod -InputObject $pr -MethodName PrintTestPage | Out-Null; ""Test page sent to $p"" }} else {{ ""Printer $p not found"" }} }}",
            "__local.set-default-printer" => $@"Invoke-Command -ComputerName '{T}' -ArgumentList '{v}' -ScriptBlock {{ param($p) (New-Object -ComObject WScript.Network).SetDefaultPrinter($p); ""$p set as default"" }}",
            "__local.run-task" => $@"Invoke-Command -ComputerName '{T}' -ArgumentList '{v}' -ScriptBlock {{ param($t) Start-ScheduledTask -TaskName $t -EA Stop; ""Started task $t"" }}",
            "__local.restart-all-services" => $@"Invoke-Command -ComputerName '{T}' -ScriptBlock {{ Get-CimInstance Win32_Service | Where-Object {{ $_.StartMode -eq 'Auto' -and $_.State -ne 'Running' }} | ForEach-Object {{ try {{ Start-Service -Name $_.Name -EA Stop; ""Started $($_.Name)"" }} catch {{ ""FAILED $($_.Name): $($_.Exception.Message)"" }} }} }}",
            "__local.traceroute" => $@"Test-NetConnection -ComputerName '{v}' -TraceRoute -EA SilentlyContinue | ForEach-Object {{ ""Hops to {v}:""; $_.TraceRoute }} ",
            "__local.portscan" => $@"$ports=22,80,135,139,443,445,3389,5985,8080; $ports | ForEach-Object {{ $r=Test-NetConnection -ComputerName '{v}' -Port $_ -WarningAction SilentlyContinue; ""Port $($_): $(if($r.TcpTestSucceeded){{'OPEN'}}else{{'closed'}})"" }}",
            _ => "",
        };
    }

    private async Task FetchLiveDetailAsync(GraphNode n)
    {
        if (BlockedInSampleMode()) return;
        StatusLabel.Text = "Fetching details…";
        try
        {
            string script = BuildLiveDetailScript(n);
            if (string.IsNullOrEmpty(script)) return;
            var progress = new Progress<ActionOutput>(_ => { });
            var results = await _ps.InvokeScriptAsync(script, null, progress, CancellationToken.None);
            if (results.Count > 0 && results[0] is System.Management.Automation.PSObject pso)
            {
                foreach (var prop in pso.Properties)
                {
                    string key = prop.Name;
                    string val = prop.Value?.ToString() ?? "";
                    if (!string.IsNullOrWhiteSpace(val))
                        n.Details[key] = val;   // merge into the node
                }
                ShowDetails(n);  // re-render with the new info
                StatusLabel.Text = "Details updated";
            }
            else
            {
                StatusLabel.Text = "No extra detail available";
            }
        }
        catch (Exception ex)
        {
            StatusLabel.Text = "Detail fetch failed: " + ex.Message;
        }
    }

    // Build a read-only script to fetch deeper detail for a node, run against the target.
    private string BuildLiveDetailScript(GraphNode n)
    {
        string T = _target.Replace("'", "''");
        string val(string k) => (n.Details.TryGetValue(k, out var v) ? v : "").Replace("'", "''");
        switch (n.Kind)
        {
            case NodeKind.Service:
                string svc = val("Service");
                return $@"Invoke-Command -ComputerName '{T}' -ScriptBlock {{
                    $s = Get-CimInstance Win32_Service -Filter ""Name='{svc}'"" -EA SilentlyContinue
                    $svcObj = Get-Service -Name '{svc}' -EA SilentlyContinue
                    [pscustomobject]@{{
                        Description = $s.Description
                        StartName   = $s.StartName
                        Path        = $s.PathName
                        ProcessId   = $s.ProcessId
                        ExitCode    = $s.ExitCode
                        DependsOn   = ($svcObj.ServicesDependedOn.Name -join ', ')
                        Dependents  = ($svcObj.DependentServices.Name -join ', ')
                    }}
                }}";
            case NodeKind.Connection:
            case NodeKind.Neighbor:
                string ip = val(n.Kind == NodeKind.Connection ? "Remote address" : "IP address");
                if (string.IsNullOrWhiteSpace(ip)) ip = n.Label;
                return $@"Invoke-Command -ComputerName '{T}' -ScriptBlock {{
                    $name = try {{ [System.Net.Dns]::GetHostEntry('{ip}').HostName }} catch {{ '(no PTR record)' }}
                    $ping = Test-Connection -TargetName '{ip}' -Count 2 -EA SilentlyContinue
                    $avg = if ($ping) {{ [math]::Round(($ping.Latency | Measure-Object -Average).Average,0) }} else {{ $null }}
                    [pscustomobject]@{{
                        ResolvedName = $name
                        AvgLatencyMs = $avg
                        Reachable    = [bool]$ping
                    }}
                }}";
            case NodeKind.Disk:
                string drv = val("Drive");
                return $@"Invoke-Command -ComputerName '{T}' -ArgumentList '{drv}' -ScriptBlock {{
                    param($drv)
                    $p = ""$drv\""
                    $top = Get-ChildItem -Path $p -Directory -EA SilentlyContinue | ForEach-Object {{
                        $size = (Get-ChildItem $_.FullName -Recurse -File -EA SilentlyContinue | Measure-Object Length -Sum).Sum
                        [pscustomobject]@{{ Folder=$_.Name; GB=[math]::Round($size/1GB,2) }}
                    }} | Sort-Object GB -Descending | Select-Object -First 5
                    [pscustomobject]@{{ TopFolders = ($top | ForEach-Object {{ ""$($_.Folder): $($_.GB) GB"" }}) -join '; ' }}
                }}";
            case NodeKind.User:
                string u = val("User");
                return $@"Invoke-Command -ComputerName '{T}' -ArgumentList '{u}' -ScriptBlock {{
                    param($u)
                    $q = quser 2>$null | Select-String $u
                    [pscustomobject]@{{ SessionLine = ($q -join '; ').Trim() }}
                }}";
            default:
                return "";
        }
    }

    private void BuildLegend()
    {
        LegendPanel.Children.Add(new TextBlock
        {
            Text = "LEGEND",
            Foreground = (Brush)FindResource("TextTertiary"),
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 6),
        });
        foreach (NodeKind k in Enum.GetValues(typeof(NodeKind)))
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
            sp.Children.Add(new Ellipse { Width = 10, Height = 10, Fill = KindBrush(k), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock
            {
                Text = KindLabel(k),
                Foreground = (Brush)FindResource("TextSecondary"),
                FontSize = 11,
                Margin = new Thickness(7, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            });
            LegendPanel.Children.Add(sp);
        }
    }

    private void FitToView()
    {
        if (_model.Nodes.Count == 0) return;
        double minX = _model.Nodes.Min(n => n.X), maxX = _model.Nodes.Max(n => n.X);
        double minY = _model.Nodes.Min(n => n.Y), maxY = _model.Nodes.Max(n => n.Y);
        double w = Math.Max(1, maxX - minX + 200), h = Math.Max(1, maxY - minY + 160);
        double vw = GraphCanvas.ActualWidth, vh = GraphCanvas.ActualHeight;
        if (vw < 10 || vh < 10) return;
        double scale = Math.Min(vw / w, vh / h);
        scale = Math.Min(scale, 1.4);
        var m = new Matrix();
        m.Scale(scale, scale);
        m.Translate(vw / 2 - (minX + maxX) / 2 * scale, vh / 2 - (minY + maxY) / 2 * scale);
        ViewTransform.Matrix = m;
    }

    private async void OnRefresh(object sender, RoutedEventArgs e) => await LoadAsync();

    private void OnFit(object sender, RoutedEventArgs e) => FitToView();

    // --- Search / filter: dim nodes that don't match. ---
    private string _searchText = "";
    private bool _severityOnly;

    private void OnSearchChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        _searchText = SearchBox.Text?.Trim() ?? "";
        ApplyFilter();
    }

    private void OnSeverityToggle(object sender, RoutedEventArgs e)
    {
        _severityOnly = SeverityToggle.IsChecked == true;
        ApplyFilter();
    }

    // Apply search + severity filter by adjusting node opacity (keeps layout stable).
    private void ApplyFilter()
    {
        foreach (var n in _model.Nodes)
        {
            if (!_nodeVisuals.TryGetValue(n.Id, out var b)) continue;
            bool matchesText = string.IsNullOrEmpty(_searchText)
                || n.Label.Contains(_searchText, StringComparison.OrdinalIgnoreCase)
                || n.Details.Values.Any(v => v.Contains(_searchText, StringComparison.OrdinalIgnoreCase));
            bool matchesSeverity = !_severityOnly || n.Health != HealthState.Normal || n.Kind == NodeKind.Machine
                || (n.Kind == NodeKind.Cluster && n.Health != HealthState.Normal);
            bool show = matchesText && matchesSeverity;
            b.Opacity = show ? 1.0 : 0.12;
        }
    }

    // --- Snapshot + diff: capture node labels per kind, compare on demand. ---
    private Dictionary<string, HashSet<string>>? _snapshot;

    private void OnSnapshot(object sender, RoutedEventArgs e)
    {
        _snapshot = CaptureState();
        DiffBtn.IsEnabled = true;
        StatusLabel.Text = $"Snapshot saved ({DateTime.Now:HH:mm:ss}) — run Diff later to see changes";
    }

    private Dictionary<string, HashSet<string>> CaptureState()
    {
        var snap = new Dictionary<string, HashSet<string>>();
        foreach (var n in _model.Nodes)
        {
            if (n.Kind == NodeKind.Cluster || n.Kind == NodeKind.Machine) continue;
            string key = n.Kind.ToString();
            if (!snap.ContainsKey(key)) snap[key] = new HashSet<string>();
            snap[key].Add(n.Label);
        }
        return snap;
    }

    private void OnDiff(object sender, RoutedEventArgs e)
    {
        if (_snapshot == null) { StatusLabel.Text = "Take a snapshot first"; return; }
        var now = CaptureState();
        var added = new List<string>();
        var removed = new List<string>();

        foreach (var kind in now.Keys)
        {
            var before = _snapshot.TryGetValue(kind, out var b) ? b : new HashSet<string>();
            foreach (var label in now[kind]) if (!before.Contains(label)) added.Add($"[{kind}] {label}");
        }
        foreach (var kind in _snapshot.Keys)
        {
            var after = now.TryGetValue(kind, out var a) ? a : new HashSet<string>();
            foreach (var label in _snapshot[kind]) if (!after.Contains(label)) removed.Add($"[{kind}] {label}");
        }

        DetailsPanel.Children.Clear();
        DetailsPanel.Children.Add(new TextBlock { Text = "WHAT CHANGED", Foreground = (Brush)FindResource("Accent"), FontSize = 13, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 10) });
        if (added.Count == 0 && removed.Count == 0)
        {
            DetailsPanel.Children.Add(new TextBlock { Text = "No changes since the snapshot.", Foreground = (Brush)FindResource("TextSecondary"), FontSize = 12 });
        }
        else
        {
            if (added.Count > 0)
            {
                DetailsPanel.Children.Add(new TextBlock { Text = $"+ ADDED ({added.Count})", Foreground = new SolidColorBrush(Color.FromRgb(0x2B, 0xE0, 0x8B)), FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 4) });
                foreach (var a in added) DetailsPanel.Children.Add(new TextBlock { Text = a, Foreground = (Brush)FindResource("TextPrimary"), FontSize = 11, FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"), TextWrapping = TextWrapping.Wrap });
            }
            if (removed.Count > 0)
            {
                DetailsPanel.Children.Add(new TextBlock { Text = $"− REMOVED ({removed.Count})", Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x3B, 0x6B)), FontSize = 11, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 4) });
                foreach (var r in removed) DetailsPanel.Children.Add(new TextBlock { Text = r, Foreground = (Brush)FindResource("TextPrimary"), FontSize = 11, FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace"), TextWrapping = TextWrapping.Wrap });
            }
        }
        StatusLabel.Text = $"Diff: {added.Count} added, {removed.Count} removed";
    }

    // --- Export: PNG of the canvas, or JSON of all collected data. ---
    private void OnExport(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        var png = new MenuItem { Header = "Export graph as PNG…" };
        png.Click += (_, _) => ExportPng();
        var json = new MenuItem { Header = "Export data as JSON…" };
        json.Click += (_, _) => ExportJson();
        menu.Items.Add(png);
        menu.Items.Add(json);
        menu.IsOpen = true;
    }

    private void ExportPng()
    {
        try
        {
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "PNG image|*.png", FileName = $"graph-{_target}-{DateTime.Now:yyyyMMdd-HHmmss}.png" };
            if (dlg.ShowDialog() != true) return;
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(
                (int)Math.Max(GraphCanvas.ActualWidth, 100), (int)Math.Max(GraphCanvas.ActualHeight, 100),
                96, 96, PixelFormats.Pbgra32);
            rtb.Render(GraphCanvas);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using var fs = System.IO.File.Create(dlg.FileName);
            enc.Save(fs);
            StatusLabel.Text = "Exported PNG";
        }
        catch (Exception ex) { StatusLabel.Text = "PNG export failed: " + ex.Message; }
    }

    private void ExportJson()
    {
        try
        {
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "JSON|*.json", FileName = $"graph-{_target}-{DateTime.Now:yyyyMMdd-HHmmss}.json" };
            if (dlg.ShowDialog() != true) return;
            var export = _model.Nodes.Where(n => n.Kind != NodeKind.Cluster).Select(n => new
            {
                type = n.Kind.ToString(),
                label = n.Label,
                health = n.Health.ToString(),
                details = n.Details,
            });
            string jsonText = System.Text.Json.JsonSerializer.Serialize(new { target = _target, captured = DateTime.Now, nodes = export },
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            System.IO.File.WriteAllText(dlg.FileName, jsonText);
            StatusLabel.Text = "Exported JSON";
        }
        catch (Exception ex) { StatusLabel.Text = "JSON export failed: " + ex.Message; }
    }

    private async void OnScanSubnet(object sender, RoutedEventArgs e)
    {
        if (BlockedInSampleMode()) return;
        var confirm = MessageBox.Show(
            "Subnet discovery performs a ping sweep of the local /24 to find other live hosts.\n\n" +
            "On a managed network this can generate security alerts. Only proceed if you are " +
            "authorized to scan this segment.\n\nContinue?",
            "Scan subnet", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes) return;

        StatusLabel.Text = "Scanning subnet…";
        ScanBtn.IsEnabled = false;
        try
        {
            var progress = new Progress<ActionOutput>(_ => { });
            var hosts = await ScanSubnetAsync(progress, CancellationToken.None);
            // Attach discovered hosts to the gateway (or machine) as Connection-style nodes.
            var anchor = _model.Nodes.FirstOrDefault(n => n.Kind == NodeKind.Gateway)
                         ?? _model.Nodes.First(n => n.Kind == NodeKind.Machine);
            foreach (var h in hosts)
            {
                var details = _scanHostInfo.TryGetValue(h, out var info)
                    ? new Dictionary<string, string>(info)
                    : new Dictionary<string, string> { ["Discovered host"] = h };
                var hn = _model.AddNode(h, NodeKind.Neighbor, details);
                hn.X = anchor.X + new Random().Next(-150, 150);
                hn.Y = anchor.Y + new Random().Next(-150, 150);
                _model.AddEdge(anchor, hn);
            }
            StatusLabel.Text = $"Found {hosts.Count} live hosts · {_model.Nodes.Count} nodes";
            RenderGraph();
            StartLayout();
        }
        catch (Exception ex)
        {
            StatusLabel.Text = "Scan error: " + ex.Message;
        }
        finally { ScanBtn.IsEnabled = true; }
    }

    private async Task<List<string>> ScanSubnetAsync(IProgress<ActionOutput> progress, CancellationToken ct)
    {
        // Discover live hosts by MULTIPLE methods, because a huge share of devices (Windows boxes
        // with the firewall on, printers, IoT devices, managed switches) DO NOT answer ICMP
        // ping but DO answer on a service port or already sit in the ARP table. Ping-only scanning
        // is why "I know it's online" hosts were missed.
        string script = @"
$ErrorActionPreference = 'Continue'
$ip = (Get-NetIPConfiguration | Where-Object { $_.IPv4Address -and $_.NetAdapter.Status -eq 'Up' } | Select-Object -First 1).IPv4Address.IPAddress
if (-not $ip) { return }
$base = ($ip -split '\.')[0..2] -join '.'

# Seed with anything already known via ARP (passive, instant, catches ping-silent hosts).
$arp = @{}
Get-NetNeighbor -AddressFamily IPv4 -ErrorAction SilentlyContinue |
    Where-Object { $_.IPAddress -like ""$base.*"" -and $_.State -in 'Reachable','Stale','Permanent' } |
    ForEach-Object { $arp[$_.IPAddress] = $true }

# Active sweep: for each address, try ping AND a few common TCP ports in parallel. A host that
# answers ANY method is live.
$ports = 445,3389,135,80,443,22,139,5985,515,9100
$live = 1..254 | ForEach-Object -Parallel {
    $h = ""$using:base.$($_)""
    $isLive = $false
    $how = @()
    # ICMP
    if (Test-Connection -TargetName $h -Count 1 -Quiet -TimeoutSeconds 1 -ErrorAction SilentlyContinue) { $isLive = $true; $how += 'ping' }
    # TCP service ports (short timeout) — only if ping missed, to save time
    if (-not $isLive) {
        foreach ($p in $using:ports) {
            try {
                $c = New-Object System.Net.Sockets.TcpClient
                $iar = $c.BeginConnect($h, $p, $null, $null)
                if ($iar.AsyncWaitHandle.WaitOne(400) -and $c.Connected) { $isLive = $true; $how += ""tcp:$p""; $c.Close(); break }
                $c.Close()
            } catch {}
        }
    }
    if ($isLive) {
        # Try to get a name for the host.
        $name = ''
        try { $name = [System.Net.Dns]::GetHostEntry($h).HostName } catch {}
        [pscustomobject]@{ IP = $h; Name = $name; Via = ($how -join ',') }
    }
} -ThrottleLimit 64

# Merge ARP-known hosts that the active sweep didn't already return.
$seen = @{}; $live | ForEach-Object { $seen[$_.IP] = $true }
foreach ($a in $arp.Keys) {
    if (-not $seen[$a]) {
        $name = ''
        try { $name = [System.Net.Dns]::GetHostEntry($a).HostName } catch {}
        $live += [pscustomobject]@{ IP = $a; Name = $name; Via = 'arp' }
    }
}
$live | Sort-Object { [version]($_.IP) } -ErrorAction SilentlyContinue";

        var results = await _ps.InvokeScriptAsync(script, null, progress, ct);
        var list = new List<string>();
        _scanHostInfo.Clear();
        foreach (var r in results)
        {
            if (r is not System.Management.Automation.PSObject pso) continue;
            string? ip = pso.Properties["IP"]?.Value?.ToString();
            string? name = pso.Properties["Name"]?.Value?.ToString();
            string? via = pso.Properties["Via"]?.Value?.ToString();
            if (string.IsNullOrWhiteSpace(ip)) continue;
            // Label prefers the resolved name; falls back to IP.
            string label = !string.IsNullOrWhiteSpace(name) ? $"{name.Split('.')[0]} ({ip})" : ip;
            list.Add(label);
            _scanHostInfo[label] = new Dictionary<string, string>
            {
                ["IP address"] = ip,
                ["Name"] = string.IsNullOrWhiteSpace(name) ? "(no DNS name)" : name,
                ["Discovered via"] = string.IsNullOrWhiteSpace(via) ? "arp" : via,
            };
        }
        return list;
    }

    private readonly Dictionary<string, Dictionary<string, string>> _scanHostInfo = new();
}

// Carries a request from the graph to run an action on a node's target.
public sealed record NodeActionRequest(string ActionId, string Target, string? ServiceName);
