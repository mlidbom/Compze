using Compze.Internals.Sql.SerializedData;

namespace Compze.Teventive.TeventStore.MicrosoftSql._private;

///<summary>The <see cref="ISerializedDataStoreMigrator"/> of the tevent store in a SQL Server domain database, which refuses every migration: the tevent store's<br/>
/// serialized data can't be migrated yet. Registered all the same, so that a container that declares the tevent store checks, as it first uses the<br/>
/// database, that its serialized data is at the versions the container's build declares.</summary>
sealed class MsSqlTeventStoreMigrator : ISerializedDataStoreMigrator
{
   public string StoreName => "the tevent store";

   public Task<IAsyncDisposable> TakeExclusiveUseAsync(CancellationToken cancellationToken) => Task.FromException<IAsyncDisposable>(Refusal());

   public Task VerifyStoredTypesAreMappedAsync(ISerializedDataMigration migration, CancellationToken cancellationToken) => Task.FromException(Refusal());

   public Task MigrateAsync(ISerializedDataMigration migration, CancellationToken cancellationToken) => Task.FromException(Refusal());

   static InvalidOperationException Refusal() =>
      new("The tevent store's serialized data can't be migrated yet, so the migration of the domain database's serialized data rewrote nothing. "
        + "Run the migration with a container that doesn't declare the tevent store, if the tevent store stores nothing in the database.");
}
