using org.g14.Configurino.Domain.Abstractions;

namespace org.g14.Configurino.Application;

/// <summary>
/// Some of the domain events were not processed
/// </summary>
public class UnprocessedEventsException : UseCaseException
{
    public UnprocessedEventsException(IEnumerable<IDomainEvent> domainEvent) : base(BuildMessage(domainEvent))
    {
    }

    private static string BuildMessage(IEnumerable<IDomainEvent> domainEvents)
    {
        string stringedTypes = string.Join(", ", domainEvents.Select(x => x.GetType().Name));
        return $"Unprocessed events: {stringedTypes}";
    }
}