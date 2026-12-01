using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.Sql.Common._internal;

///<summary>The root test container's source of connection strings for named domain databases. Its SQL provider also
/// identifies which domain database declarations may draw from the pool.</summary>
sealed class PooledDatabaseConnectionStrings(Type connectionType, Func<string, string> connectionStringFor)
{
   readonly Type _connectionType = connectionType;
   readonly Func<string, string> _connectionStringFor = connectionStringFor;

   ///<summary>Looks up a name only for the engine whose pool the root selected.</summary>
   internal string For<TConnection>(string reservationName) where TConnection : DbConnection
   {
      State.Assert(_connectionType == typeof(TConnection),
                   () => $"This test pool supplies {_connectionType.FullName}, but the domain database requires {typeof(TConnection).FullName}.");
      return _connectionStringFor(reservationName);
   }

   ///<summary>Registers a named domain database against the root's pool, or commits it to application configuration.
   /// Making the latter choice visible to <see cref="Register{TConnection, TPool}"/> prevents a later pool selection
   /// from silently leaving this database connected to production.</summary>
   internal static IComponentRegistrar RegisterNamedDatabase<TDatabase, TConfiguration>(
      IComponentRegistrar registrar, Func<PooledDatabaseConnectionStrings, TDatabase> fromTestPool, Func<TConfiguration, TDatabase> fromConfiguration)
      where TDatabase : class
      where TConfiguration : class
   {
      var database = Singleton.For<TDatabase>();
      if(registrar.IsRegistered<PooledDatabaseConnectionStrings>())
         return registrar.Register(database.CreatedBy(fromTestPool));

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
   internal static IComponentRegistrar Register<TConnection, TPool>(IComponentRegistrar registrar,
                                                                     Action<IComponentRegistrar> registerPool,
                                                                     Func<TPool, Func<string, string>> connectionStrings)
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
                                         .CreatedBy((TPool pool) => new PooledDatabaseConnectionStrings(typeof(TConnection), connectionStrings(pool))));
   }
}
