using org.g14.Configurino.Domain.Abstractions;

namespace org.g14.Configurino.Application;

/// <summary>
/// Processes domain events
/// </summary>
public interface IEventProcessor
{
    /// <summary>
    /// Can this <see cref="IEventProcessor"/> handle the given event?
    /// </summary>
    bool WillHandle(IDomainEvent @event, CancellationToken cancellationToken = default);
    
    Task Process(IDomainEvent e, CancellationToken cancellationToken = default);
}