# Configurino — design review

## Context
The user asked for an analysis of the project's design and its shortcomings. Off limits: running tests,
reading git history, Backlog and README files. The scope is Domain + Application + tests (no Infrastructure
or host project exists yet). This document is the deliverable: findings ranked by impact, then suggested
next steps. No code changes are planned until the user picks what to address.

## A. Persistence and consistency contract (highest risk)

1. **Change tracking is implied, never written down.** Nothing in the code saves a change: `SetValuesHandler`,
   `ClearValuesHandler`, `RollbackHandler` and `RegisterKeysHandler` change the aggregate and return. They still
   inject `IConfigNodeRepository`, but they never use it. So the future `IUnitOfWork` has to act as an identity
   map plus change tracker. It must remember every aggregate loaded through any repository and the version
   each was loaded at, then write the changed ones with an optimistic check. `MarkChanged()` overwrites that
   original version, and Rollback raises it by 2. None of this is stated in `IUnitOfWork.cs` or the repository
   interfaces.
2. **When writes happen is not defined.** `EnsureRootHandler` catches exceptions from `Add` as if the write
   happens right away. If writes are deferred to commit, `NodeNameAlreadyUsedException` and
   `ConcurrencyConflictException` are raised outside those try/catch blocks. If writes are immediate, a
   failed insert aborts the open transaction in Postgres (and similar databases), so the `Find` that follows
   fails too. The remark "root and its access list are ensured … each on its own" no longer matches the single
   unit of work.
3. **Aggregates cannot be loaded from storage.** The constructors are private, the version is hard-coded to 0,
   and `_entries` is private. There is no `Restore` or rehydration factory, so the infrastructure would have to
   use reflection. Meanwhile `ConfigEntry` exposes public mutators (`Assign`, `ChangeKind`, …).
4. **The read path is costly.** `GetConfigSnapshotHandler` loads the whole aggregate before comparing
   `KnownVersion`, so "a cheap not-modified" is not true. Every request makes about 5 round-trips: `Resolve`,
   `GetKind`, `Find`, `GetAncestry`, `FindMany`. `Resolve` already walks the ancestry that `GetAncestry`
   fetches again. Client polling makes this worse.

## B. Domain behaviour

5. **Rollback is split in two.** `RollbackHandler` calls `SetValues` and then `ClearValues`. That makes two
   change sets with two `Rollback(target)` entries, and the version goes up by 2. Undoing that rollback then
   takes two rollbacks, and either half can conflict.
6. **A client app can destroy values a person set, with no way back.** A kind change in a registration
   clears the value. Any change set with schema changes is refused by Rollback, so the cleared value can only
   be recovered by hand from the log. During a rolling deploy, v1 and v2 pods take turns re-registering. Keys
   flip between obsolete and active and the kind flips back and forth, so values get wiped repeatedly. This
   fills the audit trail with noise and changes the version, so every client re-fetches.
7. **RegisterKeys is never retried after a conflict**, even though `ConcurrencyConflictException`'s docs say
   idempotent operations should be. A fleet of pods starting together will fail at startup.
8. **The root can be locked out, and whoever bootstraps first owns everything.** An Owner can set itself to
   `NoAccess` on the root, and nothing protects the last owner. `EnsureRoot` only repairs a *missing* access
   list, not an empty one. The first caller of `EnsureRoot`, even a client app, becomes owner of the whole
   tree.
9. **The tree's structure leaks.** Nodes are located before authorization, so a stranger can tell
   NotFound, NodeKindMismatch and AccessDenied apart, and use that to map the tree. This is intentional
   according to `AccessGuard`'s docs, but it is still a weakness.
10. **Roles are not first-class.** Only `NodeRight` flags are stored. `Role` has no name and no value
    equality, and it is not sealed. A UI cannot show "Editor", and redefining a role does not update
    existing grants. `ActorId` is case-sensitive, while node names and keys are lower-cased.
11. **The value model is thin.** `(ValueKind)99` is accepted unchecked. There are no constraints, defaults,
    secret or sensitive values, or richer types such as decimal, duration or JSON. Whether these are in
    scope is the user's call.
