A remote configuration system.


# How this service works

Two kinds of actors use the service, and they divide the work between them:

- a **client application** decides which config keys exist and what type each one holds, and reads
  their values
- a **person** decides what values those keys hold, manages permissions on nodes

A typical flow:

1. A person creates a config node for a service, for example `website A / service 1`.
2. The person gives the service's application the `ClientApp` role on that node.
3. When the application starts, it registers its keys. For example, `logging:level` holds a string and
   `feature_alpha` holds a boolean.
4. A person sets values for those keys.
5. The application reads the whole configuration and keeps checking for changes.

The service does not treat people and applications differently. Both are referred to as an actor. 
What an actor can do depends only on the role it has on a node (see "Roles" below).

### What a client application can do

- **Register its keys.** The application sends a list of selected keys, each with a type: string,
  integer (64-bit) or boolean. Key names are case-insensitive. They can hold letters, digits, `.`, `:`,
  `_` and `-`, so names like `db.pool.size` or `Logging:Level` work as they are. Each registration is
  compared with what is already registered:
  - a new key is added, with no value
  - a key that is no longer declared is kept but marked **obsolete**. An older version of the application
    may still be running and reading it. Its value is kept, but nobody can change it.
  - an obsolete key that is declared again becomes active, with the value it had
  - a key declared with a different type takes the new type and **loses its value**, so a value of the
    wrong type is never served. A registration can only clear a value in this way.

  Registering the same keys again changes nothing and leaves no trace in the history. Many instances of
  an application can safely register every time they start.
- **Read the whole configuration** in a node in one request. It gets every key, including obsolete ones, with its
  type, status and value, plus who last changed it and when. It also gets a version number. Sending the
  version back next time gets a short "not modified" answer if nothing has changed, so checking often is
  cheap.
- **Read a single key.** The answer says whether the key is unknown (never registered), registered but
  not set, or set to a value.

A client application cannot set values, see the change history or browse the tree.

### What a person can do

What a person can do depends on their role:

- **Browse the tree**: see what each node holds.
- **Read a configuration**, the same way an application does.
- **Set and clear values** of registered, active keys. A value must have the key's type. Several keys
  can be changed together as one change, with an optional note saying why. Saving without changing
  anything records nothing.
- **Read the change history** of a config node, and **roll back** a past change (see "Change history"
  below).
- **Create grouping and config nodes** under a grouping node. Allows to build a tree of configs
- **Manage permissions**: see who has which role on a node, and give or change roles.
- **See their own rights** on a node, so a screen can offer only the actions that are allowed.

A person cannot add, remove or retype keys. Only the client application's registration can change them.

### Roles

A role is given on a node, and it also applies to everything below that node.

| Role        | Browse | Read config | Read history | Edit values | Create nodes | Manage permissions | Register keys |
|-------------|:------:|:-----------:|:------------:|:-----------:|:------------:|:------------------:|:-------------:|
| `Reader`    |   ✓    |      ✓      |      ✓       |             |              |                    |               |
| `Editor`    |   ✓    |      ✓      |      ✓       |      ✓      |              |                    |               |
| `Owner`     |   ✓    |      ✓      |      ✓       |      ✓      |      ✓       |         ✓          |               |
| `ClientApp` |        |      ✓      |              |             |              |                    |       ✓       |

`NoAccess` removes a role given on a node. Rights from roles given higher up the tree still apply.

On a fresh installation, the first actor to use the service becomes `Owner` of the whole tree. 
Therefore it's important that a human makes this first call by opening the web admin site.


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


# Change history (audit)

Every change to a config node is recorded, so you can always tell who changed what, when, and why.

Changes are recorded in change sets. A change set holds everything one operation changed. A person who
edits five keys and presses save makes one change set. Each one records:

- who made the change (a person, or a client application registering its keys)
- when it was made, and the version of the node it produced
- why it was made: a manual edit (with an optional note), a rollback, a key registration, or the node's
  creation
- every value that changed, with its old and new value (or "not set")
- for a registration, every key that was added, made obsolete, brought back, or given a new type, and
  any values that a type change cleared

A history is never edited. Nothing is changed or removed after it is written. A change is recorded in the
same transaction as the change itself, so a change cannot happen without being recorded. A history belongs
to the node itself, not to its path, so it stays with the node whatever the node is later called.

The history of a config node is read newest first, one page at a time (up to 500 change sets per page).
You can also open a single change set. Reading the history needs the `ReadHistory` right, which the
`Reader`, `Editor` and `Owner` roles have.

### Rolling back

A change set made by a person can be rolled back. The rollback puts each key back to the value it had
before that change, and clears the keys that had no value then. A rollback is a new change set with the
reason "rollback of <change set>", so the history shows the undo and keeps the original change. A
rollback needs the `EditValues` right.

A rollback is refused when:

- any of its keys was changed again later. Putting the old value back would silently overwrite the later
  edit.
- the change set changed the keys themselves (a registration). The client application owns which keys
  exist, so a person cannot undo that.

### Permission changes

Every role given on a node is recorded too. The record holds who received it, the role they had before
and the role they have now, who gave it, and when. Like value changes, permission changes are recorded in
the same transaction as the change. There is no way to read them back yet (see "Known gaps").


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

### How to develop the `.Domain` project (to maintain its DDD style)

The Domain project is built using the Domain Driven Design (DDD) approach. Functionality is spread 
across aggregates which don't overlap in responsibility nor communicate with each other (that's what 
the Application layer is for). An aggregate is composed of an aggregate root (which is the only entry 
point for modifications) and can be composed of sub-elements made of value objects (which are 
immutable).

Value objects are `public` `record`s, and they are immutable. Their properties don't have public 
setters – usually `{ get; private init; }`. To "change" a value object, a `public` method creates 
a new instance with the new values – for example using `this with { … }`; the original instance it 
was called on stays as it was. Keeping the `init` accessors `private` means only the value object 
itself can use `with`, so its checks always run. Making a copy, ensures any holder of the object 
doesn't get their value changed unexpectedly.

Aggregate roots are `public` and they expose the public contract of the aggregate through `public` 
methods. As value objects are immutable, to "change" them, the root creates new modified instances 
and replaces the originals with the new instances.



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