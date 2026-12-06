using Compze.Internals.SystemCE.CollectionsCE.GenericCE;
using Compze.Threading.ResourceAccess;

namespace Compze.Sql.Common._internal;

///<summary>Where a <see cref="DatabaseServerConnectionPool{TConnection,TCommand}"/> gets the connections to its database: a connection string the<br/>
/// application configured, or a test database pool, which opens the connections to a database it lends and never tells its connection string.</summary>
///<remarks>There is one source for each database and connection settings, so that what this process keeps for the connections of one, such as<br/>
/// <see cref="_private.DbConnectionPool{TConnection,TCommand}"/>'s transaction-specific connections, is kept for its source, for as long as it is<br/>
/// used: <see cref="ConnectionSource{TConnection,TSettings}.With"/> gives the same source for the same settings, and so do the configured<br/>
/// sources for a connection string, and the root's test database pool for a reservation name.</remarks>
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
   readonly IThreadShared<Dictionary<string, ConnectionSource<TConnection, TSettings>>> _withEachOtherSettings =
      IThreadShared.New(new Dictionary<string, ConnectionSource<TConnection, TSettings>>(StringComparer.Ordinal));

   ///<summary>Opens a connection to the database: a test database pool's reserves the database first, if no connection to it has opened before.</summary>
   internal abstract TConnection Open();

   ///<summary><see cref="Open"/>, for a caller that awaits it: a test database pool's reservation, a call across the network, holds no thread of<br/>
   /// the caller's.</summary>
   internal abstract Task<TConnection> OpenAsync(CancellationToken cancellationToken);

   ///<summary>The settings of its connections that this process knows: all of them for a connection string the application configured, and,<br/>
   /// for a database a test database pool lends, those Compze set. A setting it doesn't know reads as the driver's default.</summary>
   internal abstract TSettings KnownSettings { get; }

   ///<summary>The source of connections to the same database with the settings <paramref name="settings"/> sets on the driver's empty connection<br/>
   /// string builder, besides this source's: the same source each time for the same settings, and this one when it has them already.</summary>
   internal ConnectionSource<TConnection, TSettings> With(Action<TSettings> settings)
   {
      var set = new TSettings();
      settings(set);
      return AlreadyHas(set) ? this : _withEachOtherSettings.Locked(it => it.GetOrAdd(set.ConnectionString, constructor: () => NewSourceWith(set)));
   }

   bool AlreadyHas(TSettings settings)
   {
      var withThem = KnownSettings;
      Apply(settings, withThem);
      return withThem.ConnectionString == KnownSettings.ConnectionString;
   }

   ///<summary>The source of a pool of its own on this source's database, whose connections <paramref name="itsSettings"/> name and count, as<br/>
   /// the server shows them: for operations that commit on their own, outside the ambient transaction, and that may run inside a unit of work,<br/>
   /// such as the type-id interner's.</summary>
   ///<remarks>Drawing from the units of work's pool, such an operation, in a unit of work that holds a lock, waits for a connection while units<br/>
   /// of work waiting for that lock hold every one, and all of them wait until the pool times out. A pool of its own holds no connection that a<br/>
   /// unit of work holds.</remarks>
   ///<remarks>The drivers key their pools by connection string, so a pool of its own has settings of its own. Closing a configured database's<br/>
   /// idle connections closes those of the pools of their own too: see <see cref="ConnectionSource.LetGoOfIdleConnections"/>.</remarks>
   internal ConnectionSource<TConnection, TSettings> ForAPoolOfItsOwn(Action<TSettings> itsSettings) => With(itsSettings);

   ///<summary>The source of connections with the settings <paramref name="settings"/> as well as this source's: <see cref="With"/> makes each<br/>
   /// once.</summary>
   protected abstract ConnectionSource<TConnection, TSettings> NewSourceWith(TSettings settings);

   ///<summary>The sources <see cref="With"/> has made of this one.</summary>
   protected IReadOnlyList<ConnectionSource<TConnection, TSettings>> SourcesWithOtherSettings => _withEachOtherSettings.Locked(it => (IReadOnlyList<ConnectionSource<TConnection, TSettings>>)[..it.Values]);

   ///<summary>Sets each setting <paramref name="settings"/> has on <paramref name="builder"/>, by its keyword.</summary>
   ///<remarks>Through a plain <see cref="DbConnectionStringBuilder"/>, whose keys are those its connection string sets: a driver's builder has a<br/>
   /// key for every keyword it knows.</remarks>
   protected static void Apply(TSettings settings, TSettings builder)
   {
      var set = new DbConnectionStringBuilder { ConnectionString = settings.ConnectionString };
      foreach(string keyword in set.Keys) builder[keyword] = set[keyword];
   }
}
