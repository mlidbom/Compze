using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.CollectionsCE.GenericCE;
using Compze.Threading.ResourceAccess;

namespace Compze.Sql.Common._internal;

///<summary>The root test container's source of connection strings for named domain databases. Its SQL provider also
/// identifies which domain database declarations may draw from the pool.</summary>
sealed class PooledDatabaseConnectionStrings(Type connectionType, Func<string, string> connectionStringFor, Func<string, CancellationToken, Task<string>> connectionStringForAsync,
                                             bool setsUpTheSchemas)
{
   readonly Type _connectionType = connectionType;
   readonly Func<string, string> _connectionStringFor = connectionStringFor;
   readonly Func<string, CancellationToken, Task<string>> _connectionStringForAsync = connectionStringForAsync;
   readonly bool _setsUpTheSchemas = setsUpTheSchemas;
   readonly IThreadShared<Dictionary<string, List<Guid>>> _endpointsJoiningEachReservation = IThreadShared.New(new Dictionary<string, List<Guid>>());

   ///<summary>The number of the endpoint <paramref name="endpointId"/> among the endpoints that join the database reserved for<br/>
   /// <paramref name="reservationName"/>, from 1, in the order they first ask: an endpoint built again, as when a test restarts it,<br/>
   /// gets its number back. Null when this pool leaves the schemas to the databases' users, as production does.</summary>
   ///<remarks>An endpoint's tables named by its number rather than its name are named alike in every test, whatever its endpoints'<br/>
   /// names, so that the pool can set databases up for them ahead of demand.</remarks>
   internal int? NumberOfAnEndpointJoining(string reservationName, Guid endpointId) =>
      _setsUpTheSchemas
         ? _endpointsJoiningEachReservation.Locked(it =>
         {
            var joined = it.GetOrAdd(reservationName, constructor: () => []);
            if(!joined.Contains(endpointId)) joined.Add(endpointId);
            return joined.IndexOf(endpointId) + 1;
         })
         : null;

   ///<summary>Looks up a name only for the engine whose pool the root selected.</summary>
   internal string For<TConnection>(string reservationName) where TConnection : DbConnection
   {
      AssertSupplies<TConnection>();
      return _connectionStringFor(reservationName);
   }

   ///<summary>The connection string of the database reserved for <paramref name="reservationName"/>, as a connection pool's source: a<br/>
   /// synchronous open reserves it synchronously, and an asynchronous open awaits the reservation.</summary>
   internal ConnectionStringSource SourceFor<TConnection>(string reservationName) where TConnection : DbConnection
   {
      AssertSupplies<TConnection>();
      return ConnectionStringSource.Awaitable(() => _connectionStringFor(reservationName), cancellationToken => _connectionStringForAsync(reservationName, cancellationToken), ServerDatabaseOrigin.TestDatabasePool);
   }

   void AssertSupplies<TConnection>() where TConnection : DbConnection =>
      State.Assert(_connectionType == typeof(TConnection),
                   () => $"This test pool supplies {_connectionType.FullName}, but the domain database requires {typeof(TConnection).FullName}.");

   ///<summary>Registers a named domain database against the root's pool, or commits it to application configuration.
   /// Making the latter choice visible to <see cref="Register{TConnection, TPool}"/> prevents a later pool selection
   /// from silently leaving this database connected to production.</summary>
   ///<remarks>On the pool's branch, it also registers the <see cref="PooledDomainDatabase"/>, by which what registers after it tells.</remarks>
   internal static IComponentRegistrar RegisterNamedDatabase<TDatabase, TConfiguration>(
      IComponentRegistrar registrar, string reservationName, Func<PooledDatabaseConnectionStrings, TDatabase> fromTestPool, Func<TConfiguration, TDatabase> fromConfiguration)
      where TDatabase : class
      where TConfiguration : class
   {
      var database = Singleton.For<TDatabase>();
      if(registrar.IsRegistered<PooledDatabaseConnectionStrings>())
         return registrar.Register(database.CreatedBy(fromTestPool),
                                   Singleton.For<PooledDomainDatabase>().CreatedBy((PooledDatabaseConnectionStrings pool) => new PooledDomainDatabase(pool, reservationName)));

      registrar.Register(database.CreatedBy(fromConfiguration));
      if(!registrar.IsRegistered<NamedDatabaseUsingConfiguration>())
         registrar.Register(Singleton.For<NamedDatabaseUsingConfiguration>().Instance(NamedDatabaseUsingConfiguration.Instance));
      return registrar;
   }

   sealed class NamedDatabaseUsingConfiguration
   {
      internal static readonly NamedDatabaseUsingConfiguration Instance = new();
   }

   ///<summary>Installs the pool in the root. Clones obtain the same lookup and reservations from that root.</summary>
   ///<remarks>With <c>setsUpTheSchemas</c>, the pool sets the databases' schemas up, rather than leaving them to the databases' users, as<br/>
   /// production does: see <see cref="NumberOfAnEndpointJoining"/>.</remarks>
   internal static IComponentRegistrar Register<TConnection, TPool>(IComponentRegistrar registrar,
                                                                     Action<IComponentRegistrar> registerPool,
                                                                     Func<TPool, Func<string, string>> connectionStrings,
                                                                     Func<TPool, Func<string, CancellationToken, Task<string>>> connectionStringsAsync,
                                                                     bool setsUpTheSchemas)
      where TConnection : DbConnection
      where TPool : class
   {
      State.Assert(!registrar.IsClone && !registrar.IsRegistered<TPool>(),
                   () => "Select one test database pool on the root before declaring named databases or creating clones.");
      State.Assert(!registrar.IsRegistered<NamedDatabaseUsingConfiguration>(),
                   () => "A named domain database already uses application configuration. Select the test database pool before declaring any named domain database.");
      registerPool(registrar);
      return registrar.Register(Singleton.For<PooledDatabaseConnectionStrings>()
                                         .DelegateToParentServiceLocatorWhenCloning()
                                         .CreatedBy((TPool pool) => new PooledDatabaseConnectionStrings(typeof(TConnection), connectionStrings(pool), connectionStringsAsync(pool), setsUpTheSchemas)));
   }
}
