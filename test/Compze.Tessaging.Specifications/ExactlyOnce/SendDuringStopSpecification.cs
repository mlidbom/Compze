using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.AtLeastOnce;
using Compze.Tessaging.Specifications.TessageBus;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus.AtLeastOnce;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Underscore;
using Compze.UnitOfWork;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>An endpoint, the Worker, stops while one of its transactional handlers runs, and the handler then sends<br/>
/// <see cref="NumberedExactlyOnceTommand"/>s 2 and 3: the first with <see cref="IUnitOfWorkTommandSender.SendAsync"/>, the second with<br/>
/// <see cref="IUnitOfWorkTommandSender.Send"/>. The handler is that of a <see cref="DeferredStep"/>, or that of the tevent an<br/>
/// <see cref="OutsideStep"/>'s nontransactional handler returns. The Receiver and the SecondReceiver both handle the tommands sent.<br/>
/// Each endpoint retains its identity and its pooled database across host rebuilds, so a specification chooses which endpoints<br/>
/// the Worker has discovered before, and which run beside it now.</summary>
///<remarks>The handler sends only once the stop has ended the Worker's discovery of other endpoints: by then, the stop has also ended two<br/>
/// other sends, of an <see cref="UnhandledTommand"/>, which wait for a receiver to be discovered. They would otherwise wait for an hour.</remarks>
public abstract class SendDuringStopSpecification : UniversalTestBase
{
   protected static readonly WaitTimeout TestTimeout = WaitTimeout.Seconds(30);

   readonly IDependencyInjectionContainer _rootContainer;
   readonly ConcurrentQueue<Exception> _handlersSendFailures = new();
   int _stepHandlingAttemptCount;
   int _outsideStepHandlingAttemptCount;
   TestingEndpointHost? _host;

