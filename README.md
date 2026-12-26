A remote configuration system.

# How configuration is organised

Configurations are kept in a tree where they can be grouped. 'Grouping' nodes are used for
keeping together different sets of config that are related; for example:

```
ROOT
 ├── website A [grouping]
 │   └── service 1 [config]
 │        – Logging:Level = "Info"
 │        – Feature_Alpha = true
 └── website B [grouping]
```

The following node types can exist in the tree:

- grouping – for organising related configs (for example for grouping permissions)
- config – a set of configuration values (like an appsettings file)




# [tech] File organisation in ConfigTree/
```
  ConfigTree/
  ├── GroupingNode.cs          |the two aggregate roots stay at the top,
  ├── ConfigNode.cs            |where you can't miss them
  ├── ConfigSnapshot.cs        what ConfigNode hands a client (+ ConfigKeyView)
  │
  ├── Nodes/                   identity and addressing, shared by both aggregates
  │   └ ...
  │
  ├── Config/                  what a config node is made of
  │   ├── KeyDeclaration.cs    registration input
  │   ├── KeyAssignment.cs     edit input
  │   ├── KeyReadResult.cs     read output
  │   └ ...
  │
  ├── Changes/                 the vocabulary of "something changed"
      └ ...
```


# Security

Only config keys selected by the (developer of the) client application are registered in the service. 
This allows to minimise damage in the case of the service's compromise. The developer has to decide 
which config keys can be safely set from outside – i.e. which keys will not cause too much damage if 
set by an attacker. 
In particular, keys holding secrets should be avoided. Although selecting one is not the same as 
leaking that secret, it opens the way for a brute-force attack.
An additional mitigation lies in the possibility to set minimal and maximal values for a key.


# [tech] Design decisions

### Unit of work boundary

The current decision is for all changes made in a handler (use case) to happen within a single unit of work. 
This means that changes withing aggregates are committed to storage in an all-or-nothing fashion 
(assuming that the underlying storage mechanism allows it, e.g. SQL server via EF Core).

Domain events produced by aggregates are generally not handled in any way. They are available to 
an Application layer handlers if it needs them for its own business logic.

If this project grows (either in terms of code quantity or the expected throughput) then it might become 
necessary to handle changes to each changed aggregate in a separate unit of work. To avoid data loss 
on app crash, to-be-handled events/changes might need to be persisted (e.g. SQL table or Hangfire).


### Saving changes and detecting concurrent writes

Repositories have `Find` and `Add`, but no `Save`/`Update`. The unit of work keeps track of every aggregate
loaded or added inside it, and writes the changed ones when it commits.

A changed aggregate is written only if storage still holds the `Version` it was loaded at; otherwise the
commit fails with `ConcurrencyConflictException`. The EF Core's `.IsRowVersion()` method allows 
to do that for SQL Server.


# [tech] Known gaps

Things the domain and application layers deliberately leave open for now:

- **No way to rebuild a `ConfigNode` or a `NodeAccessList` from stored state.** Their constructors are private
  and always start at version 0, so Infrastructure will need a rehydration path (an internal factory or a
  persistence-state type). The in-memory test store keeps live instances meanwhile.
- **Permissions are deliberately simple.** They are given to single actors (no groups), always reach every
  node below, cannot be blocked further down, and there are no denials.
- **Whoever uses a fresh installation first owns it.** Creating the root needs no permission, and the first
  caller is made `Owner` of the whole tree. The same goes for whoever next ensures a root left without an
  access list. A deployment should make that first call itself, before anyone else can reach it.
- **`ManagePermissions` is as good as owning the node.** Whoever holds it may set any role, including roles
  with rights they do not hold themselves.
- **A refusal reveals that a node exists.** A path is resolved before access is checked, so a missing node
  answers "not found" and an existing one "access denied" (or "wrong kind"), whoever asks.
- **No read model for the permission history.** `RoleSet` events are raised and the
  repository records them, but nothing reads them back yet the way `IConfigChangeLog` does for config changes.
- **No cheap "version only" read.** `GetConfigSnapshot` with a known version still loads the whole aggregate.
  Add a dedicated read port only if polling load shows it matters.
- **No expected version on person edits.** `SetValues`/`ClearValues` are checked against the stored version
  at save time, but not against the version the person was looking at, so an edit made from a stale screen
  is applied rather than rejected.
- **A rollback mixing restored and cleared keys produces two change sets.** The domain has no operation that
  sets some keys and clears others as one change, so both are applied and saved atomically in one `Save`,
  but they appear as two history entries sharing the same rollback reason.
- (A2 from swirling puppy) **When writes happen is not defined.** `EnsureRootHandler` catches exceptions
  from `Add` as if the write happens right away.