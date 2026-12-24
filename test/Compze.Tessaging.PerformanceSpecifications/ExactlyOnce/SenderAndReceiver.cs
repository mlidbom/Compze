using Compze.Internals.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.SystemBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

namespace Compze.Tessaging.PerformanceSpecifications.ExactlyOnce;

///<summary>Two exactly-once endpoints in a host of their own, with databases of their own: a Sender, with no handlers, and a<br/>
/// Receiver, which handles the <see cref="ThroughputTommand"/>s and <see cref="IThroughputTevent.Published"/>s the Sender<br/>
/// transmits, and does nothing else. Several of them at once share nothing but the machine and the database server. Their<br/>
/// databases commit as production's do when the test's timings are asserted: <see cref="PerformanceTestDatabases.CommitDurability"/>.</summary>
class SenderAndReceiver : IAsyncDisposable
{
   readonly TestingEndpointHost _host;
   readonly IIndependentTeventPublisher _teventPublisher;
   readonly IIndependentTommandSender _tommandSender;
   readonly IScopeFactory _senderScopeFactory;

   ///<summary>Passed through once by each tessage the Receiver handles.</summary>
   readonly IThreadGate _handled = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "Handled by the Receiver");

   ///<param name="receiverHandlingOrder">The <see cref="HandlingOrder"/> the Receiver's handlers are registered with.</param>
   internal SenderAndReceiver(HandlingOrder receiverHandlingOrder)
   {
      _host = MatrixEndpointHost.Create(durability: PerformanceTestDatabases.CommitDurability);
      var sender = _host.RegisterEndpoint(new SenderDeclaration());
      _host.RegisterEndpoint(new ReceiverDeclaration(_handled, receiverHandlingOrder));
      _teventPublisher = sender.ServiceLocator.Resolve<IIndependentTeventPublisher>();
      _tommandSender = sender.ServiceLocator.Resolve<IIndependentTommandSender>();
      _senderScopeFactory = sender.ServiceLocator.Resolve<IScopeFactory>();
   }

   ///<summary>Starts the Sender and the Receiver, and completes after mutual discovery so the Receiver is known<br/>
   /// when the Sender transmits its first tessage.</summary>
   internal async Task StartAsync()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   ///<summary>Has the Sender transmit <paramref name="tessages"/> of <paramref name="kind"/>, each in a unit of work of its own,<br/>
   /// <paramref name="concurrentUnitsOfWork"/> at a time, and completes once the Receiver has handled them all.</summary>
   internal async Task TransmitAndAwaitHandlingAsync(TessageKind kind, int tessages, int concurrentUnitsOfWork)
   {
      Contract.Argument.Assert(tessages % concurrentUnitsOfWork == 0, $"{tessages} tessages don't divide evenly among {concurrentUnitsOfWork} units of work at once");
      var handledBefore = _handled.Passed;
      await Task.WhenAll(1.Through(concurrentUnitsOfWork).Select(_ => TransmitSequentiallyAsync(tessages / concurrentUnitsOfWork)));
      await _handled.AwaitPassedThroughCountEqualToAsync(handledBefore + tessages);

      async Task TransmitSequentiallyAsync(int count)
      {
         for(var index = 0; index < count; index++) await TransmitAsync(kind);
      }
   }

   ///<summary>Has the Sender publish <paramref name="tevents"/> in one unit of work: a backlog, all waiting for the delivery stream at<br/>
   /// once, as they wait when a receiver comes back. Returns once the unit of work has committed, with the Receiver's handling of<br/>
   /// them all, which completes once it has handled the last.</summary>
   internal Task PublishBacklogInSingleUnitOfWork(int tevents)
   {
      var handledBefore = _handled.Passed;
      _senderScopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var publisher = unitOfWork.Resolve<IUnitOfWorkTeventPublisher>();
         for(var index = 0; index < tevents; index++) publisher.Publish(new ThroughputTevent());
      });
      return _handled.AwaitPassedThroughCountEqualToAsync(handledBefore + tevents);
   }

   async Task TransmitAsync(TessageKind kind)
   {
      switch(kind)
      {
         case TessageKind.Tevent:
            await _teventPublisher.PublishAsync(new ThroughputTevent());
            break;
         case TessageKind.Tommand:
            await _tommandSender.SendAsync(new ThroughputTommand());
            break;
         default:
            throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
      }
   }

   public async ValueTask DisposeAsync() => await _host.DisposeAsync();

   ///<summary>Which kind of exactly-once tessage a Sender transmits.</summary>
   internal enum TessageKind
   {
      ///<summary>A <see cref="ThroughputTevent"/>, published.</summary>
      Tevent,

      ///<summary>A <see cref="ThroughputTommand"/>, sent.</summary>
      Tommand
   }

   class SenderDeclaration : ExactlyOnceEndpointDeclaration<SenderDeclaration>, IEndpointIdentity
   {
      public static string Name => "Sender";
      public static EndpointId Id => new(Guid.Parse("838E198E-0A60-44AE-ACCD-70F4C05D71D3"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequirePerformanceSpecificationTypeMappings();
   }

   class ReceiverDeclaration : ExactlyOnceEndpointDeclaration<ReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "Receiver";
      public static EndpointId Id => new(Guid.Parse("3541FCC8-C114-4612-BD06-D1DFCD1161BB"));

      readonly IThreadGate _handled;
      readonly HandlingOrder _handlingOrder;

      internal ReceiverDeclaration(IThreadGate handled, HandlingOrder handlingOrder)
      {
         _handled = handled;
         _handlingOrder = handlingOrder;
      }

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequirePerformanceSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((ThroughputTommand _, IUnitOfWorkResolver _) => _handled.AwaitPassThroughAsync(), _handlingOrder);

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IThroughputTevent.Published _, IUnitOfWorkResolver _) => _handled.AwaitPassThroughAsync(), _handlingOrder);
   }
}
