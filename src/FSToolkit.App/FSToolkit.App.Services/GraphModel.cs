using System.Collections.Generic;

namespace FSToolkit.App.Services;

public enum NodeKind
{
    Machine,
    Adapter,
    Gateway,
    Dns,
    Connection,
    Usb,
    Disk,
    Mapped,
    User,
    Printer,
    Service,
    Admin,
    Neighbor,
    Task,        // scheduled task
    Port,        // listening port
    Software,    // flagged installed app
    Cert,        // certificate
    Update,      // pending Windows update
    Hardware,    // CPU/RAM/BIOS/TPM component
    Cluster,     // collapsible category hub
}

public enum HealthState
{
    Normal,
    Warning,
    Critical,
}

public sealed class GraphNode
{
    public int Id { get; init; }
    public string Label { get; set; } = "";
    public NodeKind Kind { get; set; }
    public HealthState Health { get; set; } = HealthState.Normal;
    public Dictionary<string, string> Details { get; set; } = new();

    // Clustering: a node may belong to a cluster hub, and a cluster may be collapsed.
    public GraphNode? Cluster { get; set; }
    public bool IsCollapsed { get; set; }     // for cluster hubs
    public int ChildCount { get; set; }       // for cluster hubs

    // The action id to run when right-clicked (optional), plus a friendly verb for the menu.
    public string? ActionId { get; set; }
    public string? ActionVerb { get; set; }

    // Layout state.
    public double X { get; set; }
    public double Y { get; set; }
    public double VX { get; set; }
    public double VY { get; set; }
    public bool Pinned { get; set; }

    // Render visibility (hidden when its cluster is collapsed).
    public bool Visible { get; set; } = true;
}

public sealed class GraphEdge
{
    public GraphNode A { get; init; } = null!;
    public GraphNode B { get; init; } = null!;
}

public sealed class GraphModel
{
    private int _nextId = 0;
    public List<GraphNode> Nodes { get; } = new();
    public List<GraphEdge> Edges { get; } = new();

    public GraphNode AddNode(string label, NodeKind kind, Dictionary<string, string>? details = null)
    {
        var n = new GraphNode
        {
            Id = _nextId++,
            Label = label,
            Kind = kind,
            Details = details ?? new(),
        };
        Nodes.Add(n);
        return n;
    }

    public void AddEdge(GraphNode a, GraphNode b)
    {
        Edges.Add(new GraphEdge { A = a, B = b });
    }

    // Recompute which nodes are visible based on collapsed clusters.
    public void ApplyCollapseState()
    {
        foreach (var n in Nodes)
        {
            if (n.Kind == NodeKind.Cluster) { n.Visible = true; continue; }
            n.Visible = n.Cluster == null || !n.Cluster.IsCollapsed;
        }
    }
}
