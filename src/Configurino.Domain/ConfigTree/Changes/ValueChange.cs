using org.g14.Configurino.Domain.ConfigTree.Config;

namespace org.g14.Configurino.Domain.ConfigTree.Changes;

/// <summary>
/// A record of the fact that a <see cref="ConfigEntry"/> changed its value.
/// [NewValue Object]
/// </summary>
public sealed record ValueChange
{
    public ValueChange(EntryKey key, EntryValue? previous, EntryValue? current)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (previous == current)
        {
            throw new ArgumentException($"Key '{key}' did not actually change.", nameof(current));
        }

        Key = key;
        Previous = previous;
        Current = current;
    }

    public EntryKey Key { get; }

    /// <summary>What the key held before, or <c>null</c> if it held nothing.</summary>
    public EntryValue? Previous { get; }

    /// <summary>What the key holds now, or <c>null</c> if it has been cleared.</summary>
    public EntryValue? Current { get; }

    public bool HadValue => Previous is not null;

    public bool HasValue => Current is not null;

    public override string ToString() =>
        $"{Key}: {Previous?.ToString() ?? "not set"} -> {Current?.ToString() ?? "not set"}";

    public void Deconstruct(out EntryKey key, out EntryValue? previousValue, out EntryValue? currentValue)
    {
        key = Key;
        previousValue = Previous;
        currentValue = Current;
    }
}
