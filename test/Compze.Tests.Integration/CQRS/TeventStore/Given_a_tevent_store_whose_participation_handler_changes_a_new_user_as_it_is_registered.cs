using Compze.Abstractions;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Teventive.TaggregateStores;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TeventStore;

///<summary>A participation handler that gets a new user as it is registered, and changes it: the store holds the user by its id<br/>
/// before it dispatches its first tevent, so the handler gets the very instance being registered, and the change it makes is stored<br/>
/// and published after the user's first tevent, in the order published.</summary>
public class Given_a_tevent_store_whose_participation_handler_changes_a_new_user_as_it_is_registered : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container;
   readonly EntityId _userId = EntityId.New();
   readonly List<string> _handlerDeliveries = [];
   readonly User _userRegistered;
   User? _userResolvedByHandler;

   public Given_a_tevent_store_whose_participation_handler_changes_a_new_user_as_it_is_registered()
   {
      _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings(),
                                                             composeEngine: engine => engine.RegisterTessageBusHandlers(handle => handle.BestEffortTevents
                                                                .ForTevent((IUserTevent.Registered it, ITaggregateStoreUpdater taggregates) =>
                                                                 {
                                                                    _userResolvedByHandler = taggregates.GetForUpdate<User>(it.TaggregateId);
                                                                    _userResolvedByHandler.ChangeEmail("changed@example.com");
                                                                 })
                                                                .ForTevent((IUserTevent it) => _handlerDeliveries.Add(it.GetType().Name))),
                                                             declareTeventStoreTaggregates: store => store.Taggregate(dependencies => new User(dependencies)));

      _userRegistered = _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => User.Register(unitOfWork.TaggregateStoreUpdater(), "registered@example.com", "password", _userId));
   }

   protected override async Task DisposeAsyncInternal() => await _container.StopEngineAndDisposeAsync();

   [PCT] public void the_handler_got_the_very_user_being_registered() => _userResolvedByHandler.Must().ReferenceEqual(_userRegistered);

   [PCT] public void the_handlers_received_its_tevents_once_each_in_the_order_published() =>
      _handlerDeliveries.Must().SequenceEqual([nameof(UserRegistered), nameof(UserChangedEmail)]);

   [PCT] public void the_user_loaded_afterwards_has_the_email_the_handler_gave_it() =>
      _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater().GetForUpdate<User>(_userId).Email).Must().Be("changed@example.com");
}
