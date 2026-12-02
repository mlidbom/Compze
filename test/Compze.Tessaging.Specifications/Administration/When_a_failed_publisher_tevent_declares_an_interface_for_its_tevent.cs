using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.Specifications.TessageBus;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Internals.Testing;
using Compze.Underscore;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration;

public class When_a_failed_publisher_tevent_declares_an_interface_for_its_tevent : UniversalTestBase
{
   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                 ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                                                                 .Build();
   TestingEndpointHost? _host;

   [PCT] public async Task the_typed_tevent_page_and_lookup_all_return_the_concrete_inner_tevent()
   {
      var (administration, tevent) = await PublishAndAwaitTheFailureAsync();
      var page = await administration.GetAsync(EndpointAdministration.FailedTessagesOf<TeventWhoseHandlersAllGiveUpTheirPlace>());
      page.FailedTessages.Single().Tessage.Number.Must().Be(42);
      var byId = await administration.GetAsync(EndpointAdministration.FailedTessageWithId<TeventWhoseHandlersAllGiveUpTheirPlace>(tevent.Id));
      ((Option<FailedTessage<TeventWhoseHandlersAllGiveUpTheirPlace>>.Some)byId).Value.Tessage.Number.Must().Be(42);
   }

   [PCT] public async Task reopening_without_the_inner_type_mapping_preserves_untyped_reads_and_replay()
   {
      var (_, tevent) = await PublishAndAwaitTheFailureAsync();
      await DisposeHostWithTheFailedHandlerAsync();
      await using var reopened = CurrentTestsEndpointHost.Create(_rootContainer);
      var observed = new TaskCompletionSource<ITessageMarkedFailed>(TaskCreationOptions.RunContinuationsAsynchronously);
      var receiver = reopened.RegisterEndpoint(new ReceiverWithoutApplicationTypes(observed));
      await reopened.StartAsync();
      var mark = await observed.Task.WaitAsync(TimeSpan.FromSeconds(30));
      mark.TessageId.Must().Be(tevent.Id);
      mark.Must().Satisfy(it => it is not ITessageMarkedFailed<IExactlyOnceTevent>);

      var administration = receiver.ServiceLocator.Resolve<ITessagingAdministration>().ThisEndpoint;
      (await administration.GetAsync(EndpointAdministration.FailedTessages)).FailedTessages.Single().Id.Must().Be(tevent.Id);
      var untyped = await administration.GetAsync(EndpointAdministration.FailedTessageWithId(tevent.Id));
      ((Option<FailedTessage>.Some)untyped).Value.Retry.Must().NotBeNull();
      (await administration.GetAsync(EndpointAdministration.FailedTessagesOf<TeventWhoseHandlersAllGiveUpTheirPlace>())).FailedTessages.Must().BeEmpty();
      var typed = await administration.GetAsync(EndpointAdministration.FailedTessageWithId<TeventWhoseHandlersAllGiveUpTheirPlace>(tevent.Id));
      typed.Must().BeExactType<Option<FailedTessage<TeventWhoseHandlersAllGiveUpTheirPlace>>.None>();
   }

   async Task<(IAdministrationNavigator Administration, TeventWhoseHandlersAllGiveUpTheirPlace Tevent)> PublishAndAwaitTheFailureAsync()
   {
      _host = CurrentTestsEndpointHost.Create(_rootContainer);
      var observed = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
      var publisher = _host.RegisterEndpoint(new Publisher());
      var receiver = _host.RegisterEndpoint(new Receiver(observed));
      var tevent = new TeventWhoseHandlersAllGiveUpTheirPlace(42);
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveMetEachOtherAsync();
      await publisher.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new PublisherTevent<IExactlyOnceTevent>(tevent));
      (await observed.Task.WaitAsync(TimeSpan.FromSeconds(30))).Must().Be(42);

      var administration = receiver.ServiceLocator.Resolve<ITessagingAdministration>().ThisEndpoint;
      return (administration, tevent);
   }

   protected override async Task DisposeAsyncInternal()
   {
      try
      {
         if(_host != null) await DisposeHostWithTheFailedHandlerAsync();
      }
      finally
      {
         await _rootContainer.DisposeAsync();
      }
   }

   async Task DisposeHostWithTheFailedHandlerAsync()
   {
      var host = _host!;
      _host = null;
      var failure = (await InvokingAsync(() => host.DisposeAsync().AsTask()).Must().ThrowAsync<AggregateException>()).Which;
      failure.Flatten().InnerExceptions.Select(it => it.GetType()).Must().SequenceEqual([typeof(IntentionalHandlerFailureException)]);
   }

   sealed class Publisher : ExactlyOnceEndpointDeclaration<Publisher>, IEndpointIdentity
   {
      public static string Name => "Publishing";
      public static EndpointId Id { get; } = new(Guid.Parse("7d0cd388-7752-4c75-a7ed-ab00fb884d6d"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   sealed class Receiver(TaskCompletionSource<int> observed) : ExactlyOnceEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      readonly TaskCompletionSource<int> _observed = observed;
      public static string Name => "Receiving";
      public static EndpointId Id { get; } = new(Guid.Parse("56bbab2c-08df-4354-a6c2-d0b4f163fb22"));
      protected override RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.Zero);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IExactlyOnceTevent _, IUnitOfWorkResolver _) => throw new IntentionalHandlerFailureException(42, 1));
      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) => observe
         .ForTevent((ITessageMarkedFailed<TeventWhoseHandlersAllGiveUpTheirPlace> marked, IScopeResolver _) =>
         {
            _observed.TrySetResult(marked.Tessage.Number);
            return Task.CompletedTask;
         });
   }

   sealed class ReceiverWithoutApplicationTypes(TaskCompletionSource<ITessageMarkedFailed> observed)
      : ExactlyOnceEndpointDeclaration<ReceiverWithoutApplicationTypes>, IEndpointIdentity
   {
      readonly TaskCompletionSource<ITessageMarkedFailed> _observed = observed;
      public static string Name => Receiver.Name;
      public static EndpointId Id => Receiver.Id;

      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) => observe
         .ForTevent((ITessageMarkedFailed marked, IScopeResolver _) =>
         {
            _observed.TrySetResult(marked);
            return Task.CompletedTask;
         });
   }
}
