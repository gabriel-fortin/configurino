using org.g14.Configurino.Domain.ConfigTree.Config;

namespace org.g14.Configurino.Domain.Exceptions;

public class EnumArgumentOutOfRangeException : ArgumentOutOfRangeException
{
    public EnumArgumentOutOfRangeException(string? paramName) : base(paramName)
    {
    }

    public static void ThrowIfOutOfRange<TEnum>(TEnum? maybeValue, string? paramName) where TEnum : struct, Enum
    {
        if (maybeValue is null) return;
        ThrowIfOutOfRange(maybeValue.Value, paramName);
    }
    
    public static void ThrowIfOutOfRange<TEnum>(TEnum value, string? paramName) where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new EnumArgumentOutOfRangeException(paramName);
        }
    }
}