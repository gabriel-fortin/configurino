using org.g14.Configurino.Application.Access;
using org.g14.Configurino.Application.History;
using org.g14.Configurino.Application.Nodes;
using org.g14.Configurino.Domain.Abstractions;
using org.g14.Configurino.Domain.Access;
using org.g14.Configurino.Domain.ConfigTree;
using org.g14.Configurino.Domain.ConfigTree.Nodes;
using org.g14.Configurino.Domain.Repositories;

namespace org.g14.Configurino.Application.Tree.CreateConfigNode;

public sealed class CreateConfigNodeHandler
{
    private readonly NodeLocator _locator;
    private readonly AccessGuard _access;
    private readonly IConfigNodeRepository _configNodes;
    private readonly NodeChangesRecorder _changes;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _time;

    public CreateConfigNodeHandler(
        NodeLocator locator,
        AccessGuard access,
        IConfigNodeRepository configNodes,
        NodeChangesRecorder changes,
        IUnitOfWork unitOfWork,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(locator);
        ArgumentNullException.ThrowIfNull(access);
        ArgumentNullException.ThrowIfNull(configNodes);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(time);

        _locator = locator;
        _access = access;
        _configNodes = configNodes;
        _changes = changes;
        _unitOfWork = unitOfWork;
        _time = time;
    }

    /// <remarks>
    /// The node and the first line of its history are written together: a node whose creation went
    /// unrecorded would have a history that starts in the middle.
    /// </remarks>
    public async Task<CreatedNode> Handle(
        CreateConfigNodeCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        GroupingNode parent = await _locator.LoadGroupingNode(command.Parent, cancellationToken);
        await _access.Demand(command.By, parent.Id, command.Parent, NodeRight.CreateNodes, cancellationToken);

        ConfigNode childNode = parent.CreateChildConfig(command.Name, command.By, _time.GetUtcNow());

        await _unitOfWork.ExecuteAsync(
            async ct =>
            {
                await _configNodes.Add(childNode, ct);

                (IList<IDomainEvent> recordableEvents, IList<IDomainEvent> otherEvents) =
                    Helpers.EventsFrom(parent, childNode).Split(NodeChangesRecorder.CanHandle);
                
                if (otherEvents.Any())
                {
                    throw new UnprocessedEventsException(otherEvents);
                }

                await _changes.Record(recordableEvents, ct);
            },
            cancellationToken);

        NodePath childPath = command.Parent.Append(command.Name);
        return new CreatedNode(childNode.Id, childPath);
    }
}