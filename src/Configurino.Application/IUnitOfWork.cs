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
/// </remarks>
public interface IUnitOfWork
{
    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default);

    Task ExecuteAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken = default);
}
