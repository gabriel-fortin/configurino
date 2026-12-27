using org.g14.Configurino.Application.Access;
using org.g14.Configurino.Application.History;
using org.g14.Configurino.Application.Nodes;
using org.g14.Configurino.Domain.Abstractions;
using org.g14.Configurino.Domain.Access;
using org.g14.Configurino.Domain.ConfigTree;
using org.g14.Configurino.Domain.ConfigTree.Nodes;
using org.g14.Configurino.Domain.Repositories;

namespace org.g14.Configurino.Application.Tree.CreateGroupingNode;

public sealed class CreateGroupingNodeHandler
{
    private readonly NodeLocator _locator;
    private readonly AccessGuard _access;
    private readonly IGroupingNodeRepository _groupingNodes;
    private readonly NodeChangesRecorder _changes;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _time;

    public CreateGroupingNodeHandler(
        NodeLocator locator,
        AccessGuard access,
        IGroupingNodeRepository groupingNodes,
        NodeChangesRecorder changes,
        IUnitOfWork unitOfWork,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(locator);
        ArgumentNullException.ThrowIfNull(access);
        ArgumentNullException.ThrowIfNull(groupingNodes);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(time);

        _locator = locator;
        _access = access;
        _groupingNodes = groupingNodes;
        _changes = changes;
        _unitOfWork = unitOfWork;
        _time = time;
    }

    /// <summary>
    /// Creates a grouping node and records that event in the change log
    /// </summary>
    public async Task<CreatedNode> Handle(
        CreateGroupingNodeCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return await _unitOfWork.ExecuteAsync(
            async ct =>
            {
                GroupingNode parent = await _locator.LoadGroupingNode(command.Parent, ct);
                await _access.Demand(command.By, parent.Id, command.Parent, NodeRight.CreateNodes, ct);

                GroupingNode childNode = parent.CreateChildGroup(command.Name, command.By, _time.GetUtcNow());
                await _groupingNodes.Add(childNode, ct);

                IList<IDomainEvent> recordableEvents = Helpers.EventsFrom(parent, childNode)
                    .Where(NodeChangesRecorder.CanHandle)
                    .ToList();
                await _changes.Record(recordableEvents, ct);

                NodePath childPath = command.Parent.Append(command.Name);
                return new CreatedNode(childNode.Id, childPath);
            },
            cancellationToken);
    }
}
