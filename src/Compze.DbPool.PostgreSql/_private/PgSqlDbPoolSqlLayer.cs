using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.PostgreSql._private;

sealed class PgSqlDbPoolSqlLayer : IDbPoolSqlLayer
{
   public static IComponentRegistrar RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<IDbPoolSqlLayer>()
                                  .DelegateToParentServiceLocatorWhenCloning()
                                  .CreatedBy(() => new PgSqlDbPoolSqlLayer()));

   const string ConnectionStringConfigurationParameterName = "COMPOSABLE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING";

   readonly PgSqlInstance _instance;

   PgSqlDbPoolSqlLayer() =>
      _instance = new PgSqlInstance(Environment.GetEnvironmentVariable(ConnectionStringConfigurationParameterName)
                                 ?? "Host=localhost;Database=postgres;Username=postgres;Password=Development!1;");

   public string ConnectionStringFor(DbPoolDatabase db) => _instance.ConnectionStringFor(db.Name);

   public void EnsureDatabaseExistsAndIsEmpty(DbPoolDatabase db, CancellationToken cancellationToken) => _instance.EnsureDatabaseExistsAndIsEmpty(db.Name, cancellationToken);

   ///<summary>Clears the driver pools for the returned connection strings and the pools Compze opens with automatic enlistment disabled,<br/>
   /// including pools Compze registered for operations that commit on their own.</summary>
   public void Dispose(IReadOnlyList<DbPoolDatabase> reservedDatabases)
   {
      foreach(var database in reservedDatabases) PgSqlInstance.ClearDriverPools(ConnectionStringFor(database));
   }

   public void ResetDatabase(DbPoolDatabase db, CancellationToken cancellationToken) => _instance.ResetDatabase(db.Name, cancellationToken);
}
