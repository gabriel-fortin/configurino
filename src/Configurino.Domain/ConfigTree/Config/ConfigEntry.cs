using org.g14.Configurino.Domain.ConfigTree.Changes;
using org.g14.Configurino.Domain.Exceptions;

namespace org.g14.Configurino.Domain.ConfigTree.Config;

/// <summary>
/// One entry inside a <see cref="ConfigNode"/>.
/// The result of what a client application declared, and what value a person optionally has put in it.
/// </summary>
/// <remarks>
/// A value object of the Config Node aggregate. It never changes: each method that "changes" it returns a
/// new entry, which <see cref="ConfigNode"/> puts in place of the old one. <see cref="ConfigNode"/> is the
/// single thing allowed to move entries between states — every change there goes through one code path,
/// so a change can never be applied without being recorded.
/// </remarks>
public sealed record ConfigEntry
{
    public ConfigEntry(EntryKey name, ValueKind kind, ChangeStamp declaredAt)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(declaredAt);
        EnumArgumentOutOfRangeException.ThrowIfOutOfRange(kind, nameof(kind));

        Name = name;
        Kind = kind;
        Status = KeyStatus.Active;
        LastChange = declaredAt;
    }

    public EntryKey Name { get; }

    /// <summary>The type declared for this key. Changes only through a registration, never through an edit.</summary>
    public ValueKind Kind { get; private init; }

    public KeyStatus Status { get; private init; }

    /// <summary>The current value, or <c>null</c> when nobody has set one.</summary>
    public EntryValue? Value { get; private init; }

    /// <summary>Who last changed this key and when.</summary>
    public ChangeStamp LastChange { get; private init; }

    public ConfigEntry Reactivate(ChangeStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(stamp);

        return this with { Status = KeyStatus.Active, LastChange = stamp };
    }

    public ConfigEntry MarkObsolete(ChangeStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(stamp);

        return this with { Status = KeyStatus.Obsolete, LastChange = stamp };
    }

    /// <summary>
    /// Returns a new object having the newly declared type. Its value is unset.
    /// </summary>
    public ConfigEntry ChangeKind(ValueKind kind, ChangeStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(stamp);
        EnumArgumentOutOfRangeException.ThrowIfOutOfRange(kind, nameof(kind));

        return this with { Kind = kind, Value = null, Status = KeyStatus.Active, LastChange = stamp };
    }

    /// <summary>
    /// Returns a new object holding the new <paramref name="value"/>,
    /// or holding nothing when given <c>null</c>.
    /// </summary>
    public ConfigEntry Assign(EntryValue? value, ChangeStamp stamp)
    {
        ArgumentNullException.ThrowIfNull(stamp);

        if (value is not null && value.Kind != Kind)
        {
            throw new ArgumentException(
                $"Key '{Name}' holds {Kind}. Cannot assign {value.Kind}.",
                nameof(value));
        }

        return this with { Value = value, LastChange = stamp };
    }

    public override string ToString() => $"{Name} : {Kind} = {Value?.ToString() ?? "not set"} ({Status})";
}
