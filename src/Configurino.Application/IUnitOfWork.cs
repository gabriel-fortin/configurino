using org.g14.Configurino.Domain.Exceptions;

namespace org.g14.Configurino.Application;

/// <summary>
/// Runs several writes so that they all commit together or none of them do.
/// </summary>
/// <remarks>
/// <para>
/// What a repository must not do on its own: a change and the audit entry describing it are two
/// aggregates, and the only honest way to say "both or neither" is to say it at the use case, where the
/// reason for pairing them is known.
/// </para>
/// <para>
/// An exception out of the work abandons the whole unit — nothing it wrote is kept. That is what lets a
/// caller catch <see cref="ConcurrencyConflictException"/> and start the whole load-apply-save
/// again from what is stored now.
/// </para>
/// <para>
/// <b>Tracking.</b> Every aggregate loaded through a repository's <c>Find</c> inside the work, and every one
/// handed to a repository's <c>Add</c>, belongs to the unit. Repositories have no update method: whatever the
/// work changes on a loaded aggregate is written when the unit commits, after the work returns. Entries
/// appended to <c>IConfigChangeLog</c> or <c>IAccessChangeLog</c> in the same unit commit together with them.
/// </para>
/// <para>
/// <b>Concurrency.</b> A changed aggregate is written only if storage still holds the version it was loaded at;
/// otherwise the commit fails with <see cref="ConcurrencyConflictException"/> and nothing is kept. An aggregate
/// whose version did not move need not be written at all. <c>AggregateRoot</c> exposes only the current
/// version, so an implementation has to remember the version each aggregate had when it was loaded.
/// </para>
/// <para>
/// <b>When failures surface.</b> A conflict, or a duplicate refused by <c>Add</c>
/// (<see cref="NodeNameAlreadyUsedException"/>, or <see cref="ConcurrencyConflictException"/> for an access
/// list), may be raised at commit rather than inside the work. Callers must not count on catching them there.
/// </para>
/// </remarks>
public interface IUnitOfWork
{
    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default);

    Task ExecuteAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default);
}
