namespace Compze.SerializedData;

///<summary>Migrates the serialized data in a domain database to the versions that the application's build declares with<br/>
/// <see cref="SerializedDataVersionAttribute"/>. Resolved from a container that declares the database, the SQL layer of each store to<br/>
/// migrate, and the type mappings of every type that is stored in them.</summary>
///<remarks>An administrator runs it, from a program of the application's own, when deploying a build that declares later versions:<br/>
/// with the application stopped, and after taking a backup of the database.</remarks>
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

   ///<summary>Rewrites the serialized data of every store that the container declares, at the versions the build declares, and then<br/>
   /// records those versions. Does nothing when the database is already at those versions. It changes rows only, never the shape of a<br/>
   /// table.</summary>
   ///<remarks><b>It rewrites in batches,</b> each in a database transaction of its own, so that a database of any size can be migrated.<br/>
   /// Called inside a transaction of the caller's, it refuses to run.</remarks>
   ///<remarks><b>It marks the database as being migrated</b> before the first batch, and replaces the mark with the new versions after the<br/>
   /// last. No container uses a marked database. A migration that fails leaves the database partly migrated and marked: restore the<br/>
   /// backup, correct what the failure's message says, and run the migration again.</remarks>
   ///<remarks><b>It verifies every value it rewrites:</b> it reads the rewritten value, serializes it again, and compares the result with<br/>
   /// the stored value, member by member. A member whose value was lost fails the migration, with a message that says which member of<br/>
   /// which value.</remarks>
   ///<remarks><b>It fails before rewriting anything</b> when the database is at a later version than the build declares, when it is at an<br/>
   /// earlier version than <see cref="SerializedDataVersionAttribute.MinimumSupportedVersion"/>, when a store's rows have a type that<br/>
   /// the container has no type mapping for, and when a lock that a store's users take is held, as an endpoint's process lock is while<br/>
   /// the endpoint runs.</remarks>
   ///<remarks>It migrates the stores that the container declares, and no others: a store that is left out stays as it was, and its<br/>
   /// rows then fail to read.</remarks>
   Task<SerializedDataMigrationResult> MigrateAsync(CancellationToken cancellationToken = default);
}
