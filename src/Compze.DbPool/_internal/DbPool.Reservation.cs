namespace Compze.DbPool._internal;

partial class DbPool
{
   ///<summary>
   /// The database a <see cref="DbPool"/> holds for one reservation name: borrowed from the pool's lender by the first
   /// <see cref="DbPool.ConnectionStringFor"/> for the name, which does so outside the pool's lock, while the
   /// other calls for the name wait for it to be ready.
   ///</summary>
   ///<remarks>Read and changed only under the pool's lock, except by the call preparing it: while <see cref="IsBeingPrepared"/>, no
   /// other thread changes it.</remarks>
   sealed class Reservation
   {
      ///<summary>The database the lender lent for the name: null until a call has borrowed one, and while every call that tried failed.</summary>
      internal LentDatabase? LentDatabase { get; private set; }

      ///<summary>The schema the lender sets the database up with as it lends it: what the containers using it declared before.</summary>
      internal DatabaseSchema Schema { get; private set; } = DatabaseSchema.None;

      ///<summary>Adds <paramref name="statements"/> to the <see cref="Schema"/>. Once a call prepares the database, its schema can't change:<br/>
      /// statements it lacks then throw.</summary>
      internal void Declare(string reservationName, IReadOnlyList<string> statements)
      {
         var lacking = Schema.Lacking(statements);
         if(lacking.Count == 0) return;
         if(LentDatabase is not null || IsBeingPrepared)
            throw new InvalidOperationException($"""
                                                 The database reserved for '{reservationName}' was set up with its schema as it was reserved, which lacks {lacking.Count} statements declared since, the first of them:
                                                 {lacking[0]}
                                                 A container that joins a database after the database is reserved, such as an endpoint of a host started later, needs a pool that leaves the schemas to the databases' users: TestDatabaseSchemas.CreatedByTheirUsers.
                                                 """);
         Schema = Schema.With(lacking);
      }

      ///<summary>The connection string of <see cref="LentDatabase"/>, for a call that prepared the reservation, or waited until it was prepared.</summary>
      internal string ConnectionString => LentDatabase?.ConnectionString
                                       ?? throw new InvalidOperationException("The reservation has no database: only a call that prepared it, or waited until it was prepared, reads its connection string.");

      ///<summary>Whether a call is borrowing <see cref="LentDatabase"/> outside the pool's lock.</summary>
      internal bool IsBeingPrepared { get; private set; }

      ///<summary>Makes the calling call the one that prepares the reservation, unless the database is lent already: returns whether it is.</summary>
      internal bool TryBeginPreparation()
      {
         if(IsBeingPrepared) throw new InvalidOperationException("The reservation is being prepared already: a call begins its preparation only while no other call prepares it.");
         if(LentDatabase != null) return false;
         IsBeingPrepared = true;
         return true;
      }

      ///<summary>Ends the preparation <see cref="TryBeginPreparation"/> began: <paramref name="lentDatabase"/> is what it borrowed, null when<br/>
      /// it failed.</summary>
      internal void EndPreparation(LentDatabase? lentDatabase)
      {
         if(!IsBeingPrepared) throw new InvalidOperationException("The reservation isn't being prepared: only the call that began its preparation ends it.");
         LentDatabase = lentDatabase;
         IsBeingPrepared = false;
      }
   }
}
