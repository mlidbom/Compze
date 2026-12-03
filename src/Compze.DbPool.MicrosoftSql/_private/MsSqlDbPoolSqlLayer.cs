using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.DbPool.MicrosoftSql._private;

sealed class MsSqlDbPoolSqlLayer : IDbPoolSqlLayer
{
   public static IComponentRegistrar RegisterWith(IComponentRegistrar registrar) =>
      registrar.Register(Singleton.For<IDbPoolSqlLayer>()
                                  .DelegateToParentServiceLocatorWhenCloning()
                                  .CreatedBy(() => new MsSqlDbPoolSqlLayer()));

   const string ConnectionStringConfigurationParameterName = "COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING";

   readonly MsSqlInstance _instance;

   MsSqlDbPoolSqlLayer() =>
      _instance = new MsSqlInstance(Environment.GetEnvironmentVariable(ConnectionStringConfigurationParameterName)
                                 ?? "Data Source=localhost;Initial Catalog=master;Integrated Security=True;TrustServerCertificate=True;");

   public string ConnectionStringFor(DbPoolDatabase db) => _instance.ConnectionStringFor(db.Name);

   public void EnsureDatabaseExistsAndIsEmpty(DbPoolDatabase db, CancellationToken cancellationToken) => _instance.EnsureDatabaseExistsAndIsEmpty(db.Name, cancellationToken);

   ///<summary>Clears the driver pools for the returned connection strings,<br/>
   /// including pools Compze registered for operations that commit on their own.</summary>
   public void Dispose(IReadOnlyList<DbPoolDatabase> reservedDatabases)
   {
      foreach(var database in reservedDatabases) MsSqlInstance.ClearDriverPools(ConnectionStringFor(database));
   }

   public void ResetDatabase(DbPoolDatabase db, CancellationToken cancellationToken) => _instance.ResetDatabase(db.Name, cancellationToken);
}
