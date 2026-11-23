using org.g14.Configurino.Application.Access;
using org.g14.Configurino.Domain.Abstractions;
using org.g14.Configurino.Domain.Access;
using org.g14.Configurino.Domain.ConfigTree;
using org.g14.Configurino.Domain.ConfigTree.Nodes;
using org.g14.Configurino.Domain.Exceptions;
using org.g14.Configurino.Domain.Repositories;

namespace org.g14.Configurino.Application.Tree.EnsureRoot;

public sealed class EnsureRootHandler
{
    private readonly IGroupingNodeRepository _groupingNodes;
    private readonly INodeAccessListRepository _accessLists;
    private readonly AccessChangesRecorder _changes;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _time;
    private readonly List<AggregateRoot> _touchedAggregates = [];

    public EnsureRootHandler(
        IGroupingNodeRepository groupingNodes,
        INodeAccessListRepository accessLists,
        AccessChangesRecorder changes,
        IUnitOfWork unitOfWork,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(groupingNodes);
        ArgumentNullException.ThrowIfNull(accessLists);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(time);

        _groupingNodes = groupingNodes;
        _accessLists = accessLists;
        _changes = changes;
        _unitOfWork = unitOfWork;
        _time = time;
    }

    /// <remarks>
    /// <para>
    /// Deliberately checks no permission: before the root exists nobody holds any, so this is the one way
    /// in. Whoever comes first becomes the owner; from then on it gives nobody anything.
    /// </para>
    /// <para>
    /// The root and its access list are ensured one after the other, each on its own: a run that died
    /// between the two leaves a root nobody can administer, and the next caller repairs it — becoming its
    /// owner, just as the first caller would have.
    /// </para>
    /// </remarks>
    public async Task Handle(EnsureRootCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        await _unitOfWork.ExecuteAsync(async ct =>
        {
            await EnsureRootNode(command, ct);
            await EnsureRootAccessList(command, ct);

            IDomainEvent[] unexpectedEvents = [.. Helpers.EventsFrom(_touchedAggregates)];
            if (unexpectedEvents.Any())
            {
                throw new UnprocessedEventsException(unexpectedEvents);
            }
        }, cancellationToken);
    }

    private async Task EnsureRootNode(EnsureRootCommand command, CancellationToken cancellationToken)
    {
        if (await _groupingNodes.Find(NodeId.Root, cancellationToken) is not null)
        {
            return;
        }

        GroupingNode root = GroupingNode.CreateRoot(command.By, _time.GetUtcNow());
        _touchedAggregates.Add(root);

        try
        {
            await _groupingNodes.Add(root, cancellationToken);
        }
        catch (Exception)
        {
            // Another instance may have created the root between our look and our write. The root has a
            // fixed id, so that is the outcome we wanted: only a root still missing is a real failure.
            if (await _groupingNodes.Find(NodeId.Root, cancellationToken) is null)
            {
                throw;
            }
        }
    }

    private async Task EnsureRootAccessList(EnsureRootCommand command, CancellationToken cancellationToken)
    {
        if (await _accessLists.Find(NodeId.Root, cancellationToken) is not null)
        {
            return;
        }

        NodeAccessList list = NodeAccessList.For(NodeId.Root);
        list.SetRole(command.By, Role.Owner, command.By, _time.GetUtcNow());
        _touchedAggregates.Add(list);

        try
        {
            await _unitOfWork.ExecuteAsync(
                async ct =>
                {
                    await _accessLists.Add(list, ct);

                    var (accessChanges, other) = list.DequeueDomainEvents().Split(AccessChangesRecorder.CanHandle);
                    IEnumerable<IDomainEvent> recorded =
                        list.DequeueDomainEvents().Where(AccessChangesRecorder.CanHandle);

                    await _changes.Record(accessChanges, ct);
                },
                cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            // Another instance gave the root its list first; whoever it made owner stays owner.
        }
    }
}
