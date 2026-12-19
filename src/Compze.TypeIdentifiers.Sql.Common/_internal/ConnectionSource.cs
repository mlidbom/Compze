using System.Diagnostics;
using System.Net.Sockets;
using Compze.TypeIdentifiers.Sql.Common._private;
using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.TypeIdentifiers.Sql.Common._internal;

///<summary>Where a <see cref="DatabaseServerConnectionPool{TConnection,TCommand,TReader}"/> gets the connections to its database: a connection string the<br/>
/// application configured, or a test database pool, which opens the connections to a database it lends and never tells its connection string.</summary>
///<remarks>There is one source for each database and connection settings, so that what this process keeps for the connections of one, such as<br/>
/// <see cref="_private.DbConnectionPool{TConnection,TCommand,TReader}"/>'s transaction-specific connections, is kept for its source, for as long as it is<br/>
/// used: <see cref="ConnectionSource{TConnection,TSettings}.WithConnectionSettings"/> gives the same source for the same settings, and so do the<br/>
/// configured sources for a connection string, and the root's test database pool for a reservation name.</remarks>
abstract class ConnectionSource
{
   ///<summary>Done as a user of the source is disposed: closes this process's idle connections to an application's own database, so that the<br/>
   /// application can drop the database once it has disposed what used it. Leaves those to a database a test database pool lends to the pool,<br/>
   /// which decides when this process lets go of them: a DbPool keeps those to the SQL Server databases its process returned last, for its next<br/>
   /// borrower of one to reuse.</summary>
   internal abstract void LetGoOfIdleConnections();
}

