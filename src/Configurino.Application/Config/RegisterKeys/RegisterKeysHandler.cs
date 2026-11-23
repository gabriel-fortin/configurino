using org.g14.Configurino.Application.Access;
using org.g14.Configurino.Application.History;
using org.g14.Configurino.Application.Nodes;
using org.g14.Configurino.Domain.Abstractions;
using org.g14.Configurino.Domain.Access;
using org.g14.Configurino.Domain.Exceptions;
using org.g14.Configurino.Domain.Repositories;

namespace org.g14.Configurino.Application.Config.RegisterKeys;

public sealed class RegisterKeysHandler
{
    /// <summary>
    /// How many times the whole load-apply-save is tried. Registration is idempotent, so trying again after
    /// a conflict is always safe; the bound only stops a pathological pile-up from spinning forever.
    /// </summary>
    public const int MaxAttempts = 3;

    private readonly NodeLocator _locator;
    private readonly AccessGuard _access;
    private readonly IConfigNodeRepository _configNodes;
    private readonly NodeChangesRecorder _changes;
    private readonly IUnitOfWork _unitOfWork;
    private readonly TimeProvider _time;

    public RegisterKeysHandler(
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

    /// <returns>The version the node is at once the registration has been applied.</returns>
    public async Task<int> Handle(RegisterKeysCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var nodeId = await _locator.ResolveConfigId(command.Path, cancellationToken);
        await _access.Demand(command.By, nodeId, command.Path, NodeRight.RegisterKeys, cancellationToken);

        for (var attempt = 1; ; attempt++)
        {
            var node = await _locator.LoadConfigNode(command.Path, cancellationToken);
            var versionBefore = node.Version;

            node.RegisterKeys(command.Keys, command.By, _time.GetUtcNow());

            if (node.Version == versionBefore)
            {
                return node.Version;
            }

            try
            {
                return await _unitOfWork.ExecuteAsync(
                    async ct =>
                    {
                        await _configNodes.Save(node, ct);

                        IEnumerable<IDomainEvent> recorded =
                            node.DequeueDomainEvents().Where(NodeChangesRecorder.CanHandle);

                        await _changes.Record(recorded, ct);

                        return node.Version;
                    },
                    cancellationToken);
            }
            catch (ConcurrencyConflictException) when (attempt < MaxAttempts)
            {
                // someone else moved the node on; start again from what is stored now
            }
        }
    }
}
