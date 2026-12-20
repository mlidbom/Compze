using System.Collections.Concurrent;
using System.Diagnostics;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Clock;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Underscore;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>Two exactly-once endpoints: a Sender with no handlers, and a Receiver handling <see cref="NumberedExactlyOnceTommand"/><br/>
/// with the retry policy a specification declares, whose handling attempts of the first tommand fail as the specification scripts. The<br/>
/// Receiver also handles and observes <see cref="NumberedExactlyOnceTevent"/>, which the Sender publishes.<br/>
/// Each endpoint retains its identity and its pooled database across host rebuilds, so a specification can stop the Receiver<br/>
/// and start it again.</summary>
public abstract class ExactlyOnceSenderAndReceiverSpecification : UniversalTestBase
{
   static readonly WaitTimeout GateTimeout = WaitTimeout.Seconds(30);

   readonly RetryPolicy? _receiversRetryPolicy;
   readonly RunningFakeTimeProvider? _endpointClock;
   readonly IDependencyInjectionContainer _rootContainer;
   readonly ConcurrentQueue<HandlingAttempt> _handlingAttempts = new();
   readonly ConcurrentQueue<HandledTommand> _handled = new();
   readonly ConcurrentQueue<int> _observedTeventNumbers = new();
   readonly ConcurrentQueue<int> _handledTeventNumbers = new();
   readonly ConcurrentQueue<HandlingAttempt> _cancelledHandlingAttempts = new();
   readonly ConcurrentDictionary<int, TessageId> _sentTommandIds = new();
   readonly ConcurrentQueue<IAdministrationTevent> _administrationTevents = new();
   readonly ConcurrentQueue<ITessageHandlingAttemptFailed<NumberedExactlyOnceTommand>> _failedTommandHandlingAttempts = new();
   readonly ConcurrentQueue<ITessageMarkedFailed<IExactlyOnceTommand>> _exactlyOnceTommandFailureMarks = new();
   TestingEndpointHost? _host;

   ///<summary>Passed through once by each tommand handling attempt, failed or not.</summary>
   protected IThreadGate HandlingAttemptsGate { get; } = IThreadGate.NewOpen(GateTimeout, nameof(HandlingAttemptsGate));

   ///<summary>Passed through once by each tommand handled.</summary>
   protected IThreadGate HandledGate { get; } = IThreadGate.NewOpen(GateTimeout, nameof(HandledGate));

   ///<summary>Passed through once by each <see cref="INumberTevent.Published"/> handled.</summary>
   protected IThreadGate HandledTeventsGate { get; } = IThreadGate.NewOpen(GateTimeout, nameof(HandledTeventsGate));

   ///<summary>Passed through once by each administration tevent the Receiver's observer of every administration tevent observes.</summary>
   protected IThreadGate AdministrationTeventsGate { get; } = IThreadGate.NewOpen(GateTimeout, nameof(AdministrationTeventsGate));

   ///<summary>How many handling attempts for the first tommand fail, from the first handling attempt on: <see cref="int.MaxValue"/> keeps failing.</summary>
   protected int FirstTommandFailureCount { get; set; }

   ///<summary>Whether the Receiver's observer of every administration tevent throws when it observes its first one.</summary>
   protected bool FailFirstAdministrationObservation { get; set; }

   ///<summary>Whether the first handling attempt of the first tommand's handling waits for the token passed to its handler to be<br/>
   /// cancelled, and gives up then; it fails if the token isn't cancelled within a minute.</summary>
   protected bool WaitForFirstTommandAttemptCancellation { get; set; }

   ///<param name="receiversRetryPolicy">The Receiver's declared retry policy; null declares none, for the default.</param>
   ///<param name="endpointClock">The clock both endpoints' containers register, which the specification advances: null for the system clock.</param>
   protected ExactlyOnceSenderAndReceiverSpecification(RetryPolicy? receiversRetryPolicy, RunningFakeTimeProvider? endpointClock = null)
   {
      _receiversRetryPolicy = receiversRetryPolicy;
      _endpointClock = endpointClock;
      _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                              ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                              .Build();
   }

