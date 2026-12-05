using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers.Interning;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Sql.TypeIdInterning;

///<summary>The work that <see cref="ITypeIdInternerPersistence.MutateUnderWriteLock{T}"/> runs fails: what fails it must reach the caller,<br/>
/// and the interner's write lock must be free for the next work, whatever became of the database session the work ran on.</summary>
public class When_the_work_under_the_interner_write_lock_throws : UniversalTestBase
{
   const string DatabaseName = "interner write lock";

   readonly IDependencyInjectionContainer _container = TestingContainerOnTheDatabase();

   ITypeIdInternerPersistence Persistence => _container.Resolve<ITypeIdInternerPersistence>();

   public When_the_work_under_the_interner_write_lock_throws() => Persistence.EnsureInitialized();

   protected override void DisposeInternal() => _container.Dispose();

   static IDependencyInjectionContainer TestingContainerOnTheDatabase()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsPluggableComponents(DatabaseName)
             .TypeIdentifierMapper(registrar => registrar.RequireIntegrationTestTypeMappings());
      return builder.Build();
   }

   ///<summary>Work under the write lock that takes the lock again: it waits for the lock only if a failed work left it held.</summary>
   string? TheNextWork() => Persistence.MutateUnderWriteLock(session => session.CurrentNameOf(0));

   sealed class TheWorkFailed : Exception;

   public class with_its_database_session_intact : When_the_work_under_the_interner_write_lock_throws
   {
      readonly Exception _failure;

      public with_its_database_session_intact() =>
         _failure = Invoking(() => Persistence.MutateUnderWriteLock<int>(_ => throw new TheWorkFailed())).Must().Throw<Exception>().Which;

      [PCT] public void the_works_exception_surfaces() => _failure.Must().BeAssignableTo<TheWorkFailed>();
      [PCT] public void the_next_work_takes_the_write_lock() => TheNextWork().Must().BeNull();
   }

   public class after_the_database_server_ended_its_database_session : When_the_work_under_the_interner_write_lock_throws
   {
      Exception _failure = null!;

      protected override Task InitializeAsyncInternal()
      {
         Xunit.Assert.SkipUnless(TestEnv.SqlLayer is SqlLayer.MsSql or SqlLayer.PgSql or SqlLayer.MySql, "SQLite's write lock is no database server session's.");
         var connectionString = _container.Resolve<DbPool.IDbPool>().ConnectionStringFor(DatabaseName);
         _failure = Invoking(() => Persistence.MutateUnderWriteLock<int>(session =>
         {
            ServerDatabaseSessions.EndEverySessionOn(connectionString);
            Invoking(() => session.CurrentNameOf(0)).Must().Throw<Exception>();
            throw new TheWorkFailed();
         })).Must().Throw<Exception>().Which;
         return Task.CompletedTask;
      }

      [PCT] public void the_works_exception_surfaces() => _failure.Must().BeAssignableTo<TheWorkFailed>();
      [PCT] public void the_next_work_takes_the_write_lock() => TheNextWork().Must().BeNull();
   }
}
