using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.Sqlite._internal;
using Compze.Sql.Sqlite._private;

namespace Compze.Sql.Sqlite.Wiring._internal;

///<summary>Registers the connection pool of an auxiliary database of the <see cref="SqliteDomainDatabase"/> the container declares:<br/>
/// a database of a Compze component's own beside the domain database, with its own file and thus its own per-database write gate<br/>
/// (see <see cref="Compze.Sql.Sqlite._private.SqliteWriteGate"/>). The domain database says where it is, by the auxiliary database's name.</summary>
///<remarks>The component that owns an auxiliary database defines a pool type of its own for it: a marker interface extending<br/>
/// <see cref="ISqliteConnectionPool"/>, since the container resolves by service type and cannot hold two registrations of the same type.<br/>
/// It registers the pool here, with the auxiliary database's name and the factory that constructs the pool.</remarks>
static class SqliteAuxiliaryDatabaseConnectionPoolRegistrar
{
   extension(IComponentRegistrar @this)
   {
      internal IComponentRegistrar SqliteAuxiliaryDatabaseConnectionPool<TPool>(string auxiliaryDatabaseName, Func<Func<string>, TPool> createPool) where TPool : class, ISqliteConnectionPool
      {
         //Pass the type argument explicitly at every call site: inferred from createPool's return type, TPool silently binds to
         //the concrete pool class, registering a service type no consumer resolves.
         Contract.Argument.Assert(typeof(TPool).IsInterface, () => $"{typeof(TPool).FullName} is a concrete type - register the auxiliary pool under the marker interface its consumers resolve: SqliteAuxiliaryDatabaseConnectionPool<IMyAuxiliaryPool>(...).");

         return @this.Register(
            Singleton.For<TPool>()
                     .CreatedBy((SqliteDomainDatabase domainDatabase) => createPool(() => domainDatabase.ConnectionStringOfItsAuxiliaryDatabase(auxiliaryDatabaseName))));
      }
   }
}