   protected IReadOnlyList<HandlingAttempt> HandlingAttempts => [.. _handlingAttempts];
   protected IReadOnlyList<int> HandledTommandNumbers => [.. _handled.Select(it => it.Number)];
   protected IReadOnlyList<int> ObservedTeventNumbers => [.. _observedTeventNumbers];
   protected IReadOnlyList<int> HandledTeventNumbers => [.. _handledTeventNumbers];
   protected HandledTommand GetHandling(int tommandNumber) => _handled.Single(it => it.Number == tommandNumber);
   protected IReadOnlyList<HandlingAttempt> GetTommandHandlingAttempts(int tommandNumber) => [.. _handlingAttempts.Where(it => it.TommandNumber == tommandNumber)];

   ///<summary>The administration tevents the Receiver's observer of every administration tevent observed, in the order it observed them.</summary>
   protected IReadOnlyList<IAdministrationTevent> ObservedAdministrationTevents => [.. _administrationTevents];

   ///<summary>The kind of each administration tevent the Receiver's observer of every administration tevent observed, in the<br/>
   /// order it observed them: <c>ITessageHandlingAttemptFailed</c>, <c>ITessageMarkedFailed</c>, or else the tevent's class.</summary>
   protected IReadOnlyList<string> ObservedAdministrationTeventKinds =>
      [.._administrationTevents.Select(it => it switch
      {
         ITessageHandlingAttemptFailed => nameof(ITessageHandlingAttemptFailed),
         ITessageMarkedFailed => nameof(ITessageMarkedFailed),
         _ => it.GetType().Name
      })];

   ///<summary>What the Receiver's observer of the failed handling attempts of <see cref="NumberedExactlyOnceTommand"/> observed.</summary>
   protected IReadOnlyList<ITessageHandlingAttemptFailed<NumberedExactlyOnceTommand>> ObservedFailedTommandHandlingAttempts => [.. _failedTommandHandlingAttempts];

   ///<summary>What the Receiver's observer of the marks of every <see cref="IExactlyOnceTommand"/> observed.</summary>
   protected IReadOnlyList<ITessageMarkedFailed<IExactlyOnceTommand>> ObservedTommandFailureMarks => [.. _exactlyOnceTommandFailureMarks];

   ///<summary>The numbers of the tommands whose handlers gave up when the token they received was cancelled.</summary>
   protected IReadOnlyList<int> CancelledTommandNumbers => [.. _cancelledHandlingAttempts.Select(it => it.TommandNumber)];

   ///<summary>The clock of both endpoints, which the specification gave the constructor, and advances.</summary>
   protected RunningFakeTimeProvider EndpointClock => _endpointClock._assert().NotNull();

   protected ExactlyOnceEndpoint Sender { get; private set; } = null!;
   protected ExactlyOnceEndpoint Receiver { get; set; } = null!;

   protected static EndpointId SendersId => SenderDeclaration.Id;
   protected static EndpointId ReceiversId => ReceiverDeclaration.Id;

   protected ITessagingAdministration SendersAdministration => Sender.ServiceLocator.Resolve<ITessagingAdministration>();
   protected ITessagingAdministration ReceiversAdministration => Receiver.ServiceLocator.Resolve<ITessagingAdministration>();

   ///<summary>The first page of the tessages the endpoint <paramref name="administration"/> administers marked failed.</summary>
   protected static async Task<FailedTessagesPage> GetFailedTessagesAsync(ITessagingAdministration administration) =>
      await administration.ThisEndpoint.GetAsync(EndpointAdministration.FailedTessages);


