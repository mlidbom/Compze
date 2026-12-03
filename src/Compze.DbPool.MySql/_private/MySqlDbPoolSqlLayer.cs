using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.MySql._private;

sealed class MySqlDbPoolSqlLayer : IDbPoolSqlLayer
{
   public static IComponentRegistrar RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<IDbPoolSqlLayer>()
                                  .DelegateToParentServiceLocatorWhenCloning()
                                  .CreatedBy(() => new MySqlDbPoolSqlLayer()));

   const string ConnectionStringConfigurationParameterName = "COMPOSABLE_MYSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING";

   readonly MySqlInstance _instance;

   MySqlDbPoolSqlLayer() =>
      _instance = new MySqlInstance(Environment.GetEnvironmentVariable(ConnectionStringConfigurationParameterName)
                                 ?? "Server=localhost;Database=mysql;Uid=root;Pwd=Development!1;");

   public string ConnectionStringFor(DbPoolDatabase db) => _instance.ConnectionStringFor(db.Name);

   public void EnsureDatabaseExistsAndIsEmpty(DbPoolDatabase db, CancellationToken cancellationToken) => ResetDatabase(db, cancellationToken);

   ///<summary>Clears the driver pools for the returned connection strings and the pools Compze opens with automatic enlistment disabled,<br/>
   /// including pools Compze registered for operations that commit on their own.</summary>
   public void Dispose(IReadOnlyList<DbPoolDatabase> reservedDatabases)
   {
      foreach(var database in reservedDatabases) MySqlInstance.ClearDriverPools(ConnectionStringFor(database));
   }

   public void ResetDatabase(DbPoolDatabase db, CancellationToken cancellationToken) => _instance.ResetDatabase(db.Name, cancellationToken);
}
