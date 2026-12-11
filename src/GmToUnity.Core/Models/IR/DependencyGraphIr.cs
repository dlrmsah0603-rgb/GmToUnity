namespace GmToUnity.Core.Models.IR;

public sealed class DependencyGraphIr
{
    public List<DependencyNodeIr> Nodes { get; set; } = [];
    public List<DependencyEdgeIr> Edges { get; set; } = [];
}

public sealed class DependencyNodeIr
{
    public string Id { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public sealed class DependencyEdgeIr
{
    public string FromId { get; set; } = string.Empty;
    public string ToId { get; set; } = string.Empty;
    public string Relation { get; set; } = string.Empty;
}
