
Immediate TODOs (ignore if you're AI):
- Replace `ResolveGroupingId` and `ResolveConfigId` with `ResolveId`.
  (maybe) Make `NodeKind` a `[Flags]` enum or find some other way to resolve "any" node kind.
- (maybe) Rename `NodeRight` to just `Right`
- (to consider) Remove the retires and let the client decide if they want to retry.
- Rename `NodeAccessList.For` to `NodeAccessList.CreateFor` to make it clearer it creates a new one and doesn't find an existing one
- (maybe) Have a `INodeAccessListRepository.SaveOrUpdate` instead of separate `Save` and `Add` (only if it doesn't make it more difficult with EF Core)
- mention (in README probably) that the Application layer contains use cases (as handlers)

# Goals

- [ ]  Client library
  + [ ]  Registers which config keys can be set remotely (this is explicit for security reasons; developer has to choose wisely)
  + [ ]  Gets values for all registered config keys from a location in the tree of configs
  + [ ]  client can set min and max values for any registered setting
  + [ ]  allow various fallback strategies - if cannot retrieve remote values: use last value (cached from remote) or use original value from appsettings
  + [ ]  integrate with `IConfiguration`
- [ ]  Core logic for tree of groups and configs
- [ ]  Web app for editing configs
- [ ]  Authentication using AD (for humans) and API keys (for client applications)
- [ ]  Access to each tree location is ACL-protected (with inheritance but maybe not all rights are inherited)
- [ ]  Conventions for how to organise groupings
- [ ]  Audit of every change (what changed, when, and by whom)

# Out of scope

- Config values can be encrypted to keep secrets – too risky, creates a single point of secret leakage.
  Use something like Azure Key Vault instead

# Later goals and tasks

- Allow to move/rename nodes. This will need a way to have two functioning locations having "the same" config. 
Otherwise, that would break client applications until they get updated. The "two parallel locations" could be 
solved in many ways. It could be a clone of the original config. Or the original location could become an alias 
for the new location. 
- Allow to delete nodes. Can a Config Node be always removed or only if it was not used in some time? 
Can a Grouping Node be always removed or only if there are no descendant Config Nodes? 

# Notes and thoughts

(maybe) Having rights in the root doesn't mean having rights in children. In other words, which
scopes or situations disable inheritance? (e.g. groupings)

(maybe) Project names: Composition Root, Application/Use cases, Infrastructure, Domain

### Controlling eventual concurrency & other EF goodies

This kind of code probably will be useful:
```cs
public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        ...
        // 🔥 Optimistic concurrency — this is what prevents overselling
        builder.Property(p => p.RowVersion).IsRowVersion();
        
        builder.Ignore(o => o.DomainEvents);
    }
}
```

Important nuance: DomainEventDispatcher is called from inside SaveChangesAsync, which is itself inside the request's DI scope. If you resolve IUnitOfWork/AppDbContext inside the handler, it will be the same DbContext instance — meaning the handler's SaveChangesAsync joins the request's transaction. That's actually fine in many systems (it becomes a single UoW again), but it defeats the point of Option B.

For true eventual consistency, the handler needs a separate scope. The cleanest way is to make the dispatcher open a new scope per handler:
```csharp
// Infrastructure/Events/DomainEventDispatcher.cs — scope-aware version
public class DomainEventDispatcher : IDomainEventDispatcher
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DomainEventDispatcher> _logger;

    public DomainEventDispatcher(IServiceScopeFactory scopeFactory, ILogger<DomainEventDispatcher> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken ct = default)
    {
        foreach (var domainEvent in domainEvents)
        {
            // 🔥 Fresh scope → fresh DbContext → separate transaction
            using var scope = _scopeFactory.CreateScope();
            var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(domainEvent.GetType());
            var handlers = scope.ServiceProvider.GetServices(handlerType);

            foreach (var handler in handlers)
            {
                var method = handlerType.GetMethod(nameof(IDomainEventHandler<IDomainEvent>.HandleAsync))!;
                await (Task)method.Invoke(handler, new object[] { domainEvent, ct })!;
            }
        }
    }
}
```


If a value object contains only a single primitive value (such as a strongly-typed ID Numero wrapping 
a decimal), you can use a Value Converter to map it to a single column, avoiding nested column expansion:
```csharp
modelBuilder.Entity<Facturacion>()
    .Property(f => f.Numero)
    .HasConversion(
        numero => numero.NumeroId,
        id => new Numero(id)
    );
```


Do not use `HasOne`/`HasMany` to configure value objects: these APIs are for foreign key relationships 
between entities. Value objects must use ComplexProperty or `OwnsOne`/`OwnsMany`.
- LINQ query translation: after configuring `OwnsOne` or `ComplexProperty`, expressions like 
`f.NumeroNpca.NumeroId == 441268` can be correctly translated to column queries.

===========


todo (maybe): check that nodes have a 'fullpath'; check that newly created nodes get the 'fullpath' set  
todo: We might want Grouping Nodes to have a collection of child nodes' ids. Or might find them by parentId. To be seen
TODO: Changes should always be done via the aggregate root (not directly on children). Otherwise validation might 
    be skipped or invariants not maintained.
todo: address "No expected version on person edits" from README's Known Gaps
todo: the "A rollback mixing restored and cleared keys produces two change sets" Known Gap needs investigating. 
    Does it still produce two change sets?
        + remove .ClearValues, extend .SetValues to accept an "unset" flag/value or something similar
todo: when close to testing: implement a NoOpAccessGuard and remove ignoreAccessChecks param from the proper AccessGuard
TODO: In .Domain and .Application we cannot rely on the `Version` prop having the value we set; it will be set by the 
    database. Therefore, we should not return it (unless re-read from the database)
    Careful: are we introducing a SQL Server-specific requirement/quirk?
todo: (optimisation) `.Resolve`, `.GetAncestry` and other methods might result in multiple database calls
    which maybe could be avoided
todo: add logging, for example:
        + warnings on concurrency exception (it's a useful indicator if we start seeing many of those in the logs)
        + warnings on UoW commits failing because of user (another indicator of when improvements can be made)
todo: Add a use case for reading a Grouping Node history (similar to reading Config node history?)
todo: When Grouping Node gets more modifying methods, those would need to results in change history records
todo: in Domain: try to move repositories from Repositories folder to feature folders
todo: (maybe) actor: instead of passed as param, retrieved from a Security service
TODO: Handle exceptions in use cases. Use cases need to inform the caller if it was either: an input 
    problem (invalid data when parsing inputs in use case); a deeper input problem (like some broken 
    business rule reported by the Domain or Application - e.g.n o permission, concurrent modification); 
    unhandled Domain or Application exception ("something went wrong in Domain/Application"); or 
    some other error.
    Informing the caller - via a special exception which has: error message, reason (validation, 
    business rules, unknown)
todo: Do I have a mix-up between Role and Rights?
todo: (maybe) (simplification) Use ConfigNode where ConfigSnapshot is used currently. Similarly, remove ConfigKeyView?
    Since .Application always returns DTOs, there's no risk a .Domain object would be exposed
todo: if possible, remove ConfigSnapshot and use domain objects instead
todo: To enable EF Core storage, ConfigNode._entries must become a list 
    or a Value Converter need to be created (`.HasConversion` on the model builder). 
todo: reorganise ConfigTree
    + split files containing multiple types; and use file nesting in the solution explorer
    + maybe rename some types (ValueKind->EntryValueKind?/ValueType?)
todo: move shared VOs to a SharedValueObjects folder (or just ValueObjects in the root)
