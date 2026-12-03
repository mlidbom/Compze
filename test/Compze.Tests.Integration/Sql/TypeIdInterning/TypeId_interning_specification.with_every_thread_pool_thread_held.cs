using Compze.Must;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Sql.TypeIdInterning;

///<summary>The interner's synchronous calls, each run while every thread-pool thread is held (<see cref="EveryThreadPoolThreadHeld"/>):<br/>
/// a call that finishes needs no pool thread. One that waits for one stalls whenever the pool is busy, as it is under load.</summary>
///<remarks>Interning a type it hasn't interned before writes it under the interner's write lock, a lock of the database server's own.</remarks>
public partial class TypeId_interning_specification
{
   ///<summary>Nothing has used the database yet: the first call reserves it from the DbPool and creates the interner's tables.</summary>
   public class before_a_type_was_interned : TypeId_interning_specification
   {
      [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
      public class while_every_thread_pool_thread_is_held : before_a_type_was_interned
      {
         [PCT] public void a_synchronous_GetOrInternId_of_a_type_interns_it_as_an_id_that_GetTypeId_gives_the_type_for() =>
            EveryThreadPoolThreadHeld.Run(() =>
            {
               var map = MappedDeployment();
               var interner = InternerOver(map);
               return interner.GetTypeId(interner.GetOrInternId(IdOf(map))).Type;
            }, PatienceForReservingTheDatabaseAndCreatingTheTables).Must().Be(typeof(CQRS.UserRegistered));

         ///<summary>Longer than <see cref="EveryThreadPoolThreadHeld.PatienceForACallThatNeedsNoPoolThread"/>: reserving the database and<br/>
         /// creating the tables takes seconds on a busy database server.</summary>
         static readonly TimeSpan PatienceForReservingTheDatabaseAndCreatingTheTables = TimeSpan.FromSeconds(30);
      }
   }

   ///<summary>A deployment that classifies the type as stable interned it: the database holds its stable spelling only.</summary>
   public class after_a_type_was_interned_under_its_stable_spelling : TypeId_interning_specification
   {
      readonly int _internedId;

      public after_a_type_was_interned_under_its_stable_spelling()
      {
         var map = StableDeployment();
         _internedId = InternerOver(map).GetOrInternId(IdOf(map));
      }

      [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
      public class while_every_thread_pool_thread_is_held : after_a_type_was_interned_under_its_stable_spelling
      {
         [PCT] public void a_synchronous_GetOrInternId_of_it_under_its_mapped_spelling_links_that_spelling_to_its_id() =>
            EveryThreadPoolThreadHeld.Run(() =>
            {
               var map = MappedDeployment();
               return InternerOver(map).GetOrInternId(IdOf(map));
            }).Must().Be(_internedId);
      }
   }

   public class after_a_type_was_interned_under_its_mapped_spelling : TypeId_interning_specification
   {
      readonly int _internedId;

      public after_a_type_was_interned_under_its_mapped_spelling()
      {
         var map = MappedDeployment();
         _internedId = InternerOver(map).GetOrInternId(IdOf(map));
      }

      [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
      public class while_every_thread_pool_thread_is_held : after_a_type_was_interned_under_its_mapped_spelling
      {
         [PCT] public void a_synchronous_GetTypeId_of_its_id_through_a_new_interner_gives_the_type() =>
            EveryThreadPoolThreadHeld.Run(() => InternerOver(MappedDeployment()).GetTypeId(_internedId).Type).Must().Be(typeof(CQRS.UserRegistered));

         [PCT] public void a_synchronous_GetOrInternId_of_it_through_a_new_interner_gives_its_id() =>
            EveryThreadPoolThreadHeld.Run(() =>
            {
               var map = MappedDeployment();
               return InternerOver(map).GetOrInternId(IdOf(map));
            }).Must().Be(_internedId);
      }
   }
}
