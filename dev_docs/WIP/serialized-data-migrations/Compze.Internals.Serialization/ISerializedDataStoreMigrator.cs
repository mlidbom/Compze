using System.Data.Common;
using Compze.SerializedData;

namespace Compze.Internals.Serialization;

///<summary>Migrates the serialized data of one store in a domain database, such as the tevent store, the document db, the memory image<br/>
/// state store, or the inboxes and outboxes of the database's endpoints. <see cref="ISerializedDataMigrator"/> runs every store's<br/>
/// migrator in its transaction.</summary>
///<remarks>Each store's SQL layer registers its migrator where it registers its schema. A database that contains data of a store whose<br/>
/// migrator the migrating container doesn't have is not migrated. For that, each schema contribution gets a name, which the creation<br/>
/// of the schema records in the database: today a contribution is only statements, and nothing records which stores a database has.</remarks>
public interface ISerializedDataStoreMigrator
{
   ///<summary>The name that messages identify the store by, such as <c>the tevent store</c>.</summary>
   string StoreName { get; }

   ///<summary>Takes the locks that the store's users take, such as the process lock of each endpoint registered in the database, and<br/>
   /// returns a hold whose disposal releases them. Fails immediately, with a message that says which process holds a lock, if one is held.</summary>
   Task<IAsyncDisposable> TakeExclusiveUseAsync(CancellationToken cancellationToken);

   ///<summary>Rewrites every value that the store has in the database: reads it with a serializer at <see cref="ISerializedDataMigration.From"/>,<br/>
   /// writes it with one at <see cref="ISerializedDataMigration.To"/>, and reports each rewritten value to<br/>
   /// <see cref="ISerializedDataMigration.VerifyRewrittenValue"/>. It runs its statements on <see cref="ISerializedDataMigration.Connection"/>,<br/>
   /// in <see cref="ISerializedDataMigration.Transaction"/>.</summary>
   ///<remarks>It changes rows only. A statement that changes the shape of a table has no place here: MySQL commits at each such<br/>
   /// statement, which would end the migration's transaction.</remarks>
   ///<remarks>Fails for a stored value of a type that the container has no type mapping for, with a message that says which type.</remarks>
   Task MigrateAsync(ISerializedDataMigration migration, CancellationToken cancellationToken);
}

///<summary>One migration of a domain database, as each <see cref="ISerializedDataStoreMigrator"/> takes part in it.</summary>
public interface ISerializedDataMigration
{
   ///<summary>The versions that the database is at, and its stored values are read at.</summary>
   SerializedDataVersions From { get; }

   ///<summary>The versions that the build declares, and the stored values are rewritten at.</summary>
   SerializedDataVersions To { get; }

   ///<summary>The database session that the migration runs on, which holds the migration's locks.</summary>
   DbConnection Connection { get; }

   ///<summary>The migration's transaction on <see cref="Connection"/>, which every statement of the migration runs in.</summary>
   DbTransaction Transaction { get; }

   ///<summary>Verifies that <paramref name="rewritten"/>, a value of a <paramref name="declaredType"/> that the store rewrote, lost nothing of<br/>
   /// <paramref name="stored"/>: it reads the rewritten value, serializes it again, and compares the result with the stored value, member<br/>
   /// by member, as <see cref="IStoredJson.WhatTheRewriteLost"/> does today. Fails the migration for a member whose value was lost, with<br/>
   /// a message that says which member.</summary>
   ///<remarks>Member order, formatting, members stored as null, renamed members under their new names and removed members are no loss.</remarks>
   void VerifyRewrittenValue(Type declaredType, string stored, string rewritten);
}
