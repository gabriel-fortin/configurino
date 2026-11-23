using org.g14.Configurino.Domain.Abstractions;
using org.g14.Configurino.Domain.Access.Events;
using org.g14.Configurino.Domain.Repositories;

namespace org.g14.Configurino.Application.Access;

/// <summary>
/// Appends the events an access list raised to the permission history.
/// </summary>
/// <remarks>
/// Called inside the unit of work the list was saved in, so a grant and the record of it commit
/// together.
/// </remarks>
public sealed class AccessChangesRecorder
{
    private readonly IAccessChangeLog _changeLog;

    public AccessChangesRecorder(IAccessChangeLog changeLog)
    {
        ArgumentNullException.ThrowIfNull(changeLog);

        _changeLog = changeLog;
    }

    /// <summary>
    /// Whether an event belongs in a node's permission history, so a caller can hand over only those.
    /// </summary>
    public static bool CanHandle(IDomainEvent domainEvent) => domainEvent is RoleSet;

    /// <inheritdoc cref="History.NodeChangesRecorder.Record"/>
    public async Task Record(IEnumerable<IDomainEvent> events, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(events);

        foreach (var domainEvent in events)
        {
            if (domainEvent is not RoleSet roleSet)
            {
                throw new ArgumentException(
                    $"{domainEvent.GetType().Name} does not belong in a node's permission history.",
                    nameof(events));
            }

            await _changeLog.Append(roleSet, cancellationToken);
        }
    }
}
