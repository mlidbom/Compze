using System.Data.Common;
using Compze.DbPool;
using Compze.DependencyInjection.Abstractions;
using Compze.Sql.Common._internal;

namespace Compze.Sql.Testing._internal;

///<summary>How each database's testing package installs a root container's pool of test databases, which supplies the root's named domain<br/>
/// databases and those of its clones.</summary>
static class TestDatabasePools
{
   ///<summary>Installs the pool <paramref name="createPool"/> creates in the root <paramref name="registrar"/>, for the named domain databases<br/>
   /// whose connections are <typeparamref name="TConnection"/>s, with their schemas set up as <paramref name="schemas"/> says.</summary>
   internal static IComponentRegistrar Register<TConnection>(IComponentRegistrar registrar, Func<IDbPool> createPool, TestDatabaseSchemas schemas)
      where TConnection : DbConnection =>
      PooledDatabaseConnectionStrings.Register<TConnection, IDbPool>(registrar, createPool,
                                                                    pool => reservationName => pool.ConnectionStringFor(reservationName),
                                                                    pool => (reservationName, cancellationToken) => pool.ConnectionStringForAsync(reservationName, cancellationToken),
                                                                    declareSchemas: schemas == TestDatabaseSchemas.SetUpByThePool ? pool => pool.DeclareSchema : null);
}
