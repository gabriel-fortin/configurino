using org.g14.Configurino.Domain.Access.Events;
using org.g14.Configurino.Domain.ConfigTree.Nodes;

namespace org.g14.Configurino.Domain.Repositories;

/// <summary>
/// Records and reads the permission changes made on a node. Entries are appended in the same unit of
/// work as the change they describe, so the trail cannot miss one.
/// </summary>
/// <remarks>
/// A <see cref="RoleSet"/> is stored as it was raised: it already carries the node, the actor, what they
/// held before and hold now, who set it and when, which is everything "who could do what, and since
/// when?" needs.
/// </remarks>
public interface IAccessChangeLog
{
    Task Append(RoleSet change, CancellationToken cancellationToken = default);

    /// <summary>
    /// The permission changes made on a node, newest first. <paramref name="beforeVersion"/> continues
    /// from where a previous page ended.
    /// </summary>
    /// <remarks>
    /// Paged by the access list's version rather than by an id of its own: the version already orders the
    /// changes made to one list, without trusting a clock.
    /// </remarks>
    Task<IReadOnlyList<RoleSet>> GetChanges(
        NodeId nodeId,
        int limit,
        int? beforeVersion = null,
        CancellationToken cancellationToken = default);
}