   ///<summary>Builds a host of the Sender and the Receiver over the endpoints' databases, starts it, and awaits the endpoints<br/>
   /// meeting, so that a tommand the Sender sends binds to the Receiver at once.</summary>
   protected async Task StartHostAsync()
   {
      var host = BuildHost();
      await host.StartAsync();
      await host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   protected TestingEndpointHost BuildHost()
   {
      _host = CurrentTestsEndpointHost.Create(_rootContainer);
      Sender = _host.RegisterEndpoint(new SenderDeclaration(_endpointClock));
      Receiver = _host.RegisterEndpoint(new ReceiverDeclaration(this));
      return _host;
   }

   ///<summary>Completes once the Receiver has begun stopping: its <see cref="Endpoint.IsRunning"/> turns false as its stop<br/>
   /// begins, before it stops sending, stops listening and drains its inbox. Throws a <see cref="TimeoutException"/> if the<br/>
   /// Receiver is still running after <paramref name="timeout"/>.</summary>
   protected async Task AwaitReceiverStopStartedAsync(WaitTimeout timeout)
   {
      var waitStartedAt = Stopwatch.GetTimestamp();
      while(Receiver.IsRunning)
      {
         if(Stopwatch.GetElapsedTime(waitStartedAt) > timeout) throw new TimeoutException($"The Receiver was still running {timeout} after the wait for its stop began.");
         await Task.Delay(TimeSpan.FromMilliseconds(1));
      }
   }

   ///<summary>Completes once the Receiver has stopped on its own (<see cref="IEndpoint.Stopped"/>), or <paramref name="otherwise"/><br/>
   /// holds, or <paramref name="timeout"/> has passed, whichever comes first: so that a specification of a Receiver that must<br/>
   /// stop shows what it did if it didn't.</summary>
   protected async Task AwaitReceiverStopOrConditionAsync(Func<bool> otherwise, TimeSpan timeout)
   {
      var deadline = DateTime.UtcNow + timeout;
      while(!Receiver.Stopped.IsCompleted && !otherwise() && DateTime.UtcNow < deadline)
         await Task.Delay(TimeSpan.FromMilliseconds(10));
   }

   ///<summary>The messages of what the Receiver's <see cref="IEndpoint.Stopped"/> faulted with, inner exceptions included: none<br/>
   /// unless it faulted.</summary>
   protected IReadOnlyList<string> ReceiverFailureMessages =>
      [.. Receiver.Stopped.Exception?.Flatten().InnerExceptions.SelectMany(EnumerateExceptionChain).Select(it => it.Message) ?? []];

   static IEnumerable<Exception> EnumerateExceptionChain(Exception exception)
   {
      for(var current = exception; current != null; current = current.InnerException) yield return current;
   }

   ///<summary>Stops the Receiver, its stop's drain ended by <paramref name="cancellationToken"/>: see <see cref="IEndpoint.StopAsync"/>.</summary>
   protected async Task StopReceiverAsync(CancellationToken cancellationToken) => await Receiver.StopAsync(cancellationToken);

   ///<summary>Has the Sender send the tommand numbered <paramref name="tommandNumber"/> with the synchronous <c>Send</c>, in a unit of<br/>
   /// work of its own.</summary>
   protected void Send(int tommandNumber)
   {
      var tommand = new NumberedExactlyOnceTommand(tommandNumber);
      _sentTommandIds[tommandNumber] = tommand.Id;
      Sender.ServiceLocator.Resolve<IIndependentTommandSender>().Send(tommand);
   }

   protected async Task SendAsync(int tommandNumber) => await SendAsync(new NumberedExactlyOnceTommand(tommandNumber));

   protected async Task SendAsync(NumberedExactlyOnceTommand tommand)
   {
      _sentTommandIds[tommand.Number] = tommand.Id;
      await Sender.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(tommand);
   }

   ///<summary>Has the Sender send the tommands numbered <paramref name="tommandNumbers"/>, in the order given, in one unit of work.</summary>
   protected async Task SendInUnitOfWorkAsync(params int[] tommandNumbers) =>
      await Sender.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         foreach(var tommandNumber in tommandNumbers)
         {
            var tommand = new NumberedExactlyOnceTommand(tommandNumber);
            _sentTommandIds[tommandNumber] = tommand.Id;
            await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(tommand);
         }
      });

   protected TessageId GetTommandId(int tommandNumber) => _sentTommandIds[tommandNumber];

   ///<summary>The Receiver's pooled database.</summary>
   protected DbPool.IReservedDatabase ReceiversDatabase => Receiver.ServiceLocator.Resolve<DbPool.IDbPool>().DatabaseFor(ReceiversId.ToString());

   ///<summary>The Sender's pooled database.</summary>
   protected DbPool.IReservedDatabase SendersDatabase => Sender.ServiceLocator.Resolve<DbPool.IDbPool>().DatabaseFor(SendersId.ToString());

   ///<summary>Has the Sender send two tommands, whose first's one handling attempt fails, and returns that tommand as the Receiver's<br/>
   /// administration lists it marked failed, once the Receiver has handled the second. For a Receiver whose retry policy<br/>
   /// gives up at once.</summary>
   protected async Task<FailedTessage> FailFirstTommandAsync()
   {
      FirstTommandFailureCount = 1;
      await SendAsync(1);
      await SendAsync(2);
      await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
      return (await GetFailedTessagesAsync(ReceiversAdministration)).FailedTessages.Single();
   }

   ///<summary>Has the Sender publish <paramref name="tevents"/> synchronously, in the order given, in one unit of work.</summary>
   protected void PublishInUnitOfWork(params NumberedExactlyOnceTevent[] tevents) =>
      Sender.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
      {
         foreach(var tevent in tevents) unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(tevent);
      });

   ///<summary>Has the Sender publish <paramref name="tevents"/>, in the order given, in one unit of work.</summary>
   protected async Task PublishInUnitOfWorkAsync(params NumberedExactlyOnceTevent[] tevents) =>
      await Sender.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         foreach(var tevent in tevents) await unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(tevent);
      });

   ///<summary>Disposes the host once its endpoints have no tessages in flight, as the testing host does, and returns what its disposal threw.</summary>
   protected async Task<AggregateException?> DisposeHostAsync() => await CaptureHostDisposalExceptionAsync(host => host.DisposeAsync().AsTask());

   ///<summary>Disposes the host without waiting for all tessages in flight to complete, for a specification that stops the Receiver<br/>
   /// while a tommand is still being handled, or waits to be retried, and returns what its disposal threw.</summary>
   protected async Task<AggregateException?> DisposeHostWithoutAwaitingTessagesInFlightAsync() =>
      await CaptureHostDisposalExceptionAsync(host => host.DisposeWithoutAwaitingTessagesInFlightAsync());

   async Task<AggregateException?> CaptureHostDisposalExceptionAsync(Func<TestingEndpointHost, Task> dispose)
   {
      var host = _host!;
      _host = null;
      try
      {
         await dispose(host);
         return null;
      }
      catch(AggregateException exception)
      {
         return exception;
      }
   }

   ///<summary>Awaits the Receiver marking a <see cref="NumberedExactlyOnceTommand"/> failed, and returns the message of the<br/>
   /// failure it marked it failed with, which identifies the handling attempt and the tommand (<see cref="IntentionalHandlerFailureException"/>).<br/>
   /// Disposing the host then doesn't report that failure.</summary>
   protected async Task<string> GetTommandFailureMessageAsync() =>
      (await _host!.AwaitHandlingFailureOfAsync<NumberedExactlyOnceTommand>()).Exception.Message;

   ///<summary>Awaits the Receiver stopping on a fatal failure of its own, and returns what its <see cref="IEndpoint.Stopped"/> task<br/>
   /// faulted with. Disposing the host then doesn't throw it.</summary>
   protected Task<AggregateException> AwaitFatalReceiverStopAsync(TimeSpan timeout) => _host!.AwaitFatalStopOfAsync(Receiver, timeout);

   ///<summary>The numbers of the tommands whose handler's failures <paramref name="hostDisposalException"/> reports, in the<br/>
   /// order it reports them: none when the host's disposal threw nothing.</summary>
   protected static IReadOnlyList<int> GetFailedTommandNumbers(AggregateException? hostDisposalException) =>
      hostDisposalException is null
         ? []
         : [.. hostDisposalException.Flatten().InnerExceptions.OfType<IntentionalHandlerFailureException>().Select(it => it.TommandNumber)];

   protected override async Task DisposeAsyncInternal()
   {
      try
      {
         if(_host != null) await _host.DisposeAsync();
         await _rootContainer.DisposeAsync();
      }
      finally
      {
         _endpointClock?.Dispose();
      }
   }

   async Task HandleAsync(NumberedExactlyOnceTommand tommand, CancellationToken cancellationToken)
   {
      //The Receiver handles one exactly-once tessage at a time, so no other handling attempt runs while this one counts.
      var attemptNumber = _handlingAttempts.Count(it => it.TommandNumber == tommand.Number) + 1;
      var handlingAttempt = new HandlingAttempt(tommand.Number, attemptNumber);
      _handlingAttempts.Enqueue(handlingAttempt);
      await HandlingAttemptsGate.AwaitPassThroughAsync(CancellationToken.None);

      if(tommand.Number == 1 && attemptNumber == 1 && WaitForFirstTommandAttemptCancellation)
         await AwaitCancellationAsync(handlingAttempt, cancellationToken);

      if(tommand.Number == 1 && attemptNumber <= FirstTommandFailureCount) throw new IntentionalHandlerFailureException(tommand.Number, attemptNumber);

      _handled.Enqueue(new HandledTommand(tommand.Number));
      await HandledGate.AwaitPassThroughAsync(CancellationToken.None);
   }

   async Task HandleTeventAsync(INumberTevent.Published tevent)
   {
      _handledTeventNumbers.Enqueue(tevent.Number);
      await HandledTeventsGate.AwaitPassThroughAsync(CancellationToken.None);
   }

   async Task ObserveAdministrationTeventAsync(IAdministrationTevent tevent)
   {
      //The observer gets one tevent at a time, so no other call counts while this one does.
      _administrationTevents.Enqueue(tevent);
      await AdministrationTeventsGate.AwaitPassThroughAsync();
      if(FailFirstAdministrationObservation && _administrationTevents.Count == 1) throw new IntentionalAdministrationObserverFailureException();
   }

   async Task AwaitCancellationAsync(HandlingAttempt handlingAttempt, CancellationToken cancellationToken)
   {
      try
      {
         await Task.Delay(TimeSpan.FromMinutes(1), cancellationToken);
      }
      catch(OperationCanceledException) when(cancellationToken.IsCancellationRequested)
      {
         _cancelledHandlingAttempts.Enqueue(handlingAttempt);
         throw;
      }
      throw new TimeoutException($"The token passed to handling attempt {handlingAttempt.AttemptNumber} of tommand {handlingAttempt.TommandNumber} was not cancelled within a minute.");
   }

   ///<summary>One tommand handling attempt with its start time.</summary>
   protected class HandlingAttempt(int tommandNumber, int attemptNumber)
   {
      public int TommandNumber { get; } = tommandNumber;
      public int AttemptNumber { get; } = attemptNumber;
      public long StartedAt { get; } = Stopwatch.GetTimestamp();
   }

   ///<summary>A tommand's handler completing.</summary>
   protected class HandledTommand(int number)
   {
      public int Number { get; } = number;
      public long HandledAt { get; } = Stopwatch.GetTimestamp();
   }

   class SenderDeclaration : ExactlyOnceEndpointDeclaration<SenderDeclaration>, IEndpointIdentity
   {
      public static string Name => "Sender";
      public static EndpointId Id => new(Guid.Parse("3F6B9E21-7C40-4D85-A1E3-92B5C07D4E18"));

      readonly TimeProvider? _clock;
      internal SenderDeclaration(TimeProvider? clock) => _clock = clock;

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint)
      {
         if(_clock is {} clock) endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(clock));
      }

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   class ReceiverDeclaration : ExactlyOnceEndpointDeclaration<ReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "Receiver";
      public static EndpointId Id => new(Guid.Parse("A8D24F57-1B93-4E06-8C7A-5D31E9F02B64"));

      readonly ExactlyOnceSenderAndReceiverSpecification _specification;
      internal ReceiverDeclaration(ExactlyOnceSenderAndReceiverSpecification specification) => _specification = specification;

      protected override RetryPolicy? RetryPolicy => _specification._receiversRetryPolicy;

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint)
      {
         if(_specification._endpointClock is {} clock) endpoint.Registrar.Register(Singleton.For<TimeProvider>().Instance(clock));
      }

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((NumberedExactlyOnceTommand tommand, IUnitOfWorkResolver _, CancellationToken cancellationToken) => _specification.HandleAsync(tommand, cancellationToken));

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((INumberTevent.Published tevent, IUnitOfWorkResolver _) => _specification.HandleTeventAsync(tevent));

      //The observer has the inbox deserialize an arriving tevent as it registers it, to queue it for observation.
      protected override void ObserveTevents(ITeventObservationRegistrar observe) => observe
         .ForTevent((INumberTevent.Published tevent, IScopeResolver _) => _specification._observedTeventNumbers.Enqueue(tevent.Number));

      protected override void ObserveAdministrationTevents(IAdministrationTeventObservationRegistrar observe) => observe
         .ForTevent((IAdministrationTevent tevent, IScopeResolver _) => _specification.ObserveAdministrationTeventAsync(tevent))
         .ForTevent((ITessageHandlingAttemptFailed<NumberedExactlyOnceTommand> tevent, IScopeResolver _) =>
          {
             _specification._failedTommandHandlingAttempts.Enqueue(tevent);
             return Task.CompletedTask;
          })
         .ForTevent((ITessageMarkedFailed<IExactlyOnceTommand> tevent, IScopeResolver _) =>
          {
             _specification._exactlyOnceTommandFailureMarks.Enqueue(tevent);
             return Task.CompletedTask;
          });
   }
}
