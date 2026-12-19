using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Autofac;
using Compze.DependencyInjection.Autofac.Extensions.Hosting;
using Compze.DependencyInjection.Microsoft;
using Compze.DependencyInjection.Microsoft.Extensions.Hosting;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Engine;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.Tests.Integration.InProcess;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>A generic host given the container through the service provider factory of Compze.DependencyInjection.Microsoft.Extensions.Hosting<br/>
/// or Compze.DependencyInjection.Autofac.Extensions.Hosting disposes the container as the host is disposed. The application stops the<br/>
/// engine as the host stops, in a hosted service of its own: the host stops its hosted services before it disposes the container.</summary>
public class Given_a_generic_host_whose_container_composes_a_LocalTessagingEngine : UniversalTestBase
{
   readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
   readonly IHost _host;

   Given_a_generic_host_whose_container_composes_a_LocalTessagingEngine(Action<IServiceCollection> configureServices)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.LocalTessagingEngine(engine => engine.ObserveTevents(observe => observe.ForTevent(async (IMyNumberTevent.Published tevent) =>
      {
         await Task.Delay(TimeSpan.FromMilliseconds(50));
         _observedSequenceNumbers.Enqueue(tevent.SequenceNumber);
      })));
      var hostBuilder = new HostBuilder().ConfigureServices(configureServices);
      UseTheContainerAsTheServiceProviderOf(hostBuilder, builder);
      _host = hostBuilder.Build();
   }

   async Task RunThenPublishAsync()
   {
      await _host.StartAsync();
      var scopeFactory = _host.Services.GetRequiredService<IScopeFactory>();
      for(var sequenceNumber = 1; sequenceNumber <= 5; sequenceNumber++)
      {
         var publishedTevent = new MyNumberedTevent(sequenceNumber);
         scopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(publishedTevent));
      }
   }

   async Task StopAndDisposeTheHostAsync()
   {
      await _host.StopAsync();
      await ((IAsyncDisposable)_host).DisposeAsync();
   }

   public class whose_application_stops_the_engine_in_a_hosted_service_after_it_has_run_while_an_async_observer_still_has_published_tevents_to_observe : Given_a_generic_host_whose_container_composes_a_LocalTessagingEngine
   {
      IReadOnlyList<int> _observedWhenTheDisposalCompleted = [];

      public whose_application_stops_the_engine_in_a_hosted_service_after_it_has_run_while_an_async_observer_still_has_published_tevents_to_observe()
         : base(services => services.AddHostedService(provider => new StopsTheEngineAsTheHostStops(provider.GetRequiredService<ILocalTessagingEngine>()))) {}

      protected override async Task InitializeAsyncInternal()
      {
         await RunThenPublishAsync();
         await StopAndDisposeTheHostAsync();
         _observedWhenTheDisposalCompleted = [.._observedSequenceNumbers];
      }

      [PCT] public void every_tevent_published_before_the_host_stopped_has_been_observed_when_the_disposal_completes() =>
         _observedWhenTheDisposalCompleted.Must().SequenceEqual([1, 2, 3, 4, 5]);

      sealed class StopsTheEngineAsTheHostStops(ILocalTessagingEngine engine) : IHostedService
      {
         readonly ILocalTessagingEngine _engine = engine;
         public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
         public Task StopAsync(CancellationToken cancellationToken) => _engine.StopAsync(cancellationToken);
      }
   }

   public class whose_application_does_not_stop_the_engine_after_it_has_run : Given_a_generic_host_whose_container_composes_a_LocalTessagingEngine
   {
      Exception _failureOfTheDisposal = null!;

      public whose_application_does_not_stop_the_engine_after_it_has_run() : base(_ => {}) {}

      protected override async Task InitializeAsyncInternal()
      {
         await RunThenPublishAsync();
         _failureOfTheDisposal = (await InvokingAsync(StopAndDisposeTheHostAsync).Must().ThrowAsync<Exception>()).Which;
      }

      [PCT] public void disposing_the_host_throws_saying_to_stop_the_engine_first() =>
         _failureOfTheDisposal.ToString().Must().Contain($"Stop it first, with {nameof(ILocalTessagingEngine)}.{nameof(ILocalTessagingEngine.StopAsync)}");
   }

   static void UseTheContainerAsTheServiceProviderOf(IHostBuilder hostBuilder, IContainerBuilder builder)
   {
      switch(builder)
      {
         case MicrosoftContainerBuilder microsoftBuilder:
            hostBuilder.UseServiceProviderFactory(new MicrosoftServiceProviderFactory(microsoftBuilder));
            break;
         case AutofacContainerBuilder autofacBuilder:
            hostBuilder.UseServiceProviderFactory(new CompzeAutofacServiceProviderFactory(autofacBuilder));
            break;
         default:
            throw new ArgumentOutOfRangeException(nameof(builder), builder.GetType().FullName, "A container builder of no adapter that this specification knows.");
      }
   }
}
