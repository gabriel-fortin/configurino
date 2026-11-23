using org.g14.Configurino.Domain.Abstractions;
using org.g14.Configurino.Domain.Access;
using org.g14.Configurino.Domain.ConfigTree.Changes;
using org.g14.Configurino.Domain.ConfigTree.Nodes;

namespace org.g14.Configurino.Domain.ConfigTree.Events;

/// <summary>A config node was created, empty, waiting for a client application to register its keys.</summary>
public sealed record ConfigNodeCreated : IDomainEvent
{
    public ConfigNodeCreated(
        ChangeSetId changeSetId,
        NodeId id,
        NodeId parentId,
        NodeName name,
        ActorId by,
        DateTimeOffset occurredAt,
        int version)
    {
        ArgumentNullException.ThrowIfNull(changeSetId);
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(parentId);
        ArgumentNullException.ThrowIfNull(name);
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

    public NodeId Id { get; }

    public NodeId ParentId { get; }

    public NodeName Name { get; }

    public ActorId By { get; }

    public DateTimeOffset OccurredAt { get; }

    public int Version { get; }
}
