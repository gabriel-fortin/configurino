using org.g14.Configurino.Application.Access;
using org.g14.Configurino.Application.History;
using org.g14.Configurino.Application.Nodes;
using org.g14.Configurino.Domain.Abstractions;
using org.g14.Configurino.Domain.Access;
using org.g14.Configurino.Domain.ConfigTree;
using org.g14.Configurino.Domain.ConfigTree.Nodes;
using org.g14.Configurino.Domain.Exceptions;
using org.g14.Configurino.Domain.Repositories;

namespace org.g14.Configurino.Application.Config.RegisterKeys;

public sealed class RegisterKeysHandler
{
    private readonly NodeLocator _locator;
    private readonly AccessGuard _access;
    private readonly IConfigNodeRepository _configNodes;
    private readonly NodeChangesRecorder _changesRecorder;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _time;

    public RegisterKeysHandler(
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

    /// <returns>The version the node is at once the registration has been applied.</returns>
    /// <remarks>Throws <see cref="ConcurrencyConflictException"/> (and maybe more exceptions)</remarks>
    public async Task<int> Handle(RegisterKeysCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return await _unitOfWork.ExecuteAsync(
            async ct =>
            {
                NodeId nodeId = await _locator.ResolveConfigId(command.Path, ct);
                await _access.Demand(command.By, nodeId, command.Path, NodeRight.RegisterKeys, ct);

                ConfigNode node = await _locator.LoadConfigNode(command.Path, ct);
                int versionBefore = node.Version;

                node.RegisterKeys(command.Keys, command.By, _time.GetUtcNow());

                if (node.Version == versionBefore)
                {
                    return node.Version;
                }

                await _configNodes.Save(node, ct);

                IEnumerable<IDomainEvent> recorded =
                    node.DequeueDomainEvents().Where(NodeChangesRecorder.CanHandle);

                await _changesRecorder.Record(recorded, ct);

                return node.Version;
            },
            cancellationToken);
    }
}