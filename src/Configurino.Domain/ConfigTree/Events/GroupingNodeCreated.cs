using org.g14.Configurino.Domain.Abstractions;
using org.g14.Configurino.Domain.Access;
using org.g14.Configurino.Domain.ConfigTree.Changes;
using org.g14.Configurino.Domain.ConfigTree.Nodes;

namespace org.g14.Configurino.Domain.ConfigTree.Events;

/// <summary>A grouping node was created.</summary>
public sealed record GroupingNodeCreated : IDomainEvent
{
    public GroupingNodeCreated(
        ChangeSetId changeSetId,
        NodeId id,
        NodeId? parentId,
        NodeName? name,
        ActorId by,
        DateTimeOffset occurredAt,
        int version)
    {
        ArgumentNullException.ThrowIfNull(changeSetId);
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(by);

        ChangeSetId = changeSetId;
        Id = id;
        ParentId = parentId;
        Name = name;
        By = by;
        OccurredAt = occurredAt;
        Version = version;
    }

    /// <summary>The change set a node's history opens with.</summary>
    public ChangeSetId ChangeSetId { get; }

    /// <summary>The node that was created; <see cref="NodeId.Root"/> when it is the root.</summary>
    public NodeId Id { get; }

    /// <summary><c>null</c> for the root, which is the one node that sits under nothing.</summary>
    public NodeId? ParentId { get; }

    /// <summary><c>null</c> for the root, which has no name of its own.</summary>
    public NodeName? Name { get; }

    /// <summary>Who created the node.</summary>
    public ActorId By { get; }

    public DateTimeOffset OccurredAt { get; }

    /// <summary>The version the node starts at.</summary>
    public int Version { get; }
}
