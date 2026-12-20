using Compze.Internals.Sql.SerializedData;

namespace Compze.DocumentDb.MicrosoftSql._private;

///<summary>The <see cref="ISerializedDataStoreMigrator"/> of the document db in a SQL Server domain database, which refuses every migration: the document db's<br/>
/// serialized data can't be migrated yet. Registered all the same, so that a container that declares the document db checks, as it first uses the<br/>
/// database, that its serialized data is at the versions the container's build declares.</summary>
sealed class MsSqlDocumentDbMigrator : ISerializedDataStoreMigrator
{
   public string StoreName => "the document db";

   public Task<IAsyncDisposable> TakeExclusiveUseAsync(CancellationToken cancellationToken) => Task.FromException<IAsyncDisposable>(Refusal());

   public Task VerifyStoredTypesAreMappedAsync(ISerializedDataMigration migration, CancellationToken cancellationToken) => Task.FromException(Refusal());

   public Task MigrateAsync(ISerializedDataMigration migration, CancellationToken cancellationToken) => Task.FromException(Refusal());

   static InvalidOperationException Refusal() =>
      new("The document db's serialized data can't be migrated yet, so the migration of the domain database's serialized data rewrote nothing. "
        + "Run the migration with a container that doesn't declare the document db, if the document db stores nothing in the database.");
}
