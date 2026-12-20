using System.Data.Common;
using Compze.SerializedData;

namespace Compze.Internals.Serialization;

///<summary>Migrates the serialized data of one store in a domain database, such as the tevent store, the document db, the memory image<br/>
/// state store, or the inboxes and outboxes of the database's endpoints. <see cref="ISerializedDataMigrator"/> runs the migrator of<br/>
/// every store that its container declares.</summary>
///<remarks>Each store's SQL layer registers its migrator where it registers its schema.</remarks>
public interface ISerializedDataStoreMigrator
{
   ///<summary>The name that messages identify the store by, such as <c>the tevent store</c>.</summary>
   string StoreName { get; }

   ///<summary>Takes the locks that the store's users take, such as the process lock of each endpoint registered in the database, and<br/>
   /// returns a hold whose disposal releases them. Fails immediately, with a message that says which process holds a lock, if one is held.</summary>
   ///<remarks>Called for every store before any store rewrites anything, so that an endpoint that was not stopped fails the migration<br/>
   /// before it has changed the database.</remarks>
   Task<IAsyncDisposable> TakeExclusiveUseAsync(CancellationToken cancellationToken);

   ///<summary>Fails if the store has a row whose type the container has no type mapping for, with a message that says which type.<br/>
   /// Called for every store before any store rewrites anything.</summary>
   Task VerifyStoredTypesAreMappedAsync(ISerializedDataMigration migration, CancellationToken cancellationToken);

   ///<summary>Rewrites every value that the store has in the database: reads it with a serializer at <see cref="ISerializedDataMigration.From"/>,<br/>
   /// writes it with the store's own serializer, which serializes at <see cref="ISerializedDataMigration.To"/>, and reports each rewritten value to<br/>
   /// <see cref="ISerializedDataMigration.VerifyRewrittenValue"/>. It rewrites in batches, each in a transaction of its own on<br/>
   /// <see cref="ISerializedDataMigration.Connection"/>.</summary>
   ///<remarks>It changes rows only, never the shape of a table.</remarks>
   Task MigrateAsync(ISerializedDataMigration migration, CancellationToken cancellationToken);
}

///<summary>One migration of a domain database, as each <see cref="ISerializedDataStoreMigrator"/> takes part in it.</summary>
public interface ISerializedDataMigration
{
   ///<summary>The versions that the database is at, and its stored values are read at.</summary>
   SerializedDataVersions From { get; }

   ///<summary>The versions that the build declares, and the stored values are rewritten at.</summary>
   SerializedDataVersions To { get; }

   ///<summary>The database session that the migration runs on.</summary>
   DbConnection Connection { get; }

   ///<summary>Verifies that <paramref name="rewritten"/>, a value of a <paramref name="declaredType"/> that the store rewrote, lost nothing of<br/>
   /// <paramref name="stored"/>: it reads the rewritten value, serializes it again, and compares the result with the stored value, member<br/>
   /// by member, as <see cref="IStoredJson.WhatTheRewriteLost"/> does today. Fails the migration for a member whose value was lost, with<br/>
   /// a message that says which member.</summary>
   ///<remarks>Member order, formatting, members stored as null, renamed members under their new names and removed members are no loss.</remarks>
   void VerifyRewrittenValue(Type declaredType, string stored, string rewritten);
}
