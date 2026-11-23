using org.g14.Configurino.Domain.Abstractions;

namespace org.g14.Configurino.Application;

public class EventDispatcher(IReadOnlyCollection<IEventProcessor> eventProcessors)
{
    private readonly Queue<IDomainEvent> _events = [];

    /// <summary>
    /// Offers events from the provided aggregates to event processors
    /// </summary>
    public async Task DispatchEventsFrom(params AggregateRoot[] aggregates)
    {
        // If we require it, this is a place where we could create a new scope for each event/handler
        // combination and have a separate unit of work for the handling of each event/handler combo.
        // (IServiceScopeFactory.CreateScope)
        // (the unit of work is most likely going to be defined by a DbContext)

        List<IDomainEvent> events = aggregates.SelectMany(x => x.DequeueDomainEvents()).ToList();
        var tasks = new List<Task>();
        
        foreach (IDomainEvent ev in events)
        {
            foreach (var processor in eventProcessors.Where(x => x.WillHandle(ev)))
            {
                tasks.Add(processor.Process(ev));
            }
        }
        
        await Task.WhenAll(tasks);
    }
    
    // TODO: do something with exceptions thrown by event processors?
}