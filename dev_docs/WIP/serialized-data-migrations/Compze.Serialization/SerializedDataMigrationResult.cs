namespace Compze.Serialization;

///<summary>What <see cref="ISerializedDataMigrator.MigrateAsync"/> did: the versions it migrated the database from and to, and how many<br/>
/// values it rewrote.</summary>
public sealed class SerializedDataMigrationResult
{
   internal SerializedDataMigrationResult(SerializedDataVersions from, SerializedDataVersions to, long rewrittenValueCount)
   {
      From = from;
      To = to;
      RewrittenValueCount = rewrittenValueCount;
   }

   ///<summary>The versions the database was at before the migration.</summary>
   public SerializedDataVersions From { get; }

   ///<summary>The versions the database is at after the migration: those the build declares.</summary>
   public SerializedDataVersions To { get; }

   ///<summary>The number of stored values that the migration rewrote: 0 when the database was already at <see cref="To"/>.</summary>
   public long RewrittenValueCount { get; }
}
