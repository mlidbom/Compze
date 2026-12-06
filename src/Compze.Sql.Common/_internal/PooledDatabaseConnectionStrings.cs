using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.CollectionsCE.GenericCE;
using Compze.Threading.ResourceAccess;

namespace Compze.Sql.Common._internal;

///<summary>The root test container's source of connection strings for named domain databases. Its SQL provider also
/// identifies which domain database declarations may draw from the pool.</summary>
sealed class PooledDatabaseConnectionStrings(Type connectionType, Func<string, string> connectionStringFor, Func<string, CancellationToken, Task<string>> connectionStringForAsync,
                                             Action<string, IReadOnlyList<string>>? declareSchema)
{
   readonly Type _connectionType = connectionType;
   readonly Func<string, string> _connectionStringFor = connectionStringFor;
   readonly Func<string, CancellationToken, Task<string>> _connectionStringForAsync = connectionStringForAsync;
   readonly Action<string, IReadOnlyList<string>>? _declareSchema = declareSchema;
   readonly IThreadShared<Dictionary<string, List<Guid>>> _endpointsJoiningEachReservation = IThreadShared.New(new Dictionary<string, List<Guid>>());

   ///<summary>The number of the endpoint <paramref name="endpointId"/> among the endpoints that join the database reserved for<br/>
   /// <paramref name="reservationName"/>, from 1, in the order they first ask: an endpoint built again, as when a test restarts it,<br/>
   /// gets its number back. Null when this pool leaves the schemas to the databases' users, as production does.</summary>
   ///<remarks>An endpoint's tables named by its number rather than its name are named alike in every test, whatever its endpoints'<br/>
   /// names, so that the pool can set databases up for them ahead of demand.</remarks>
   internal int? NumberOfAnEndpointJoining(string reservationName, Guid endpointId) =>
      SetsUpTheSchemas
         ? _endpointsJoiningEachReservation.Locked(it =>
         {
            var joined = it.GetOrAdd(reservationName, constructor: () => []);
            if(!joined.Contains(endpointId)) joined.Add(endpointId);
            return joined.IndexOf(endpointId) + 1;
         })
         : null;

   ///<summary>Hands <paramref name="statements"/>, which create the tables of a container that uses the database reserved for<br/>
   /// <paramref name="reservationName"/>, to the pool, which sets the database up with them as it reserves it, and returns the statements<br/>
   /// the container's schema manager runs itself: none then, and all of them when the pool leaves the schemas to the databases' users.</summary>
   ///<remarks>The pool takes the statements of every container that uses the database before the reservation, and throws when a container<br/>
   /// brings tables the database lacks after it.</remarks>
   internal IReadOnlyList<string> StatementsLeftToTheContainer(string reservationName, IReadOnlyList<string> statements)
   {
      if(_declareSchema is not {} declareSchema) return statements;
      declareSchema(reservationName, statements);
      return [];
   }

   bool SetsUpTheSchemas => _declareSchema is not null;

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
      return ConnectionStringSource.Awaitable(() => _connectionStringFor(reservationName), cancellationToken => _connectionStringForAsync(reservationName, cancellationToken),
                                              ServerDatabaseOrigin.TestDatabasePool);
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

   ///<summary>Installs the pool <paramref name="createPool"/> creates in the root, the one pool of the root and its clones, which the root<br/>
   /// disposes. Clones obtain the same lookup and reservations from that root.</summary>
   ///<remarks>With <paramref name="declareSchemas"/>, by which the containers that use a database declare their tables to the pool, the pool sets<br/>
   /// the databases' schemas up, rather than leaving them to the databases' users, as production does: see <see cref="StatementsLeftToTheContainer"/><br/>
   /// and <see cref="NumberOfAnEndpointJoining"/>.</remarks>
   internal static IComponentRegistrar Register<TConnection, TPool>(IComponentRegistrar registrar,
                                                                     Func<TPool> createPool,
                                                                     Func<TPool, Func<string, string>> connectionStrings,
                                                                     Func<TPool, Func<string, CancellationToken, Task<string>>> connectionStringsAsync,
                                                                     Func<TPool, Action<string, IReadOnlyList<string>>>? declareSchemas)
      where TConnection : DbConnection
      where TPool : class, IDisposable
   {
      State.Assert(!registrar.IsClone && !registrar.IsRegistered<TPool>(),
                   () => "Select one test database pool on the root before declaring named databases or creating clones.");
      State.Assert(!registrar.IsRegistered<NamedDatabaseUsingConfiguration>(),
                   () => "A named domain database already uses application configuration. Select the test database pool before declaring any named domain database.");
      return registrar.Register(Singleton.For<TPool>()
                                         .DelegateToParentServiceLocatorWhenCloning()
                                         .CreatedBy(createPool),
                                Singleton.For<PooledDatabaseConnectionStrings>()
                                         .DelegateToParentServiceLocatorWhenCloning()
                                         .CreatedBy((TPool pool) => new PooledDatabaseConnectionStrings(typeof(TConnection), connectionStrings(pool), connectionStringsAsync(pool), declareSchemas?.Invoke(pool))));
   }
}
