using System.Diagnostics.CodeAnalysis;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.Teventive.TaggregateStores;

///<summary>The session through which one unit of work changes taggregates, whichever store keeps each class: resolved from the unit<br/>
/// of work's scope. Every scope of one transaction shares the transaction's instances of the taggregates.<br/>
/// A taggregate got for update, or added, is the unit of work's own instance, which it may change: no other unit of work sees the<br/>
/// changes before this one commits, and another unit of work that gets the same taggregate for update waits until this one completes.<br/>
/// The tevents published on the unit of work's taggregates are dispatched as each publish cascade ends, so participation handlers run<br/>
/// synchronously, inside the unit of work's transaction. When it commits, its changes are what <see cref="ITaggregateStoreReader"/> gets.</summary>
///<remarks><b>It needs a unit of work that <see cref="IScopeFactoryUnitOfWorkRunner.ExecuteUnitOfWork(IScopeFactory,Action{IUnitOfWorkResolver})"/><br/>
/// began:</b> one called with no ambient transaction, or one nested in such a unit of work. <see cref="GetForUpdate{TTaggregate}"/>,<br/>
/// <see cref="TryGetForUpdate{TTaggregate}"/> and <see cref="Create{TTaggregate}"/> throw outside a transaction, and inside one that something else<br/>
/// began, such as a <see cref="System.Transactions.TransactionScope"/> of the caller's own, an <c>ExecuteUnitOfWork</c> inside it<br/>
/// included. The tevents are dispatched in the scope of the unit of work that began the transaction, which lives until the<br/>
/// transaction completes, and only <c>ExecuteUnitOfWork</c> records which one that is. The reads need no unit of work.</remarks>
///<remarks><b>A publish that fails rolls the unit of work back,</b> even when the code that published catches the exception: an applier,<br/>
/// a participation handler or an invariant of the taggregate that throws leaves its state untrustworthy, so the unit of work refuses<br/>
/// to commit, and rolls back.</remarks>
///<remarks>Await taggregate store calls one at a time in each unit of work. An overlapping call throws an
/// <see cref="InvalidOperationException"/> before accessing the unit of work's taggregates.<br/>
/// A synchronous store callback, such as a participation handler, uses <see cref="GetForUpdate{TTaggregate}"/> or
/// <see cref="TryGetForUpdate{TTaggregate}"/>. Both asynchronous forms throw there. Separate units of work may run concurrently.</remarks>
///<remarks>A taggregate is deleted by publishing a tevent that implements <see cref="Taggregates.Tevents.ITaggregateDeletedTevent"/>,<br/>
/// from one of its own methods, as any other change is made. From then on the unit of work no longer finds it, and when the unit of<br/>
/// work commits it leaves its store.</remarks>
///<remarks>How a unit of work's instances are kept apart from the others', and how long a get for update waits, is each store's own.<br/>
/// The memory image state store copies the taggregate through its snapshot, and holds a lock of its own for it. The tevent store<br/>
/// builds the taggregate from its history, and the database's lock stands for the taggregate's. Each store's registrar method says<br/>
/// what that costs: <c>MemoryImageStateStoreRegistrar.MemoryImageStateStore</c> and <c>TeventStoreRegistrar.TeventStore</c>.</remarks>
///<remarks>One unit of work may change taggregates of several stores, and they commit together. But the stores commit one after the<br/>
/// other, and Compze can't recover what a crash between two commits leaves. So a unit of work that writes a memory image state store<br/>
/// kept in files can't also hold a database connection, such as the tevent store's, unless the store's files allow it: see<br/>
/// <c>MemoryImageStateStoreBuilder.StoredInJsonFiles</c> and <c>TaggregateFilesBuilder.AcceptingNonAtomicCommitsWithADatabase</c>, in<br/>
/// Compze.Teventive.MemoryImageStateStore.</remarks>
public interface ITaggregateStoreUpdater : ITaggregateStoreReader
{
   ///<summary>This unit of work's own instance of the <typeparamref name="TTaggregate"/> <paramref name="id"/>, which it may change. Waits<br/>
   /// while another unit of work holds the taggregate, and throws an <see cref="ArgumentOutOfRangeException"/> if no store holds a<br/>
   /// <typeparamref name="TTaggregate"/> with that id.</summary>
   ///<remarks>As for <see cref="ITaggregateStoreReader.Get{TTaggregate}"/>, the class and the id together are the key: an id the store<br/>
   /// holds as a taggregate of another class finds nothing. How long it waits, and what it costs, is the store's: see the store's<br/>
   /// registrar method.</remarks>
   ///<remarks><b>Cancelling <paramref name="cancellationToken"/> ends the wait</b> with an <see cref="OperationCanceledException"/> that<br/>
   /// carries the token. Pass the token of the work the unit of work does, such as a handler's, so that stopping the work doesn't wait<br/>
   /// for another unit of work to release the taggregate, or for the transaction to time out.<br/>
   /// <b>A cancelled get for update rolls the unit of work back,</b> even when the code that called it catches the exception, as a failed<br/>
   /// publish does: after a cancelled command, a database's transaction can't be trusted to commit what it did before, PostgreSQL's<br/>
   /// least of all.</remarks>
   TTaggregate GetForUpdate<TTaggregate>(EntityId id, CancellationToken cancellationToken = default) where TTaggregate : class, ITaggregate;

