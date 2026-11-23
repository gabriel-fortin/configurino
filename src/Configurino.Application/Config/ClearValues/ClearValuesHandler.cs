using org.g14.Configurino.Application.Access;
using org.g14.Configurino.Application.History;
using org.g14.Configurino.Application.Nodes;
using org.g14.Configurino.Domain.Abstractions;
using org.g14.Configurino.Domain.Access;
using org.g14.Configurino.Domain.ConfigTree.Changes;
using org.g14.Configurino.Domain.Repositories;

namespace org.g14.Configurino.Application.Config.ClearValues;

public sealed class ClearValuesHandler
{
    private readonly NodeLocator _locator;
    private readonly AccessGuard _access;
    private readonly IConfigNodeRepository _configNodes;
    private readonly NodeChangesRecorder _changes;
    private readonly IUnitOfWork _unitOfWork;
    private readonly EventDispatcher _eventDispatcher;
    private readonly TimeProvider _time;

    public ClearValuesHandler(
        NodeLocator locator,
        AccessGuard access,
        IConfigNodeRepository configNodes,
        NodeChangesRecorder changes,
        IUnitOfWork unitOfWork,
        EventDispatcher eventDispatcher,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(locator);
        ArgumentNullException.ThrowIfNull(access);
        ArgumentNullException.ThrowIfNull(configNodes);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(eventDispatcher);
        ArgumentNullException.ThrowIfNull(time);

        _locator = locator;
        _access = access;
        _configNodes = configNodes;
        _changes = changes;
        _unitOfWork = unitOfWork;
        _time = time;
        _eventDispatcher = eventDispatcher;
    }

    /// <returns>The version the node is at once the values have been cleared.</returns>
    public async Task<int> Handle(ClearValuesCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var node = await _locator.LoadConfigNode(command.Path, cancellationToken);
        await _access.Demand(command.By, node.Id, command.Path, NodeRight.EditValues, cancellationToken);

        var versionBefore = node.Version;
        
        return await _unitOfWork.ExecuteAsync(
            async ct =>
            {
                node.ClearValues(command.Keys, command.By, _time.GetUtcNow(), ChangeReason.Manual(command.Note));

                if (node.Version == versionBefore)
                {
                    return node.Version;
                }

                await _configNodes.Save(node, ct);
                
                (IList<IDomainEvent> recordableEvents, IList<IDomainEvent> otherEvents) =
                    node.DequeueDomainEvents().Split(NodeChangesRecorder.CanHandle);

                if (otherEvents.Any())
                {
                    throw new UnprocessedEventsException(otherEvents);
                }

                // KEY QUESTION
                    // should we call Record() here explicitly? -> the handler gives an overview of the entire action
                    // or allow the Event Dispatcher to do it? -> loose visibility of other related activities (but looser coupling)
                await _changes.Record(recordableEvents, ct);

                return node.Version;
            },
            cancellationToken);
    }
}
