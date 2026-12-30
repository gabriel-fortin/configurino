using org.g14.Configurino.Application.Access;
using org.g14.Configurino.Application.History;
using org.g14.Configurino.Application.Nodes;
using org.g14.Configurino.Domain.Abstractions;
using org.g14.Configurino.Domain.Access;
using org.g14.Configurino.Domain.ConfigTree;
using org.g14.Configurino.Domain.ConfigTree.Changes;
using org.g14.Configurino.Domain.ConfigTree.Config;
using org.g14.Configurino.Domain.Repositories;

namespace org.g14.Configurino.Application.Config.ClearValues;

public sealed class ClearValuesHandler
{
    private readonly NodeLocator _locator;
    private readonly AccessGuard _access;
    private readonly IConfigNodeRepository _configNodes;
    private readonly NodeChangesRecorder _changesRecorder;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _time;

    public ClearValuesHandler(
        NodeLocator locator,
        AccessGuard access,
        IConfigNodeRepository configNodes,
        NodeChangesRecorder changesRecorder,
        IUnitOfWork unitOfWork,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(locator);
        ArgumentNullException.ThrowIfNull(access);
        ArgumentNullException.ThrowIfNull(configNodes);
        ArgumentNullException.ThrowIfNull(changesRecorder);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(time);

        _locator = locator;
        _access = access;
        _configNodes = configNodes;
        _changesRecorder = changesRecorder;
        _unitOfWork = unitOfWork;
        _time = time;
    }

    /// <returns>The version the node is at once the values have been cleared.</returns>
    public async Task<int> Handle(ClearValuesCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return await _unitOfWork.ExecuteAsync(
            async ct =>
            {
                ConfigNode node = await _locator.LoadConfigNode(command.Path, ct);
                await _access.Demand(command.By, node.Id, command.Path, NodeRight.EditValues, ct);

                int versionBefore = node.Version;

                KeyAssignment[] keyClearings = command.Keys.Select(key =>
                {
                    // assigning null means clearing the value
                    return new KeyAssignment(key, null);
                }).ToArray();
                node.SetValues(keyClearings, command.By, _time.GetUtcNow(), ChangeReason.Manual(command.Note));

                if (node.Version == versionBefore)
                {
                    return node.Version;
                }

                IList<IDomainEvent> recordableEvents = node.DequeueDomainEvents()
                    .Where(NodeChangesRecorder.CanHandle)
                    .ToList();

                await _changesRecorder.Record(recordableEvents, ct);

                return node.Version;
            },
            cancellationToken);
    }
}