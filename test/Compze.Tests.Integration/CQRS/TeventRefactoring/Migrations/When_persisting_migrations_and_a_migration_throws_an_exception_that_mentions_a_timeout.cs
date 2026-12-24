using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Common.CQRS.TeventRefactoring.Migrations;
using Compze.Tests.Common.CQRS.TeventRefactoring.Migrations.Tevents;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Teventive.TeventStore.Abstractions.Refactoring.Migrations;
using Compze.Teventive.TeventStore.Refactoring.Migrations;
using Microsoft.Extensions.Time.Testing;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TeventRefactoring.Migrations;

///<summary><see cref="ITeventStore.PersistMigrations"/> runs a taggregate's migrations again only when the database chose their<br/>
/// transaction as a deadlock's victim. A failure that merely says "timeout" is no such thing, and fails the taggregate at once.</summary>
public class When_persisting_migrations_and_a_migration_throws_an_exception_that_mentions_a_timeout : TeventMigrationTestBase
{
   readonly ThrowsAnExceptionThatMentionsATimeout _migration = new();
   readonly IDependencyInjectionContainer _container;
   readonly AggregateException _thrown;

   public When_persisting_migrations_and_a_migration_throws_an_exception_that_mentions_a_timeout()
   {
      IReadOnlyList<ITeventMigration> migrations = [];
      _container = CreateContainerForTeventStoreType(() => migrations, new FakeTimeProvider());
      _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => TestTaggregate.FromTevents(unitOfWork.TaggregateStoreUpdater(), EntityId.New(), EnumerableBX.OfTypes<Ec1, E1>()));

      migrations = [_migration];
      _thrown = Invoking(() => _container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.TeventStore().PersistMigrations())).Must().Throw<AggregateException>().Which;
   }

   protected override async Task DisposeAsyncInternal() => await _container.StopEngineAndDisposeAsync();

   [PCT] public void the_migration_is_given_a_tevent_of_the_taggregate_once() => _migration.TeventsGiven.Must().Be(1);

   [PCT] public void PersistMigrations_throws_an_AggregateException_holding_the_migrations_exception() =>
      _thrown.InnerExceptions.Select(it => it.Message).Must().SequenceEqual([ThrowsAnExceptionThatMentionsATimeout.ExceptionMessage]);

   class ThrowsAnExceptionThatMentionsATimeout() : TeventMigration<ITestTaggregateTevent>(Guid.Parse("5D3A8E21-6B47-4F09-9C2E-7A1B4D8F6E30"), nameof(ThrowsAnExceptionThatMentionsATimeout), "Throws at the first tevent it is given")
   {
      internal const string ExceptionMessage = "4C1E9A72 the migration gave up waiting: TIMEOUT";

      readonly Migrator _migrator = new();

      internal int TeventsGiven => _migrator.TeventsGiven;

      public override ISingleTaggregateInstanceHandlingTeventMigrator CreateSingleTaggregateInstanceHandlingMigrator() => _migrator;

      class Migrator : ISingleTaggregateInstanceHandlingTeventMigrator
      {
         internal int TeventsGiven { get; private set; }

         public void MigrateTevent(ITaggregateTevent<ITaggregateTeventWithIdentity> wrappedTevent, ITeventModifier modifier)
         {
            TeventsGiven++;
            throw new TimeoutException(ExceptionMessage);
         }
      }
   }
}
