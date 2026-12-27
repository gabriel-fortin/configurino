using org.g14.Configurino.Domain.Abstractions;
using org.g14.Configurino.Domain.ChangeLog;
using org.g14.Configurino.Domain.ConfigTree.Events;
using org.g14.Configurino.Domain.Repositories;

namespace org.g14.Configurino.Application.History;

/// <summary>
/// Turns the events a node raised into history entries and appends them to the changes' log.
/// </summary>
/// <remarks>
/// The one place that knows which event becomes which entry.
/// </remarks>
public sealed class NodeChangesRecorder
{
    private readonly IConfigChangeLog _changeLog;

    public NodeChangesRecorder(IConfigChangeLog changeLog)
    {
        ArgumentNullException.ThrowIfNull(changeLog);

        _changeLog = changeLog;
    }

    /// <summary>
    /// Whether an event belongs in a node's history, so a caller can hand over only those.
    /// </summary>
    public static bool CanHandle(IDomainEvent domainEvent) =>
        domainEvent is ConfigValuesChanged or ConfigKeysRegistered or ConfigNodeCreated or GroupingNodeCreated;

    /// <remarks>
    /// Refuses an event it cannot map rather than silently skipping it.
    /// </remarks>
    public async Task Record(IEnumerable<IDomainEvent> events, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(events);

        foreach (var domainEvent in events)
        {
            ConfigChangeEntry entry = domainEvent switch
            {
                ConfigValuesChanged changed => ConfigChangeEntry.From(changed),
                ConfigKeysRegistered registered => ConfigChangeEntry.From(registered),
                ConfigNodeCreated configCreated => ConfigChangeEntry.From(configCreated),
                GroupingNodeCreated groupingCreated => ConfigChangeEntry.From(groupingCreated),
                // throw rather than leaving a hole in the audit trail that nothing points at
                _ => throw new ArgumentException(
                    $"{domainEvent.GetType().Name} does not belong in a node's history.",
                    nameof(events)),
            };

            await _changeLog.Append(entry, cancellationToken);
        }
    }
}
