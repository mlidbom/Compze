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
      Contract.State.Assert(_connectionType == typeof(TConnection),
                            () => $"This test pool supplies {_connectionType.FullName}, but the domain database requires {typeof(TConnection).FullName}.");
      return _connectionStringFor(reservationName);
   }

   ///<summary>Installs the pool in the root. Clones obtain the same lookup and reservations from that root.</summary>
   internal static IComponentRegistrar Register<TConnection, TPool>(IComponentRegistrar registrar,
                                                                     Action<IComponentRegistrar> registerPool,
                                                                     Func<TPool, Func<string, string>> connectionStrings)
      where TConnection : DbConnection
      where TPool : class
   {
      Contract.State.Assert(!registrar.IsClone && !registrar.IsRegistered<TPool>(),
                            () => "Select one test database pool on the root before declaring named databases or creating clones.");
      registerPool(registrar);
      return registrar.Register(Singleton.For<PooledDatabaseConnectionStrings>()
                                         .DelegateToParentServiceLocatorWhenCloning()
                                         .CreatedBy((TPool pool) => new PooledDatabaseConnectionStrings(typeof(TConnection), connectionStrings(pool))));
   }
}
