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
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _time;

    public CreateGroupingNodeHandler(
        NodeLocator locator,
        AccessGuard access,
        IGroupingNodeRepository groupingNodes,
        IUnitOfWork unitOfWork,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(locator);
        ArgumentNullException.ThrowIfNull(access);
        ArgumentNullException.ThrowIfNull(groupingNodes);
        ArgumentNullException.ThrowIfNull(time);

        _locator = locator;
        _access = access;
        _groupingNodes = groupingNodes;
        _time = time;
        _unitOfWork = unitOfWork;
    }

    public async Task<CreatedNode> Handle(
        CreateGroupingNodeCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        GroupingNode parent = await _locator.LoadGroupingNode(command.Parent, cancellationToken);
        await _access.Demand(command.By, parent.Id, command.Parent, NodeRight.CreateNodes, cancellationToken);

        GroupingNode childNode = parent.CreateChildGroup(command.Name, command.By, _time.GetUtcNow());

        return await _unitOfWork.ExecuteAsync(
            async ct =>
            {
                await _groupingNodes.Add(childNode, ct);

                IDomainEvent[] unexpectedEvents = [.. Helpers.EventsFrom(parent, childNode)];
                if (unexpectedEvents.Any())
                {
                    throw new UnprocessedEventsException(unexpectedEvents);
                }
                
                NodePath childPath = command.Parent.Append(command.Name);
                return new CreatedNode(childNode.Id, childPath);
            },
            cancellationToken);
    }
}