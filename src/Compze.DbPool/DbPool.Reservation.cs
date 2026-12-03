using Compze.Contracts;
using Compze.DbPool._internal;

namespace Compze.DbPool;

public partial class DbPool
{
   ///<summary>
   /// The database a <see cref="DbPool"/> holds for one reservation name: borrowed from the pool's lender by the first
   /// <see cref="DbPool.ConnectionStringFor"/> for the name, which does so outside the pool's lock, while the
   /// other calls for the name wait for it to be ready.
   ///</summary>
   ///<remarks>Read and changed only under the pool's lock, except by the call preparing it: while <see cref="IsBeingPrepared"/>, no
   /// other thread reads or changes it.</remarks>
   sealed class Reservation
   {
      ///<summary>The database the lender lent for the name: null until a call has borrowed one, and while every call that tried failed.</summary>
      internal LentDatabase? LentDatabase { get; private set; }

      ///<summary>Whether a call is borrowing <see cref="LentDatabase"/> outside the pool's lock.</summary>
      internal bool IsBeingPrepared { get; private set; }

      ///<summary>Makes the calling call the one that prepares the reservation, unless the database is lent already: returns whether it is.</summary>
      internal bool TryBeginPreparation()
      {
         Contract.State.Assert(!IsBeingPrepared);
         if(LentDatabase != null) return false;
         IsBeingPrepared = true;
         return true;
      }

      ///<summary>Ends the preparation <see cref="TryBeginPreparation"/> began: <paramref name="lentDatabase"/> is what it borrowed, null when<br/>
      /// it failed.</summary>
      internal void EndPreparation(LentDatabase? lentDatabase)
      {
         Contract.State.Assert(IsBeingPrepared);
         LentDatabase = lentDatabase;
         IsBeingPrepared = false;
      }
   }
}