   ///<summary>As <see cref="GetForUpdate{TTaggregate}"/>, or false if no store holds a <typeparamref name="TTaggregate"/> with that id: for<br/>
   /// an id that no store holds, and for one that the store holds as a taggregate of another class. The unit of work holds the id's lock<br/>
   /// either way, so no other unit of work can add a taggregate with it before this one completes.</summary>
   bool TryGetForUpdate<TTaggregate>(EntityId id, [NotNullWhen(true)] out TTaggregate? taggregate, CancellationToken cancellationToken = default) where TTaggregate : class, ITaggregate;

   ///<summary>As <see cref="GetForUpdate{TTaggregate}"/>, waiting while another unit of work holds the taggregate holding no thread: for<br/>
   /// a unit of work that awaits while it holds taggregates, such as an asynchronous handler's. Their waits for one another through<br/>
   /// <see cref="GetForUpdate{TTaggregate}"/> would hold a thread each, and a unit of work that holds the taggregate across an await<br/>
   /// needs a free thread to resume on: with enough of them waiting, the thread pool has none to give it.</summary>
   ///<remarks>The tevent store waits for the taggregate's lock in its database, and reads its history, asynchronously. The memory image<br/>
   /// state store waits for its lock of the taggregate asynchronously, and reads nothing.</remarks>
   Task<TTaggregate> GetForUpdateAsync<TTaggregate>(EntityId id, CancellationToken cancellationToken = default) where TTaggregate : class, ITaggregate;

   ///<summary>As <see cref="TryGetForUpdate{TTaggregate}"/>, waiting as <see cref="GetForUpdateAsync{TTaggregate}"/> does: null if no store<br/>
   /// holds a <typeparamref name="TTaggregate"/> with that id. The unit of work holds the id's lock either way.</summary>
   Task<TTaggregate?> TryGetForUpdateAsync<TTaggregate>(EntityId id, CancellationToken cancellationToken = default) where TTaggregate : class, ITaggregate;

   ///<summary>A new, empty <typeparamref name="TTaggregate"/>, built as the store that keeps the class is declared to build it, which this<br/>
   /// unit of work holds from the start: <c>var user = updater.Create&lt;User&gt;(); user.Register(email);</c> The tevent that creates it,<br/>
   /// its first, gives it its id, and from then on the unit of work gets it by its id, as a taggregate it got for update. Like every<br/>
   /// tevent the unit of work's taggregates publish, it is dispatched when its publish cascade ends, and the taggregate goes into the<br/>
   /// store when the unit of work commits. One that publishes nothing goes nowhere.</summary>
   ///<remarks><typeparamref name="TTaggregate"/> is the class itself, as declared, not a base class of it.</remarks>
   TTaggregate Create<TTaggregate>() where TTaggregate : class, ITaggregate;
}
