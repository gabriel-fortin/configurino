using org.g14.Configurino.Domain.ConfigTree.Config;
using org.g14.Configurino.Domain.ConfigTree.Nodes;

namespace org.g14.Configurino.Domain.ConfigTree;

/// <summary>
/// Everything a client application needs from a config node in one read: the whole key set and the
/// version it was read at.
/// </summary>
/// <remarks>
/// <see cref="Version"/> is what a client sends back to ask "has anything changed since?", so polling
/// costs almost nothing when the answer is no.
/// </remarks>
public sealed record ConfigSnapshot
{
    private readonly ConfigEntry[] _keys;

    public ConfigSnapshot(NodeId nodeId, int version, IReadOnlyCollection<ConfigEntry> keys)
    {
        ArgumentNullException.ThrowIfNull(nodeId);
        ArgumentNullException.ThrowIfNull(keys);
        ArgumentOutOfRangeException.ThrowIfNegative(version);

        NodeId = nodeId;
        Version = version;
        _keys = [.. keys];
    }

    public NodeId NodeId { get; }

    public int Version { get; }

    /// <summary>
    /// Every key, obsolete ones included. They are kept deliberately: an older deployment still running
    /// may be reading a key the newest build stopped declaring, and dropping it here would break exactly
    /// the compatibility that keeping obsolete keys exists to provide.
    /// </summary>
    public IReadOnlyList<ConfigEntry> Keys => _keys;

    public IEnumerable<ConfigEntry> ActiveKeys => _keys.Where(key => key.Status == KeyStatus.Active);

    // Written by hand because the generated equality would compare the key array by reference.
    public bool Equals(ConfigSnapshot? other) =>
        other is not null
        && NodeId == other.NodeId
        && Version == other.Version
        && _keys.SequenceEqual(other._keys);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(NodeId);
        hash.Add(Version);

        foreach (var key in _keys)
        {
            hash.Add(key);
        }

        return hash.ToHashCode();
    }
}
