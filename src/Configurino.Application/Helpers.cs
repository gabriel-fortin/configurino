using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using org.g14.Configurino.Domain.Abstractions;

namespace org.g14.Configurino.Application;

public static class Helpers
{
    extension<T>(IEnumerable<T> collection)
    {
        public (IList<T>, IList<T>) Split(Func<T, bool> predicate)
        {
            var mainResult = new List<T>();
            var secondaryResult = new List<T>();
            
            foreach (T item in collection)
            {
                if (predicate(item))
                {
                    mainResult.Add(item);
                }
                else
                {
                    secondaryResult.Add(item);
                }
            }

            return (mainResult, secondaryResult);
        }
    }

    public static IEnumerable<IDomainEvent> EventsFrom(params List<AggregateRoot> aggregates)
    {
        return aggregates.SelectMany(x => x.DequeueDomainEvents());
    }
    
}