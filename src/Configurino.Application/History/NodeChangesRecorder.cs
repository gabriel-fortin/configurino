using org.g14.Configurino.Domain.Abstractions;
using org.g14.Configurino.Domain.ChangeLog;
using org.g14.Configurino.Domain.ConfigTree.Events;
using org.g14.Configurino.Domain.Repositories;

namespace org.g14.Configurino.Application.History;

/// <summary>
/// Turns the events a config node raised into history entries and appends them.
/// </summary>
/// <remarks>
/// The one place that knows which event becomes which entry. A handler calls it inside the unit of work
/// it saved the node in, so the change and the record of it commit together.
/// </remarks>
public sealed class NodeChangesRecorder : IEventProcessor
{
    private readonly IConfigChangeLog _changeLog;

    public NodeChangesRecorder(IConfigChangeLog changeLog)
    {
        ArgumentNullException.ThrowIfNull(changeLog);

        _changeLog = changeLog;
    }

    /// <summary>
    /// Whether an event belongs in a config node's history, so a caller can hand over only those.
    /// </summary>
    public bool CanHandle(IDomainEvent domainEvent) =>
        domainEvent is ConfigValuesChanged or ConfigKeysRegistered or ConfigNodeCreated;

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
                ConfigNodeCreated created => ConfigChangeEntry.From(created),
                // throw rather than leaving a hole in the audit trail that nothing points at
                _ => throw new ArgumentException(
                    $"{domainEvent.GetType().Name} does not belong in a config node's history.",
                    nameof(events)),
            };

            await _changeLog.Append(entry, cancellationToken);
        }
    }

    public bool WillHandle(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        return domainEvent is ConfigValuesChanged or ConfigKeysRegistered or ConfigNodeCreated;
    }

    public async Task Process(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        ConfigChangeEntry entry = domainEvent switch
        {
            ConfigValuesChanged changed => ConfigChangeEntry.From(changed),
            ConfigKeysRegistered registered => ConfigChangeEntry.From(registered),
            ConfigNodeCreated created => ConfigChangeEntry.From(created),
            // throw rather than leaving a hole in the audit trail that nothing points at
            _ => throw new ArgumentException(
                $"{domainEvent.GetType().Name} does not belong in a config node's history.",
                nameof(domainEvent)),
        };

        await _changeLog.Append(entry, cancellationToken);
    }
}