   protected SendDuringStopSpecification() =>
      _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                              ._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded())
                              .Build();

   ///<summary>What the Worker's handler waits to pass through before it sends.</summary>
   IThreadGate SendingGate { get; } = IThreadGate.NewClosed(TestTimeout, nameof(SendingGate));

   private protected IReceivingEndpointDeclaration Receiver { get; } = new ReceiverDeclaration();
   private protected IReceivingEndpointDeclaration SecondReceiver { get; } = new SecondReceiverDeclaration();

   protected TestingEndpointHost Host => _host!;
   protected ExactlyOnceEndpoint Worker { get; private set; } = null!;

   ///<summary>What the two sends that waited for a receiver since before the stop failed with: the asynchronous one, then the synchronous one.</summary>
   protected IReadOnlyList<Exception> WaitingSendFailures { get; private set; } = [];

   ///<summary>What the sends of the Worker's handler failed with, in the order it sent.</summary>
   protected IReadOnlyList<Exception> HandlersSendFailures => [.._handlersSendFailures];

   protected int StepHandlingAttemptCount => _stepHandlingAttemptCount;
   protected int OutsideStepHandlingAttemptCount => _outsideStepHandlingAttemptCount;

   ///<summary>Starts a host of the Worker and <paramref name="receivers"/>, and waits for them to discover each other. Ends the host before it, if any.</summary>
   private protected async Task RestartHostAsync(params IReadOnlyList<IReceivingEndpointDeclaration> receivers)
   {
      if(_host != null) await _host.DisposeWithoutAwaitingTessagesInFlightAsync();
      _host = MatrixEndpointHost.Create(_rootContainer);
      Worker = _host.RegisterEndpoint(new WorkerDeclaration(this));
      foreach(var receiver in receivers) _host.RegisterEndpoint(receiver);
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   ///<summary>Has the Worker send the tommand numbered <paramref name="number"/> in a unit of work of its own, outside its handlers.</summary>
   protected async Task SendFromWorkerAsync(int number) => await WorkersSender.SendAsync(new NumberedExactlyOnceTommand(number));

   protected async Task SendStepToWorkerAsync() => await WorkersSender.SendAsync(new DeferredStep(1));

   protected async Task SendOutsideStepToWorkerAsync() => await WorkersSender.SendAsync(new OutsideStep(1));

   IIndependentTommandSender WorkersSender => Worker.ServiceLocator.Resolve<IIndependentTommandSender>();

   ///<summary>Stops the Worker while its handler runs, and lets the handler send once the Worker no longer discovers other endpoints.</summary>
   protected async Task StopWorkerDuringHandlingAsync() => await EndWorkerDuringHandlingAsync(() => Worker.StopAsync());

   ///<summary>Starts a new instance of the Worker while the Worker's handler runs, as a new process of the endpoint would: the Worker hands<br/>
   /// itself over to it. The handler sends once the Worker no longer discovers other endpoints.</summary>
   protected async Task HandWorkerOverDuringHandlingAsync()
   {
      var successor = Host.RegisterEndpoint(new WorkerDeclaration(this));
      await EndWorkerDuringHandlingAsync(() => successor.StartAsync());
      Worker = successor;
   }

   async Task EndWorkerDuringHandlingAsync(Func<Task> endWorker)
   {
      await SendingGate.AwaitQueueLengthEqualToAsync(1);
      var sender = WorkersSender;
      Task[] waitingSends = [sender.SendAsync(new UnhandledTommand()), Task.Run(() => sender.Send(new UnhandledTommand()))];

      var ending = endWorker();
      WaitingSendFailures = [await GetFailureAsync(waitingSends[0]), await GetFailureAsync(waitingSends[1])];
      SendingGate.Open();
      await ending;
   }

   static async Task<Exception> GetFailureAsync(Task send)
   {
      await send.WaitAsync(TestTimeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
      send.IsCompleted.Must().BeTrue(); //Otherwise the Worker still discovers other endpoints.
      return (await InvokingAsync(() => send).Must().ThrowAsync<Exception>()).Which;
   }

   protected override async Task DisposeAsyncInternal()
   {
      SendingGate.Open();
      if(_host != null) await _host.DisposeWithoutAwaitingTessagesInFlightAsync(); //A step that the Worker has not handled as it stops stays in flight.
      await _rootContainer.DisposeAsync();
   }

   async Task HandleStepAsync(IUnitOfWorkResolver unitOfWork)
   {
      Interlocked.Increment(ref _stepHandlingAttemptCount);
      await SendTommandsAsync(unitOfWork);
   }

   TommandHandlerResult HandleOutsideStep()
   {
      Interlocked.Increment(ref _outsideStepHandlingAttemptCount);
      return new TommandHandlerResult(new NumberedExactlyOnceTevent(1));
   }

   ///<summary>Makes both sends, whether or not the first one fails, then throws the failure of the first one that failed.</summary>
   async Task SendTommandsAsync(IUnitOfWorkResolver unitOfWork)
   {
      await SendingGate.AwaitPassThroughAsync();
      var sender = unitOfWork.Resolve<IUnitOfWorkTommandSender>();
      var asynchronousSend = sender.SendAsync(new NumberedExactlyOnceTommand(2));
      await asynchronousSend.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
      var synchronousSend = Task.Run(() => sender.Send(new NumberedExactlyOnceTommand(3)));
      await synchronousSend.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

      foreach(var failure in new[] { asynchronousSend, synchronousSend }.Select(it => it.Exception?.InnerException).OfType<Exception>())
         _handlersSendFailures.Enqueue(failure);
      await Task.WhenAll(asynchronousSend, synchronousSend);
   }

   sealed class WorkerDeclaration(SendDuringStopSpecification specification) : ExactlyOnceEndpointDeclaration<WorkerDeclaration>, IEndpointIdentity
   {
      readonly SendDuringStopSpecification _specification = specification;

      public static string Name => "Worker";
      public static EndpointId Id { get; } = new(Guid.Parse("B1E0C2B5-7A55-4C0B-9F43-6C1B0E7C5D91"));

      protected override TimeSpan? HandlerAvailabilityTimeout => TimeSpan.FromHours(1);
      protected override RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.Zero);
      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.EnableProcessHandover(TestTimeout);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand((DeferredStep _, IUnitOfWorkResolver unitOfWork) => _specification.HandleStepAsync(unitOfWork));

      protected override void RegisterNonTransactionalAtLeastOnceTommandHandlers(INonTransactionalAtLeastOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((OutsideStep _) => _specification.HandleOutsideStep(), new TommandExecutionPolicy<OutsideStep>
          {
             HandlingAttemptTimeout = TimeSpan.FromMinutes(1), MaximumConcurrentHandlingAttempts = 1, RetryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero)
          });

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((INumberTevent.Published _, IUnitOfWorkResolver unitOfWork) => _specification.SendTommandsAsync(unitOfWork));
   }

   ///<summary>An endpoint that handles <see cref="NumberedExactlyOnceTommand"/>, and records the numbers of those it handles.</summary>
   private protected interface IReceivingEndpointDeclaration : IExactlyOnceEndpointDeclaration
   {
      ///<summary>The numbers of the tommands the endpoint has handled, in the order it handled them.</summary>
      IReadOnlyList<int> HandledNumbers { get; }

      Task AwaitHandledCountAsync(int count);
   }

   abstract class ReceivingEndpointDeclaration<TIdentity> : ExactlyOnceEndpointDeclaration<TIdentity>, IReceivingEndpointDeclaration where TIdentity : IEndpointIdentity
   {
      readonly ConcurrentQueue<int> _handledNumbers = new();
      readonly IThreadGate _handledGate = IThreadGate.NewOpen(TestTimeout, "HandledGate");

      public IReadOnlyList<int> HandledNumbers => [.._handledNumbers];
      public async Task AwaitHandledCountAsync(int count) => await _handledGate.AwaitPassedThroughCountEqualToAsync(count);

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((NumberedExactlyOnceTommand tommand, IUnitOfWorkResolver unitOfWork) => unitOfWork.OnCommittedSuccessfully(() =>
          {
             _handledNumbers.Enqueue(tommand.Number);
             _handledGate.AwaitPassThrough();
          }));
   }

   sealed class ReceiverDeclaration : ReceivingEndpointDeclaration<ReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "Receiver";
      public static EndpointId Id { get; } = new(Guid.Parse("5F0A93D7-2C68-4E1D-8B7A-D3F45E19A602"));
   }

   sealed class SecondReceiverDeclaration : ReceivingEndpointDeclaration<SecondReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "SecondReceiver";
      public static EndpointId Id { get; } = new(Guid.Parse("C84D1E6F-90B3-47A2-A5CE-7F2B6D08E135"));
   }
}
