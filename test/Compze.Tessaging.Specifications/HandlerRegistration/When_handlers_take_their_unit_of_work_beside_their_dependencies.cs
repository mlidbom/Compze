using System.Collections.Concurrent;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.TessageBus;
using Compze.Tessaging.Specifications.Typermedia;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.HandlerRegistration;

///<summary>A handler that runs in a unit of work can take its <see cref="IUnitOfWorkResolver"/> beside the components it depends on, at any<br/>
/// position among them, and receives the unit of work it runs in.</summary>
public class When_handlers_take_their_unit_of_work_beside_their_dependencies : UniversalTestBase
{
   readonly ConcurrentQueue<(Type Tessage, bool IsHandlersOwn)> _receivedUnitsOfWork = new();
   readonly ConcurrentQueue<Type> _committed = new();

   [PCT] public async Task each_handler_receives_the_unit_of_work_it_runs_in()
   {
      await using(var host = MatrixEndpointHost.Create())
      {
         var endpoint = host.RegisterEndpoint(new HandlerEndpoint(this));
         await host.StartAsync();

         var navigator = endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
         await navigator.PostAsync(RecordNumberTommand.Create(1));
         await navigator.PostAsync(LoopbackTommand.Create(1));
         await navigator.PostAsync(RecordNumberVoidTommand.Create(1));
         await navigator.PostAsync(new ThrowingLoopbackTommand());

         var publisher = endpoint.ServiceLocator.Resolve<IIndependentTeventPublisher>();
         await publisher.PublishAsync(new CancellationWaitingTevent());
         await publisher.PublishAsync(new TeventWithOrderedHandler());

         var sender = endpoint.ServiceLocator.Resolve<IIndependentTommandSender>();
         await sender.SendAsync(new UnhandledTommand());
         await sender.SendAsync(new OrderedStep());
      }

      Type[] handled =
      [
         typeof(RecordNumberTommand), typeof(LoopbackTommand), typeof(RecordNumberVoidTommand), typeof(ThrowingLoopbackTommand),
         typeof(CancellationWaitingTevent), typeof(TeventWithOrderedHandler), typeof(UnhandledTommand), typeof(OrderedStep)
      ];
      _receivedUnitsOfWork.Must().ContainExactlyInAnyOrder(handled.Select(it => (it, true)));
      _committed.Must().ContainExactlyInAnyOrder(handled);
   }

   NumberResource Record(object tessage, Component component, IUnitOfWorkResolver unitOfWork)
   {
      component.Must().NotBeNull();
      _receivedUnitsOfWork.Enqueue((tessage.GetType(), unitOfWork.Id.ToString() == Transaction.Current?.TransactionInformation.LocalIdentifier));
      unitOfWork.OnCommittedSuccessfully(() => _committed.Enqueue(tessage.GetType()));
      return new NumberResource { Value = 1 };
   }

   sealed class HandlerEndpoint(When_handlers_take_their_unit_of_work_beside_their_dependencies specification) : ExactlyOnceEndpointDeclaration<HandlerEndpoint>, IEndpointIdentity
   {
      readonly When_handlers_take_their_unit_of_work_beside_their_dependencies _specification = specification;

      public static string Name => "HandlersTakingUnitOfWork";
      public static EndpointId Id { get; } = new(Guid.Parse("c2f1a6d8-7b34-4e19-9a05-6d8e13f7b4c2"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
        .RequireTessagingSpecificationTypeMappings()
        .Register(Scoped.For<Component>().CreatedBy(() => new Component()));

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
        .ForTommand((RecordNumberTommand tommand, Component component, IUnitOfWorkResolver unitOfWork) => _specification.Record(tommand, component, unitOfWork))
        .ForTommand((LoopbackTommand tommand, IUnitOfWorkResolver unitOfWork, Component component) => Task.FromResult(_specification.Record(tommand, component, unitOfWork)))
        .ForTommand((RecordNumberVoidTommand tommand, Component component, IUnitOfWorkResolver unitOfWork) => { _specification.Record(tommand, component, unitOfWork); })
        .ForTommand((ThrowingLoopbackTommand tommand, IUnitOfWorkResolver unitOfWork, Component component) => RecordAsync(tommand, component, unitOfWork));

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
        .ForTevent((ICancellationTevent.WithCancellationWaitingHandler tevent, Component component, IUnitOfWorkResolver unitOfWork) => RecordAsync(tevent, component, unitOfWork));

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
        .ForTevent((IHandlingOrderTevent.WithOrderedHandler tevent, Component component, IUnitOfWorkResolver unitOfWork) => RecordAsync(tevent, component, unitOfWork));

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
        .ForTommand((UnhandledTommand tommand, Component component, IUnitOfWorkResolver unitOfWork) => RecordAsync(tommand, component, unitOfWork));

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
        .ForTommand((OrderedStep tommand, Component component, IUnitOfWorkResolver unitOfWork) => RecordAsync(tommand, component, unitOfWork));

      Task RecordAsync(object tessage, Component component, IUnitOfWorkResolver unitOfWork)
      {
         _specification.Record(tessage, component, unitOfWork);
         return Task.CompletedTask;
      }
   }

   sealed class Component;
}
