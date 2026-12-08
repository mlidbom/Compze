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

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>A generic host given the container through the service provider factory of Compze.DependencyInjection.Microsoft.Extensions.Hosting<br/>
/// or Compze.DependencyInjection.Autofac.Extensions.Hosting disposes the service provider that the factory created, itself. That<br/>
/// bypasses the container's disposal, and with it the stop of the engine that the container runs first<br/>
/// (<see cref="ILocalTessagingEngine"/>), so what the observers had yet to observe is dropped: never silently.</summary>
public class Given_a_generic_host_whose_container_composes_a_LocalTessagingEngine : UniversalTestBase
{
   public class when_the_host_disposes_its_service_provider_without_stopping_the_engine_while_an_async_observer_still_has_published_tevents_to_observe : Given_a_generic_host_whose_container_composes_a_LocalTessagingEngine
   {
      readonly IServiceProvider _hostsServiceProvider;
      InvalidOperationException? _failureOfTheDisposal;

      public when_the_host_disposes_its_service_provider_without_stopping_the_engine_while_an_async_observer_still_has_published_tevents_to_observe()
      {
         var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
         //Each observation takes a second, so the disposal finds at least four of the five still queued.
         builder.Registrar.LocalTessagingEngine(engine => engine.ObserveTevents(observe => observe.ForTevent(async (IMyNumberedTevent _) => await Task.Delay(TimeSpan.FromSeconds(1)))));
         _hostsServiceProvider = TheServiceProviderAHostGetsFromTheFactoryOf(builder);

         var scopeFactory = _hostsServiceProvider.GetRequiredService<IScopeFactory>();
         for(var sequenceNumber = 1; sequenceNumber <= 5; sequenceNumber++)
         {
            var publishedTevent = new MyNumberedTevent(sequenceNumber);
            scopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(publishedTevent));
         }
      }

      protected override async Task InitializeAsyncInternal()
      {
         try
         {
            await ((IAsyncDisposable)_hostsServiceProvider).DisposeAsync();
         }
         catch(InvalidOperationException failure)
         {
            _failureOfTheDisposal = failure;
         }
      }

      [PCT] public void the_disposal_throws_saying_that_tevent_observations_the_observer_had_yet_to_make_were_dropped() =>
         _failureOfTheDisposal.Must().NotBeNull().Actual.Message.Must().Contain("tevent observations its observers had yet to make were dropped");
   }

   ///<summary>What a generic host does with the factory: it hands the factory the host's services, and gets the service provider it uses.</summary>
   static IServiceProvider TheServiceProviderAHostGetsFromTheFactoryOf(IContainerBuilder builder)
   {
      switch(builder)
      {
         case MicrosoftContainerBuilder microsoftBuilder:
            var microsoftFactory = new MicrosoftServiceProviderFactory(microsoftBuilder);
            return microsoftFactory.CreateServiceProvider(microsoftFactory.CreateBuilder(new ServiceCollection()));
         case AutofacContainerBuilder autofacBuilder:
            var autofacFactory = new CompzeAutofacServiceProviderFactory(autofacBuilder);
            return autofacFactory.CreateServiceProvider(autofacFactory.CreateBuilder(new ServiceCollection()));
         default:
            throw new ArgumentOutOfRangeException(nameof(builder), builder.GetType().FullName, "A container builder of no adapter that this specification knows.");
      }
   }
}
