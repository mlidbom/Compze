using Compze.Tests.Infrastructure.Teventive;
using Compze.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Tests.Common;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.TransactionsBX;
using System.Transactions;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Teventive;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Tests.Common.CQRS.TeventRefactoring.Migrations;
using Compze.Tests.Common.CQRS.TeventRefactoring.Migrations.Tevents;

namespace Compze.Tests.Integration.CQRS;

public class TeventStoreTests : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings());

   protected override void DisposeInternal() => _container.Dispose();

   static IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> RequireTeventIdentities(IReadOnlyList<ITaggregateTevent<ITaggregateTevent>> committedTevents) =>
      [.. committedTevents.Cast<ITaggregateTevent<ITaggregateTeventWithIdentity>>()];

   ///<summary>A new <see cref="TestTaggregate"/>, in no store, that has published <paramref name="teventCount"/> tevents: the <see cref="Ec1"/> that<br/>
   /// creates it, then <see cref="E1"/>s. And the tevents, as published.</summary>
   (TestTaggregate Taggregate, IReadOnlyList<ITaggregateTevent<ITaggregateTevent>> Published) CreateTaggregateWithPublishedTevents(int teventCount)
   {
      var taggregate = new TestTaggregate(_container.RootResolver.Resolve<TaggregateDependencies>());
      var published = new PublishedTeventRecorder(taggregate);
      taggregate.PublishTeventsOfTypes(null, [typeof(Ec1), .. Enumerable.Repeat(typeof(E1), teventCount - 1)]);
      return (taggregate, published.All);
   }

   static void Save(IReadOnlyList<ITaggregateTevent<ITaggregateTevent>> tevents, ITeventStore teventStore) =>
      teventStore.SaveSingleTaggregateTevents(RequireTeventIdentities(tevents));

   [PCT]
   public void StreamTeventsSinceReturnsWholeTeventLogWhenFromTeventIdIsNull() => _container.ScopeFactory.ExecuteInIsolatedScope(scope =>
   {
      var (taggregate, published) = CreateTaggregateWithPublishedTevents(10);
      TransactionScopeBX.Execute(() => Save(published, scope.TeventStore()));

      scope.TeventStore().ListAllTeventsForTestingPurposesAbsolutelyNotUsableForARealTeventStoreOfAnySize().SelectTevents()
                 .ToList()
                 .Must()
                 .DeepEqual([.. taggregate.History]);
   });

   [PCT]
   public void StreamTeventsSinceReturnsWholeTeventLogWhenFetchingALargeNumberOfTevents_EnsureBatchingDoesNotBreakThings() => _container.ScopeFactory.ExecuteInIsolatedScope(scope =>
   {
      const int batchSize = 100;
      const int multiBatchTeventCount = batchSize + 10;
      var (taggregate, published) = CreateTaggregateWithPublishedTevents(multiBatchTeventCount);

      TransactionScopeBX.Execute(() => Save(published, scope.TeventStore()));

      scope.TeventStore().ListAllTeventsForTestingPurposesAbsolutelyNotUsableForARealTeventStoreOfAnySize(batchSize: batchSize)
                 .SelectTevents()
                 .ToList()
                 .Must()
                 .DeepEqual([.. taggregate.History]);
   });

   [PCT]
   public void GetListOfTaggregateIds() => _container.ScopeFactory.ExecuteInIsolatedScope(scope =>
   {
      var taggregates = 1.Through(10).Select(_ => CreateTaggregateWithPublishedTevents(10)).ToList();

      TransactionScopeBX.Execute(() => taggregates.ForEach(it => Save(it.Published, scope.TeventStore())));

      var allTaggregateIds = scope.TeventStore().StreamTaggregateIdsInCreationOrder()
                                        .ToList();
      allTaggregateIds.Must().DeepEqual([.. taggregates.Select(it => it.Taggregate.Id)]);
   });

   //todo: This does not check that only taggregates of the correct type are returned, since the store holds only the tevents of TestTaggregates.
   [PCT]
   public void GetListOfTaggregateIdsUsingTeventType() => _container.ScopeFactory.ExecuteInIsolatedScope(scope =>
   {
      var taggregates = 1.Through(10).Select(_ => CreateTaggregateWithPublishedTevents(10)).ToList();

      TransactionScopeBX.Execute(() => taggregates.ForEach(it => Save(it.Published, scope.TeventStore())));
      var allTaggregateIds = scope.TeventStore().StreamTaggregateIdsInCreationOrder<ITestTaggregateTevent>()
                                        .ToList();

      allTaggregateIds.Must().DeepEqual([.. taggregates.Select(it => it.Taggregate.Id)]);
   });

   [PCT]
   public void Does_not_call_db_in_constructor() => _container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.TaggregateStoreUpdater());

   [PCT]
   public void ShouldNotCacheTeventsSavedDuringFailedTransactionEvenIfReadDuringSameTransaction() => _container.ScopeFactory.ExecuteInIsolatedScope(scope =>
   {
      var teventStore = scope.TeventStore();

      var user = new User(_container.RootResolver.Resolve<TaggregateDependencies>());
      var published = new PublishedTeventRecorder(user);
      user.Register("email@email.se", "password", EntityId.New());

      using(new TransactionScope())
      {
         Save(published.All, teventStore);
         teventStore.GetTaggregateHistory(user.Id);
         teventStore.GetTaggregateHistory(user.Id).Must().NotBeEmpty();
      }

      teventStore.GetTaggregateHistory(user.Id).Must().BeEmpty();
   });

   [PCT]
   public void ShouldCacheTeventsBetweenInstancesTransaction()
   {
      using var container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings());

      var user = new User(container.RootResolver.Resolve<TaggregateDependencies>());
      var published = new PublishedTeventRecorder(user);
      {
         using var scope = container.ScopeFactory.BeginScope();
         var teventStore = scope.Resolver.TeventStore();

         user.Register("email@email.se", "password", EntityId.New());

         TransactionScopeBX.Execute(() =>
         {
            Save(published.All, teventStore);
            teventStore.GetTaggregateHistory(user.Id);
            teventStore.GetTaggregateHistory(user.Id).Must().NotBeEmpty();
         });
      }

      var firstRead = container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.TeventStore().GetTaggregateHistory(user.Id).Single());

      var secondRead = container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.TeventStore().GetTaggregateHistory(user.Id).Single());

      firstRead.Must().ReferenceEqual(secondRead);
   }
}
