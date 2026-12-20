using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.TessageBus;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TestingHost;

///<summary>
/// A <see cref="TestingEndpointHost"/> whose subscriber cannot deserialize the best-effort tevent its publisher publishes, which
/// is a fatal failure of the subscriber's own: it stops on it. A specification that means an endpoint to stop on a fatal failure
/// awaits the stop with <see cref="TestingEndpointHost.AwaitFatalStopOfAsync"/>, and disposing the host then doesn't throw it. A
/// fatal stop no specification awaited, disposing the host throws, so that a test fails when an endpoint stops in a way it didn't
/// expect.
///</summary>
public class Given_a_testing_host_whose_subscriber_cannot_deserialize_the_tevent_its_publisher_publishes : UniversalTestBase
{
   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly BestEffortEndpoint _publisher;
   readonly BestEffortEndpoint _subscriber;
   bool _hostIsDisposed;
   string? _whatDisposingTheHostThrew;

   public Given_a_testing_host_whose_subscriber_cannot_deserialize_the_tevent_its_publisher_publishes()
   {
      _publisher = _host.RegisterEndpoint(new Publisher());
      _subscriber = _host.RegisterEndpoint(new Subscriber());
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(!_hostIsDisposed) await _host.DisposeAsync();
   }

   protected TestingEndpointHost Host => _host;
   protected BestEffortEndpoint ThePublisher => _publisher;
   protected BestEffortEndpoint TheSubscriber => _subscriber;
   ///<summary>The whole text of what disposing the host threw, inner exceptions included: null when it threw nothing.</summary>
   protected string? WhatDisposingTheHostThrew => _whatDisposingTheHostThrew;

   protected async Task DisposeTheHostAsync()
   {
      _hostIsDisposed = true;
      try
      {
         await _host.DisposeAsync();
      }
      catch(AggregateException exception)
      {
         _whatDisposingTheHostThrew = exception.ToString();
      }
   }

   public class when_the_specification_awaits_the_fatal_stop_of_the_subscriber_with_no_tevent_published : Given_a_testing_host_whose_subscriber_cannot_deserialize_the_tevent_its_publisher_publishes
   {
      TimeoutException _whatAwaitingThrew = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _whatAwaitingThrew = (await InvokingAsync(() => Host.AwaitFatalStopOfAsync(TheSubscriber, TimeSpan.FromSeconds(1))).Must().ThrowAsync<TimeoutException>()).Which;
         await DisposeTheHostAsync();
      }

      [PCT] public void awaiting_it_throws_a_TimeoutException_naming_the_subscriber() => _whatAwaitingThrew.Message.Must().Contain(Subscriber.Name);
      [PCT] public void disposing_the_host_throws_nothing() => WhatDisposingTheHostThrew.Must().BeNull();
   }

   public class after_the_publisher_published_the_tevent : Given_a_testing_host_whose_subscriber_cannot_deserialize_the_tevent_its_publisher_publishes
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         ThePublisher.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(work =>
            work.Resolve<IUnitOfWorkTeventPublisher>().Publish(new TeventWhoseSetterFails()));
      }

      public class when_the_specification_awaits_the_fatal_stop_of_the_subscriber : after_the_publisher_published_the_tevent
      {
         AggregateException _fatalStop = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _fatalStop = await Host.AwaitFatalStopOfAsync(TheSubscriber);
            await DisposeTheHostAsync();
         }

         [PCT] public void what_it_returns_holds_the_deserialization_failure() => _fatalStop.ToString().Must().Contain(TeventWhoseSetterFails.Failure);
         [PCT] public void disposing_the_host_throws_nothing() => WhatDisposingTheHostThrew.Must().BeNull();
      }

      public class when_the_specification_awaits_no_fatal_stop : after_the_publisher_published_the_tevent
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await TheSubscriber.Stopped.AwaitCompletionWithinAsync(TimeSpan.FromSeconds(30));
            await DisposeTheHostAsync();
         }

         [PCT] public void disposing_the_host_throws_the_failure_the_subscriber_stopped_on() =>
            WhatDisposingTheHostThrew.Must().Satisfy(it => it != null && it.Contains(TeventWhoseSetterFails.Failure, StringComparison.Ordinal));
      }

      public class when_the_specification_awaits_the_fatal_stop_of_the_publisher_which_the_host_stopped : after_the_publisher_published_the_tevent
      {
         InvalidOperationException _whatAwaitingThrew = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await Host.AwaitFatalStopOfAsync(TheSubscriber);
            _whatAwaitingThrew = (await InvokingAsync(() => Host.AwaitFatalStopOfAsync(ThePublisher)).Must().ThrowAsync<InvalidOperationException>()).Which;
            await DisposeTheHostAsync();
         }

         [PCT] public void awaiting_it_throws_saying_the_publisher_did_not_stop_on_a_fatal_failure_of_its_own() =>
            _whatAwaitingThrew.Message.Must().Contain(Publisher.Name).Contain("not on a fatal failure of its own");
      }
   }

   class Publisher : BestEffortEndpointDeclaration<Publisher>, IEndpointIdentity
   {
      public static string Name => "Publisher";
      public static EndpointId Id { get; } = new(Guid.Parse("3f6c1d84-9b2e-4a57-8e05-c7d14a92b6f1"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   class Subscriber : BestEffortEndpointDeclaration<Subscriber>, IEndpointIdentity
   {
      public static string Name => "Subscriber";
      public static EndpointId Id { get; } = new(Guid.Parse("a85e2f19-6d43-4c0b-b7a2-e94f38d5c106"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) =>
         handle.ForTevent((IRemotableTevent _, IUnitOfWorkResolver _) => {});
   }
}
