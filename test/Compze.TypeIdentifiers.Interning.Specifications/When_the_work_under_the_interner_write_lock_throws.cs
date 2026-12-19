using Compze.Must;
using Compze.TypeIdentifiers.Interning.Specifications.TestInfrastructure;
using static Compze.Must.MustActions;

namespace Compze.TypeIdentifiers.Interning.Specifications;

///<summary>The work that <see cref="ITypeIdInternerPersistence.MutateUnderWriteLock{T}"/> runs fails: what fails it must reach the caller,<br/>
/// and the interner's write lock must be free for the next work, whatever became of the database session the work ran on.</summary>
public class When_the_work_under_the_interner_write_lock_throws : IDisposable
{
   readonly InternerOnAPooledDatabase _theInterner = new("interner write lock", new TypeMapBuilder().MapTypesFromAssemblyContaining<UserRegistered>().Build());

   ITypeIdInternerPersistence Persistence => _theInterner.Persistence;

   public When_the_work_under_the_interner_write_lock_throws() => Persistence.EnsureInitialized();

   public void Dispose()
   {
      _theInterner.Dispose();
      GC.SuppressFinalize(this);
   }

   ///<summary>Work under the write lock that takes the lock again: it waits for the lock only if a failed work left it held.</summary>
   string? TheNextWork() => Persistence.MutateUnderWriteLock(session => session.CurrentNameOf(0));

   sealed class TheWorkFailed : Exception;

   public class with_its_database_session_intact : When_the_work_under_the_interner_write_lock_throws
   {
      readonly Exception _failure;

      public with_its_database_session_intact() =>
         _failure = Invoking(() => Persistence.MutateUnderWriteLock<int>(_ => throw new TheWorkFailed())).Must().Throw<Exception>().Which;

      [EachDatabaseTheory] public void the_works_exception_surfaces() => _failure.Must().BeAssignableTo<TheWorkFailed>();
      [EachDatabaseTheory] public void the_next_work_takes_the_write_lock() => TheNextWork().Must().BeNull();
   }

   public class after_the_database_server_ended_its_database_session : When_the_work_under_the_interner_write_lock_throws
   {
      readonly Exception _failure;

      public after_the_database_server_ended_its_database_session() =>
         _failure = Invoking(() => Persistence.MutateUnderWriteLock<int>(session =>
         {
            ServerDatabaseSessions.EndEverySessionOn(_theInterner.Database);
            Invoking(() => session.CurrentNameOf(0)).Must().Throw<Exception>();
            throw new TheWorkFailed();
         })).Must().Throw<Exception>().Which;

      [EachDatabaseTheory] public void the_works_exception_surfaces() => _failure.Must().BeAssignableTo<TheWorkFailed>();
      [EachDatabaseTheory] public void the_next_work_takes_the_write_lock() => TheNextWork().Must().BeNull();
   }
}
