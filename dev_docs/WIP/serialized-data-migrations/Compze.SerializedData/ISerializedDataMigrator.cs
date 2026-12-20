namespace Compze.SerializedData;

///<summary>Migrates the serialized data in a domain database to the versions that the application's build declares with<br/>
/// <see cref="SerializedDataVersionAttribute"/>. Resolved from a container that declares the database, the SQL layer of each store that<br/>
/// has data in it, and the type mappings of every type that is stored in it.</summary>
///<remarks>An application runs it from a program of its own, when it deploys a build that declares later versions. Until then, the<br/>
/// application's containers serialize at the versions the database records, so the new build runs on the database as it is.</remarks>
///<remarks>The container that runs the migration needs more than any one endpoint's container has: a domain database can be shared by<br/>
/// several endpoints, each with stored tessages of types that the others don't map.</remarks>
public interface ISerializedDataMigrator
{
   //review-naming: ISerializedDataMigrator, with GetDatabaseVersionsAsync and MigrateAsync.

   ///<summary>The versions that the database records its serialized data to be at.</summary>
   ///<remarks>A database with no record of an assembly's version is at the build's version of it if the database contains no stored data,<br/>
   /// and that version is recorded when a container first uses the database. If it contains stored data, which was then stored before<br/>
   /// versions were recorded, it is at version 0.</remarks>
   Task<SerializedDataVersions> GetDatabaseVersionsAsync(CancellationToken cancellationToken = default);

   ///<summary>Rewrites all serialized data in the database at the versions the build declares, and records those versions: all of it, or<br/>
   /// none. Does nothing when the database is already at those versions. It changes rows only, never the shape of a table.</summary>
   ///<remarks><b>It requires exclusive use of the database.</b> It takes the process lock of every endpoint that is registered in the<br/>
   /// database, and the lock of the memory image state store, and holds them until it is done. It fails immediately, with a message that<br/>
   /// says which process holds a lock, if one of them is held.</remarks>
   ///<remarks><b>It runs in one transaction of its own,</b> on one database session, which contains every rewritten value and the<br/>
   /// recorded versions. A failure rolls all of it back. It is the database's own transaction, not one of System.Transactions, whose<br/>
   /// longest transaction is ten minutes. Called inside a transaction of the caller's, it refuses to run.</remarks>
   ///<remarks><b>It verifies every value it rewrites:</b> it reads the rewritten value, serializes it again, and compares the result with<br/>
   /// the stored value, member by member. A member whose value was lost fails the migration, with a message that says which member of<br/>
   /// which value.</remarks>
   ///<remarks><b>It fails, changing nothing, when it can't migrate everything:</b> when the database contains a value of a type that<br/>
   /// the container has no type mapping for, when it contains data of a store whose SQL layer the container doesn't declare, when it is at<br/>
   /// a later version than the build declares, and when it is at an earlier version than<br/>
   /// <see cref="SerializedDataVersionAttribute.MinimumSupportedVersion"/>.</remarks>
   Task<SerializedDataMigrationResult> MigrateAsync(CancellationToken cancellationToken = default);
}