///<summary>A <see cref="ConnectionSource"/> of connections of the driver's <typeparamref name="TConnection"/>s, whose connection strings its<br/>
/// <typeparamref name="TSettings"/> build.</summary>
abstract class ConnectionSource<TConnection, TSettings> : ConnectionSource
   where TConnection : DbConnection
   where TSettings : DbConnectionStringBuilder, new()
{
   readonly IThreadShared<Dictionary<ConnectionSettings<TSettings>, ConnectionSource<TConnection, TSettings>>> _withEachOtherSettings =
      IThreadShared.New(new Dictionary<ConnectionSettings<TSettings>, ConnectionSource<TConnection, TSettings>>());

   readonly Action<TConnection> _clearTheDriversPoolOf;

   ///<summary>A source of connections whose driver's pool of a connection's connection string <paramref name="clearTheDriversPoolOf"/><br/>
   /// clears, such as <c>SqlConnection.ClearPool</c>.</summary>
   protected ConnectionSource(Action<TConnection> clearTheDriversPoolOf) => _clearTheDriversPoolOf = clearTheDriversPoolOf;

   ///<summary>Clears the driver's pool of <paramref name="connection"/>'s connection string: closes its idle sessions, and has the driver<br/>
   /// close each session in use as its connection is disposed, rather than keep it.</summary>
   protected void ClearTheDriversPoolOf(TConnection connection) => _clearTheDriversPoolOf(connection);

   ///<summary>Disposes <paramref name="session"/>, an open connection of this source, ending its database session rather than giving it back<br/>
   /// to the driver's pool: for a session whose state no other user of the pool may inherit, such as one that may still hold a lock of the<br/>
   /// server's that its session holds until it releases it or ends.</summary>
   ///<remarks>A driver offers no way to throw one pooled session away, so this clears the driver's pool of the session's connection string,<br/>
   /// which closes the others idle in it too: those of a pool of its own, such as the sessions that hold locks, cost little to open again.</remarks>
   internal void ThrowAway(TConnection session)
   {
      ClearTheDriversPoolOf(session);
      session.Dispose();
   }

   ///<summary><see cref="ThrowAway"/>, for a caller that awaits the disposal.</summary>
   internal async ValueTask ThrowAwayAsync(TConnection session)
   {
      ClearTheDriversPoolOf(session);
      await session.DisposeAsync().caf();
   }

   ///<summary>Opens a connection to the database: a test database pool's reserves the database first, if no connection to it has opened before.<br/>
   /// When that takes long, the log says so: see <see cref="LongDatabaseWaits"/>.</summary>
   internal TConnection Open()
   {
      var startedAt = Stopwatch.GetTimestamp();
      var connection = OpenCore();
      LongDatabaseWaits.SayIfTheOpenTookLong(startedAt, connection);
      return connection;
   }

   ///<summary>Opens a connection the way this source does, for <see cref="Open"/>.</summary>
   protected abstract TConnection OpenCore();

   ///<summary><see cref="Open"/>, for a caller that awaits it: a test database pool's reservation, a call across the network, holds no thread of<br/>
   /// the caller's.</summary>
   ///<remarks>A lookup of the server's host name that <paramref name="cancellationToken"/> cancels throws an <see cref="OperationCanceledException"/><br/>
   /// for it, also where .NET reports the cancelled lookup as a <see cref="SocketException"/>: see <see cref="IsACancelledNameLookup"/>.</remarks>
   internal async Task<TConnection> OpenAsync(CancellationToken cancellationToken)
   {
      try
      {
         var startedAt = Stopwatch.GetTimestamp();
         var connection = await OpenCoreAsync(cancellationToken).caf();
         LongDatabaseWaits.SayIfTheOpenTookLong(startedAt, connection);
         return connection;
      }
      //hack: .NET on Windows can report a name lookup that a cancellation ended as a SocketException rather than as a cancellation. See
      //   windows-cancelled-name-lookup-is-a-socket-exception in dev_docs/hacks-and-fragile-ways.md.
      catch(SocketException failure) when(cancellationToken.IsCancellationRequested && IsACancelledNameLookup(failure))
      {
         throw new OperationCanceledException(failure.Message, failure, cancellationToken);
      }
   }

   ///<summary>Opens a connection the way this source does, for <see cref="OpenAsync"/>, which reports a cancelled name lookup as a cancellation,<br/>
   /// and says so when the open takes long.</summary>
   protected abstract Task<TConnection> OpenCoreAsync(CancellationToken cancellationToken);

   ///<summary>Whether <paramref name="failure"/> is Windows' WSA_E_CANCELLED, 10111: how Windows ends a name lookup that a cancellation ended.</summary>
   ///<remarks>.NET reports it as a cancellation, unless the cancellation came just as the lookup started: then .NET ends the lookup before it<br/>
   /// knows which cancellation token ended it, and reports the error as it is, a <see cref="SocketException"/>.</remarks>
   static bool IsACancelledNameLookup(SocketException failure) => failure.SocketErrorCode == WsaECancelled;

   ///<summary>Windows' WSA_E_CANCELLED, which <see cref="SocketError"/> has no member for: see <see cref="IsACancelledNameLookup"/>.</summary>
   const SocketError WsaECancelled = (SocketError)10111;

   ///<summary>The settings of its connections that this process knows: all of them for a connection string the application configured, and,<br/>
   /// for a database a test database pool lends, those Compze set. A setting it doesn't know is the driver's default.</summary>
   internal abstract ConnectionSettings<TSettings> KnownSettings { get; }

   ///<summary>The source of connections to the same database with the settings <paramref name="setThem"/> sets on the driver's empty connection<br/>
   /// string builder, besides this source's: the same source each time for the same settings, and this one when it has them already.</summary>
   internal ConnectionSource<TConnection, TSettings> WithConnectionSettings(Action<TSettings> setThem)
   {
      var more = ConnectionSettings<TSettings>.SetBy(setThem);
      return KnownSettings.Include(more) ? this : _withEachOtherSettings.Locked(it => it.GetOrAdd(more, constructor: () => NewSourceWith(more)));
   }

   ///<summary>The source of a pool of its own on this source's database, whose connections <paramref name="itsSettings"/> name and count, as<br/>
   /// the server shows them: for operations that commit on their own, outside the ambient transaction, and that may run inside a unit of work,<br/>
   /// such as the type-id interner's.</summary>
   ///<remarks>Drawing from the units of work's pool, such an operation, in a unit of work that holds a lock, waits for a connection while units<br/>
   /// of work waiting for that lock hold every one, and all of them wait until the pool times out. A pool of its own holds no connection that a<br/>
   /// unit of work holds.</remarks>
   ///<remarks>The drivers key their pools by connection string, so a pool of its own has settings of its own. Closing a configured database's<br/>
   /// idle connections closes those of the pools of their own too: see <see cref="ConnectionSource.LetGoOfIdleConnections"/>.</remarks>
   internal ConnectionSource<TConnection, TSettings> ForAPoolOfItsOwn(Action<TSettings> itsSettings) => WithConnectionSettings(itsSettings);

   ///<summary>A source of connections with the settings <paramref name="more"/> as well as this source's: <see cref="WithConnectionSettings"/><br/>
   /// asks for each once.</summary>
   protected abstract ConnectionSource<TConnection, TSettings> NewSourceWith(ConnectionSettings<TSettings> more);

   ///<summary>The sources <see cref="WithConnectionSettings"/> has given of this one.</summary>
   protected IReadOnlyList<ConnectionSource<TConnection, TSettings>> SourcesWithOtherSettings => _withEachOtherSettings.Locked(it => (IReadOnlyList<ConnectionSource<TConnection, TSettings>>)[..it.Values]);
}
