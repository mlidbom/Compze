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
using Compze.Tests.Integration.InProcess;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>A generic host given the container through the service provider factory of Compze.DependencyInjection.Microsoft.Extensions.Hosting<br/>
/// or Compze.DependencyInjection.Autofac.Extensions.Hosting disposes the container as the host is disposed, and the container stops the<br/>
/// engine first (<see cref="ILocalTessagingEngine"/>), as when it is disposed itself.</summary>
public class Given_a_generic_host_whose_container_composes_a_LocalTessagingEngine : UniversalTestBase
{
   public class after_the_host_has_run_and_is_disposed_without_stopping_the_engine_while_an_async_observer_still_has_published_tevents_to_observe : Given_a_generic_host_whose_container_composes_a_LocalTessagingEngine
   {
      readonly ConcurrentQueue<int> _observedSequenceNumbers = [];
      readonly IHost _host;
      IReadOnlyList<int> _observedWhenTheDisposalCompleted = [];

      public after_the_host_has_run_and_is_disposed_without_stopping_the_engine_while_an_async_observer_still_has_published_tevents_to_observe()
      {
         var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
         builder.Registrar.LocalTessagingEngine(engine => engine.ObserveTevents(observe => observe.ForTevent(async (IMyNumberTevent.Published tevent) =>
         {
            await Task.Delay(TimeSpan.FromMilliseconds(50));
            _observedSequenceNumbers.Enqueue(tevent.SequenceNumber);
         })));
         var hostBuilder = new HostBuilder();
         UseTheContainerAsTheServiceProviderOf(hostBuilder, builder);
         _host = hostBuilder.Build();
      }

      protected override async Task InitializeAsyncInternal()
      {
         await _host.StartAsync();
         var scopeFactory = _host.Services.GetRequiredService<IScopeFactory>();
         for(var sequenceNumber = 1; sequenceNumber <= 5; sequenceNumber++)
         {
            var publishedTevent = new MyNumberedTevent(sequenceNumber);
            scopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(publishedTevent));
         }

         await _host.StopAsync();
         await ((IAsyncDisposable)_host).DisposeAsync();
         _observedWhenTheDisposalCompleted = [.._observedSequenceNumbers];
      }

      [PCT] public void every_tevent_published_before_the_disposal_has_been_observed_when_the_disposal_completes() =>
         _observedWhenTheDisposalCompleted.Must().SequenceEqual([1, 2, 3, 4, 5]);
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