12. **The audit is inconsistent and the tree is append-only.** `GroupingNodeCreated` events are thrown away,
    so grouping nodes have no history. Nodes cannot be renamed, moved or deleted, so a misnamed node stays
    forever.
13. **The two audit logs are modelled differently.** Config history uses a dedicated `ConfigChangeEntry` and
    pages by `ChangeSetId`. Access history stores the `RoleSet` domain event as-is, so the event's shape is the
    storage schema, and pages by version.

## C. Application layer structure

14. **Event plumbing is copied and leaks.** Every handler repeats the same steps: compare the version, dequeue
    events, filter with `CanHandle`, record. Filtering first quietly drops any event the recorder doesn't
    handle. That makes the recorder's "refuse unmapped events" guard unreachable, which defeats its purpose.
15. **`EnsureRootHandler._touchedAggregates`** is an instance list that nothing reads. It grows forever if the
    handler is a singleton and isn't thread-safe. `Helpers.Split` is unused, and the DI package is referenced
    with no registration code.
16. **`AccessGuard(..., bool ignoreAccessChecks)`** puts a bypass switch in the security path's production
    constructor.
17. **Small inconsistencies:**
    - `RegisterKeysHandler` resolves the path twice (`ResolveConfigId`, then `LoadConfigNode`).
    - `GetAccessListHandler` calls `GetPath` once per ancestor (N+1).
    - `CreateGroupingNodeHandler` doesn't null-check `unitOfWork`.
18. **Queries return domain types** (`ConfigChangeEntry`, `KeyReadResult`, `ConfigSnapshot`, `NodeSummary`,
    `NodeRight`), which ties presentation to the domain. That contrasts with the `AccessListView` DTO.
19. **The trust boundary is implicit.** Each command carries its own `By` actor, and there is no actor kind
    (human or client). A client granted Editor produces "Manual" changes.
20. **`GetChildren` has no paging**, even though the docs promise a group with thousands of children stays
    workable. `GetEffectiveRights` requires Browse, which `ClientApp` doesn't have, so a client can't check its
    own rights.

## D. Docs and tests

21. **Stale docs:**
    - `IDomainEvent` says events are "dispatched by the Service layer once committed", but dispatch was removed.
    - `ActorId` still says "When authorisation arrives".
    - `GroupingNode` mentions a "Service layer".
    - The `EnsureRoot` remarks no longer match the code.
    - `<inheritdoc cref="ExecuteAsyncAsync{T}"/>` in `InMemoryStore` is a broken reference.
22. **Tests can't catch these problems:**
    - `InMemoryStore.SaveCalls` is never incremented, so `Setting_the_value_it_already_has_saves_nothing`
      can never fail.
    - The store keeps live instances and has no transaction rollback, so A1 and A2 are not tested at all.
    - The fake restarts paging from the beginning when given an unknown `before` cursor.
23. **No Infrastructure or host exists**, so the riskiest assumptions are untested: change tracking, the
    uniqueness constraint, transaction semantics.

## Suggested next steps (for the user to choose)
- Write the persistence contract down in `IUnitOfWork` and the repositories: tracking, when writes happen,
  and which exceptions surface where. Alternatively, bring back an explicit `Update(aggregate, expectedVersion)`.
- Add rehydration factories to `ConfigNode`, `GroupingNode` and `NodeAccessList`.
- Make Rollback produce a single change set.
- Decide on a policy for kind changes in registrations: refuse, keep the value aside, or make it rollbackable.
- Add last-owner protection, and control who can bootstrap the root.
- Move event collection and recording into one place, either the UoW or a decorator.
- Fix `SaveCalls` and the stale docs.
- Build a thin Infrastructure spike (e.g. SQLite or Postgres) to test A1–A4.

## Verification
This is an analysis only, with no code changes. Each finding cites the file and member it comes from, so it
can be checked by reading that code. Before acting on any of them, the user decides which ones to address.
