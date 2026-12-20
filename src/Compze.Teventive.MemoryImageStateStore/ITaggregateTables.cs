using System.Data.Common;
using Compze.Threading;
using Compze.Threading.Tasks;

namespace Compze.Teventive.MemoryImageStateStore;

///<summary>The tables of a memory image state store with its storage in the domain database (<see cref="MemoryImageStateStoreBuilder.StoredInTheDomainDatabase"/>),<br/>
/// which one holder at a time holds: held here for a batch of the consumer's own, such as a conversion of the rows, that must run while no<br/>
/// memory image loads them. Resolved from a container that registers the store's SQL layer for its domain database, such as with<br/>
/// <c>PgSqlMemoryImageStateStoreSqlLayer()</c> of Compze.Teventive.MemoryImageStateStore.PostgreSql, or its siblings for SQL Server and MySQL.</summary>
///<remarks>Apart from <see cref="IMemoryImageStateStore"/>, as it holds the tables whatever taggregate classes they hold, with no store composed:<br/>
/// a program that converts the tables needs the domain database and the store's SQL layer, not the application's taggregates.</remarks>
public interface ITaggregateTables
{
   //review-naming: ITaggregateTables, as the counterpart of ITaggregateJsonFiles, and its RunHoldingTheTablesAsync, with its parameter waitingAtMost.
   //review-naming: RunHoldingTheTablesAsync<TResult>, the overload whose batch returns a result, by the same sname as the one whose batch returns none.

   ///<summary>Holds the tables for <paramref name="purpose"/>, runs <paramref name="batch"/> on the database session that holds them, then<br/>
   /// releases them: while it runs, no memory image loads the tables, in any process, on any machine. Waits at most<br/>
   /// <paramref name="waitingAtMost"/> for the memory image or batch that holds them to release them: should it still hold them then, throws a<br/>
   /// <see cref="TimeoutException"/> that names it, and runs nothing. <paramref name="cancellationToken"/> cancels the wait, and is given to<br/>
   /// <paramref name="batch"/>.</summary>
   ///<remarks>A memory image's first load meanwhile waits for the batch, as for any holder, if it is declared to<br/>
   /// (<see cref="MemoryImageStateStoreBuilder.WaitingForAnotherMemoryImageToReleaseTheStorage"/>), and is rejected if not, with a<br/>
   /// <see cref="TimeoutException"/> that names the tables' holder: <paramref name="purpose"/>, this process, its machine, and since when. So<br/>
   /// <paramref name="purpose"/> reads after "held for", such as <c>the conversion of the vocabs to their second version</c>.<br/>
   /// A memory image of the calling container is no exception: one that holds the tables already keeps the batch waiting until its container<br/>
   /// is disposed. To change what a memory image's storage holds while it holds it, call <see cref="IMemoryImageStateStore.LoadFromStorage"/><br/>
   /// with the change to make first.</remarks>
   ///<remarks>The connection is the session that holds the tables, open: the driver's own connection, such as an <c>NpgsqlConnection</c>,<br/>
   /// which <paramref name="batch"/> may cast to it. It takes no part in any transaction, the ambient one included: <paramref name="batch"/><br/>
   /// begins its own on it. Should the session die, the database releases the tables, and every later command of <paramref name="batch"/> on<br/>
   /// the connection fails, so none of them runs beside a memory image that has taken the tables since.<br/>
   /// Afterwards the session is ended, never reused, so nothing <paramref name="batch"/> leaves on it, such as an uncommitted transaction or a<br/>
   /// setting, outlasts this call. If <paramref name="batch"/> throws, ending the session releases the tables, and the exception comes out<br/>
   /// of this call.</remarks>
   ///<remarks>Holding the tables, as a memory image's first load does, also stops a memory image whose session holding them has died from<br/>
   /// writing them, should it not have noticed yet.</remarks>
   Task RunHoldingTheTablesAsync(string purpose, WaitTimeout waitingAtMost, Func<DbConnection, CancellationToken, Task> batch, CancellationToken cancellationToken = default);

   ///<summary>As <see cref="RunHoldingTheTablesAsync(string, WaitTimeout, Func{DbConnection, CancellationToken, Task}, CancellationToken)"/>, for a<br/>
   /// <paramref name="batch"/> that returns a result, such as what a conversion of the rows did: returns that result once the tables are released.</summary>
   async Task<TResult> RunHoldingTheTablesAsync<TResult>(string purpose, WaitTimeout waitingAtMost, Func<DbConnection, CancellationToken, Task<TResult>> batch, CancellationToken cancellationToken = default)
   {
      TResult result = default!;
      await RunHoldingTheTablesAsync(purpose, waitingAtMost, RunTheBatchKeepingItsResultAsync, cancellationToken).caf();
      return result;

      async Task RunTheBatchKeepingItsResultAsync(DbConnection session, CancellationToken cancellation) => result = await batch(session, cancellation).caf();
   }
}
