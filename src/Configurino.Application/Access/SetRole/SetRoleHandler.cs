using org.g14.Configurino.Application.Nodes;
using org.g14.Configurino.Domain.Abstractions;
using org.g14.Configurino.Domain.Access;
using org.g14.Configurino.Domain.ConfigTree.Nodes;
using org.g14.Configurino.Domain.Exceptions;
using org.g14.Configurino.Domain.Repositories;

namespace org.g14.Configurino.Application.Access.SetRole;

public sealed class SetRoleHandler
{
    private readonly NodeLocator _locator;
    private readonly AccessGuard _access;
    private readonly INodeAccessListRepository _accessLists;
    private readonly AccessChangesRecorder _changes;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _time;

    public SetRoleHandler(
        NodeLocator locator,
        AccessGuard access,
        INodeAccessListRepository accessLists,
        AccessChangesRecorder changes,
        IUnitOfWork unitOfWork,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(locator);
        ArgumentNullException.ThrowIfNull(access);
        ArgumentNullException.ThrowIfNull(accessLists);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(time);

        _locator = locator;
        _access = access;
        _accessLists = accessLists;
        _changes = changes;
        _unitOfWork = unitOfWork;
        _time = time;
    }

    /// <returns>
    /// The version the node's access list is at once the role has been set; 0 when the node has none,
    /// as nothing was ever set there and <see cref="Role.NoAccess"/> has nothing to take away.
    /// </returns>
    /// <remarks>Throws <see cref="ConcurrencyConflictException"/> (and maybe more exceptions)</remarks>
    public async Task<int> Handle(SetRoleCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return await _unitOfWork.ExecuteAsync(
            async ct =>
            {
                NodeId nodeId = await _locator.ResolveId(command.Path, ct);
                await _access.Demand(command.By, nodeId, command.Path, NodeRight.ManagePermissions, ct);

                NodeAccessList? stored = await _accessLists.Find(nodeId, ct);
                NodeAccessList list = stored ?? NodeAccessList.For(nodeId);
                int versionBefore = list.Version;

                list.SetRole(command.Subject, command.Role, command.By, _time.GetUtcNow());

                if (list.Version == versionBefore)
                {
                    return list.Version;
                }

                if (stored is null)
                {
                    await _accessLists.Add(list, ct);
                }
                else
                {
                    await _accessLists.Save(list, ct);
                }

                IEnumerable<IDomainEvent> recorded =
                    list.DequeueDomainEvents().Where(AccessChangesRecorder.CanHandle);

                await _changes.Record(recorded, ct);

                return list.Version;
            },
            cancellationToken);
    }
}