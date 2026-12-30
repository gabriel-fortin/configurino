namespace org.g14.Configurino.Domain.ConfigTree.Config;

/// <summary>One key being given a value (or its value being removed) as part of a change set.</summary>
public sealed record KeyAssignment
{
    public KeyAssignment(EntryKey key, EntryValue? newValue)
    {
        ArgumentNullException.ThrowIfNull(key);

        Key = key;
        NewValue = newValue;
    }

    public EntryKey Key { get; }

    public EntryValue? NewValue { get; }

    public override string ToString() => $"{Key} = {NewValue}";

    public void Deconstruct(out EntryKey key, out EntryValue? newValue)
    {
        key = Key;
        newValue = NewValue;
    }
}
