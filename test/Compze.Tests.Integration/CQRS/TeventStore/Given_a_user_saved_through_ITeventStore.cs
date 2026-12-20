using Compze.Tests.Infrastructure.Teventive;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Tests.Common;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TeventStore;

///<summary>A user registered and saved through <see cref="ITeventStore"/> itself, not through a taggregate store, whose instance the<br/>
/// specification keeps between transactions, as a caller of <see cref="ITeventStore"/> may.</summary>
public class Given_a_user_saved_through_ITeventStore : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings());
   readonly User _user;
   readonly PublishedTeventRecorder _published;

   protected Given_a_user_saved_through_ITeventStore()
   {
      _user = new User(_container.RootResolver.Resolve<TaggregateDependencies>());
      _published = new PublishedTeventRecorder(_user);
      _user.Register("registered@example.com", "password", EntityId.New());
      SaveTheUsersNewTeventsThroughITeventStore();
   }

   protected override async Task DisposeAsyncInternal() => await _container.StopTheEngineAndDisposeAsync();

   ///<summary>Saves the tevents the user has published since the last save, in a transaction that doesn't read the user.</summary>
   void SaveTheUsersNewTeventsThroughITeventStore() =>
      _container.ExecuteUnitOfWork(unitOfWork => unitOfWork.TeventStore().SaveSingleTaggregateTevents([.. _published.TakeNewTevents().Cast<ITaggregateTevent<ITaggregateTeventWithIdentity>>()]));

   int EmailChangesInTheUsersHistory => _container.RootResolver.Resolve<ITeventStoreReader>().GetHistory(_user.Id).Count(it => it.Tevent is IUserTevent.ChangedEmail);

   public class whose_email_it_changes_and_the_tevent_cache_is_cleared_and_the_change_is_saved_through_ITeventStore_in_a_transaction_that_hasnt_read_the_user : Given_a_user_saved_through_ITeventStore
   {
      public whose_email_it_changes_and_the_tevent_cache_is_cleared_and_the_change_is_saved_through_ITeventStore_in_a_transaction_that_hasnt_read_the_user()
      {
         _user.ChangeEmail("changed@example.com");
         _container.RootResolver.Resolve<ITeventCache>().Clear();
         SaveTheUsersNewTeventsThroughITeventStore();
      }

      [PCT] public void the_users_history_has_the_email_change() => EmailChangesInTheUsersHistory.Must().Be(1);
   }
}
