using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Sql.Common.TestPools;
using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Threading.ResourceAccess;

namespace Compze.Internals.Sql.Common._internal;

///<summary>The root test container's databases from a test database pool, for its named domain databases: the<br/>
/// <see cref="ConnectionSource{TConnection,TSettings}"/> of the database reserved for each name, which the root and its clones share. Its SQL<br/>
/// provider also identifies which domain database declarations may draw from the pool.</summary>
sealed class PooledDatabases(Type connectionType, Func<string, ConnectionSource> sourceOfTheDatabaseReservedFor, Action<string, IReadOnlyList<string>>? declareSchema)
{
   readonly Type _connectionType = connectionType;
   readonly Func<string, ConnectionSource> _sourceOfTheDatabaseReservedFor = sourceOfTheDatabaseReservedFor;
   readonly Action<string, IReadOnlyList<string>>? _declareSchema = declareSchema;
   readonly IThreadShared<Dictionary<string, ConnectionSource>> _sourcesByReservationName = IThreadShared.New(new Dictionary<string, ConnectionSource>());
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

   ///<summary>The source of the connections to the database reserved for <paramref name="reservationName"/>, the same each time: the first<br/>
   /// connection it opens reserves the database. Only for the engine whose pool the root selected.</summary>
   internal ConnectionSource<TConnection, TSettings> SourceFor<TConnection, TSettings>(string reservationName)
      where TConnection : DbConnection
      where TSettings : DbConnectionStringBuilder, new()
   {
      AssertSupplies<TConnection>();
      return (ConnectionSource<TConnection, TSettings>)_sourcesByReservationName.Locked(it => it.GetOrAdd(reservationName, constructor: () => _sourceOfTheDatabaseReservedFor(reservationName)));
   }

   void AssertSupplies<TConnection>() where TConnection : DbConnection =>
      State.Assert(_connectionType == typeof(TConnection),
                   $"This test pool supplies {_connectionType.FullName}, but the domain database requires {typeof(TConnection).FullName}.");

   ///<summary>Registers a named domain database against the root's pool, or else as <paramref name="outsideATestPool"/> registers it: on the<br/>
   /// production database that application configuration, or the connection string the declaration was given, names. Making the latter choice<br/>
   /// visible to <see cref="Register{TConnection, TPool, TAnyLayersPool}"/> prevents a later pool selection from silently leaving this database<br/>
   /// connected to production.</summary>
   ///<remarks>On the pool's branch, it also registers the <see cref="PooledDomainDatabase"/>, by which what registers after it tells.</remarks>
   internal static IComponentRegistrar RegisterNamedDatabase<TDatabase>(
      IComponentRegistrar registrar, string reservationName, Func<PooledDatabases, TDatabase> fromTestPool, ComponentRegistration<TDatabase> outsideATestPool)
      where TDatabase : class
   {
      if(registrar.IsRegistered<PooledDatabases>())
         return registrar.Register(Singleton.For<TDatabase>().CreatedBy(fromTestPool),
                                   Singleton.For<PooledDomainDatabase>().CreatedBy((PooledDatabases pool) => new PooledDomainDatabase(pool, reservationName)));

      registrar.Register(outsideATestPool);
      if(!registrar.IsRegistered<NamedDatabaseOutsideATestPool>())
         registrar.Register(Singleton.For<NamedDatabaseOutsideATestPool>().Instance(NamedDatabaseOutsideATestPool.Instance));
      return registrar;
   }

   sealed class NamedDatabaseOutsideATestPool
   {
      internal static readonly NamedDatabaseOutsideATestPool Instance = new();
   }

   ///<summary>Installs the pool <paramref name="createPool"/> creates in the root, the one pool of the root and its clones, which the root<br/>
   /// disposes, resolved as a <typeparamref name="TPool"/> and as a <typeparamref name="TAnyLayersPool"/>. Clones obtain the same databases from<br/>
   /// that root: <paramref name="sourceOfTheDatabaseReservedFor"/> gives the pool's database for a reservation name.</summary>
   ///<remarks>With <paramref name="declareSchemas"/>, by which the containers that use a database declare their tables to the pool, the pool sets<br/>
   /// the databases' schemas up, rather than leaving them to the databases' users, as production does: see <see cref="StatementsLeftToTheContainer"/><br/>
   /// and <see cref="NumberOfAnEndpointJoining"/>.</remarks>
   internal static IComponentRegistrar Register<TConnection, TPool, TAnyLayersPool>(IComponentRegistrar registrar,
                                                                                    Func<TPool> createPool,
                                                                                    Func<TPool, Func<string, ConnectionSource>> sourceOfTheDatabaseReservedFor,
                                                                                    Func<TPool, Action<string, IReadOnlyList<string>>>? declareSchemas)
      where TConnection : DbConnection
      where TPool : class, TAnyLayersPool, IDisposable
      where TAnyLayersPool : class
   {
      State.Assert(!registrar.IsClone && !registrar.IsRegistered<TAnyLayersPool>(),
                   () => "Select one test database pool on the root before declaring named databases or creating clones.");
      State.Assert(!registrar.IsRegistered<NamedDatabaseOutsideATestPool>(),
                   () => "A named domain database is already declared to use its production database, which application configuration or its connection string names. Select the test database pool before declaring any named domain database.");
      return registrar.Register(Singleton.For<TPool, TAnyLayersPool>()
                                         .DelegateToParentServiceLocatorWhenCloning()
                                         .CreatedBy(createPool),
                                Singleton.For<PooledDatabases>()
                                         .DelegateToParentServiceLocatorWhenCloning()
                                         .CreatedBy((TPool pool) => new PooledDatabases(typeof(TConnection), sourceOfTheDatabaseReservedFor(pool), declareSchemas?.Invoke(pool))));
   }
}
