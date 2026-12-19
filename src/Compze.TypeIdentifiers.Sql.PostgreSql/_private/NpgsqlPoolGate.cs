using System.Runtime.CompilerServices;
using Compze.TypeIdentifiers.Sql.Common._internal;
using Compze.Threading.Tasks;
using Npgsql;

namespace Compze.TypeIdentifiers.Sql.PostgreSql._private;

///<summary>The gate Compze's connections to one PostgreSQL database pass before opening, which admits as many at once as Npgsql's pool<br/>
/// for the connection string holds connections, its <c>Max Pool Size</c>. A connection takes a place as it opens, and gives it back once<br/>
/// it has returned its connection to Npgsql's pool. So Npgsql's pool always has a connection for an open, and the open never waits there.</summary>
///<remarks>Why: a synchronous open that waits for Npgsql's pool needs a free thread-pool thread to be woken. Npgsql's waiter sleeps on an<br/>
/// event that a continuation of its idle-connection channel sets, and the channel runs that continuation on the thread pool. With<br/>
/// every pool thread busy, as under many units of work at once, each waiting for a connection, the returned connections lay unclaimed<br/>
/// until the pool added a thread: a hundred and twenty-eight units of work through a pool of ten took 12 s on PostgreSQL, and under 1 s<br/>
/// on SQL Server and MySQL, whose providers wake a synchronous waiter directly. A <see cref="SemaphoreSlim"/> does too: its release<br/>
/// wakes a synchronous waiter itself, on the releasing thread. Npgsql 11 still waits this way.</remarks>
///<remarks>One semaphore per <see cref="ConnectionSource"/>, for as long as the source is used: a source is the one of its database and<br/>
/// settings, as Npgsql's pool is the one of its connection string. Its settings are those of the source that this process knows; a setting it<br/>
/// doesn't know, as of a database a test database pool lends, is Npgsql's default. A source with pooling off has no pool to wait for, and its<br/>
/// gate admits every connection.</remarks>
sealed class NpgsqlPoolGate
{
   static readonly ConditionalWeakTable<ConnectionSource, NpgsqlPoolGate> OfEachSource = new();

   readonly SemaphoreSlim? _placesInThePool;
   readonly TimeSpan _timeout;
   readonly string _exhaustedMessage;

   NpgsqlPoolGate(NpgsqlConnectionStringBuilder settings, ConnectionSource source)
   {
      _placesInThePool = settings.Pooling ? new SemaphoreSlim(settings.MaxPoolSize, settings.MaxPoolSize) : null;
      _timeout = TimeSpan.FromSeconds(settings.Timeout);
      _exhaustedMessage = $"All {settings.MaxPoolSize} connections of the pool for the PostgreSQL database of {source} were in use for {settings.Timeout} seconds, its Timeout: raise its 'Max Pool Size' or its 'Timeout' in the connection string, or use fewer connections at once.";
   }

   ///<summary>The gate of the pool that Npgsql keeps for the connections of <paramref name="source"/>.</summary>
   internal static NpgsqlPoolGate OfThePoolOf(ConnectionSource<NpgsqlConnection, NpgsqlConnectionStringBuilder> source) =>
      OfEachSource.GetValue(source, _ => new NpgsqlPoolGate(source.KnownSettings.AsBuilder(), source));

   ///<summary>Waits for a place in the pool, at most the connection string's <c>Timeout</c>, and takes it.</summary>
   internal void Take()
   {
      if(_placesInThePool?.Wait(_timeout) == false) throw new TimeoutException(_exhaustedMessage);
   }

   ///<summary>Awaits a place in the pool, at most the connection string's <c>Timeout</c>, and takes it.</summary>
   internal async Task TakeAsync(CancellationToken cancellationToken)
   {
      if(_placesInThePool != null && !await _placesInThePool.WaitAsync(_timeout, cancellationToken).caf()) throw new TimeoutException(_exhaustedMessage);
   }

   ///<summary>Gives back a place taken, once its connection is back in Npgsql's pool.</summary>
   internal void Release() => _placesInThePool?.Release();
}
