using Compze.Tests.Infrastructure.Matrix;
using System.Collections.Concurrent;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.TessageBus;

///<summary>An exactly-once endpoint whose handlers' registrations choose a transaction timeout of a second, or choose none, and<br/>
/// another exactly-once endpoint that sends and publishes to it. The first handling attempt of each tessage's handling waits, inside its<br/>
/// transaction, until the transaction has ended or ten seconds have passed: longer than a second, and shorter than the default<br/>
/// timeout. Every later handling attempt waits for nothing.</summary>
///<remarks>The first handling attempt waits for its transaction's end, not for a fixed time, because .NET times a transaction out late under<br/>
/// load: it counts a timeout in ticks of a 512-millisecond timer whose callbacks run on the thread pool, so a timeout of a<br/>
/// second can come after a first handling attempt of two seconds has committed.</remarks>
public abstract class Given_an_exactly_once_endpoint_whose_handlers_choose_a_transaction_timeout : UniversalTestBase
{
   static readonly WaitTimeout HandlingTimeout = WaitTimeout.Seconds(30);
   static readonly WaitTimeout FirstAttemptTransactionWaitTimeout = WaitTimeout.Seconds(10);

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly ExactlyOnceEndpoint _endpoint;
   readonly ExactlyOnceEndpoint _otherEndpoint;
   readonly ConcurrentQueue<string> _handlingAttempts = new();

   protected Given_an_exactly_once_endpoint_whose_handlers_choose_a_transaction_timeout()
   {
      _endpoint = _host.RegisterEndpoint(new TestEndpoint(this));
      _otherEndpoint = _host.RegisterEndpoint(new OtherEndpoint());
   }

   ///<summary>Passed through once by each tessage handled, as its handling's unit of work commits.</summary>
   IThreadGate HandledGate { get; } = IThreadGate.NewOpen(HandlingTimeout, nameof(HandledGate));

   protected int GetHandlingAttemptCount(string tessageName) => _handlingAttempts.Count(it => it == tessageName);

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   protected async Task SendInUnitOfWorkAsync(IExactlyOnceTommand tommand) =>
      await _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
         await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(tommand, CancellationToken.None));

   protected async Task SendFromOtherEndpointAsync(IExactlyOnceTommand tommand) =>
      await _otherEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(tommand);

   protected async Task PublishFromOtherEndpointAsync(IExactlyOnceTevent tevent) =>
      await _otherEndpoint.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(tevent);

   protected async Task AwaitHandledAsync() => await HandledGate.AwaitPassedThroughCountEqualToAsync(1, timeout: HandlingTimeout);

   async Task HandleAsync(INamedTessage tessage, IUnitOfWorkResolver unitOfWork)
   {
      _handlingAttempts.Enqueue(tessage.Name);
      unitOfWork.OnCommittedSuccessfully(() => HandledGate.AwaitPassThrough());
      if(GetHandlingAttemptCount(tessage.Name) == 1) await AwaitTransactionCompletionWithTenSecondTimeoutAsync();
   }

   static async Task AwaitTransactionCompletionWithTenSecondTimeoutAsync()
   {
      var transactionCompleted = IThreadGate.NewOpen(HandlingTimeout, "TheTransactionHasEnded");
      Transaction.Current!.TransactionCompleted += (_, _) => transactionCompleted.AwaitPassThrough();
      await transactionCompleted.TryAwaitPassedThroughCountEqualToAsync(1, FirstAttemptTransactionWaitTimeout);
   }

   public class when_a_unit_of_work_sends_it_a_step_whose_deferred_handler_has_a_transaction_timeout_of_a_second
      : Given_an_exactly_once_endpoint_whose_handlers_choose_a_transaction_timeout
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new OneSecondTransactionTimeoutStep("step"));
         await AwaitHandledAsync();
      }

      [PCT] public void the_first_handling_attempt_whose_transaction_times_out_is_followed_by_a_second_that_handles_the_step() => GetHandlingAttemptCount("step").Must().Be(2);
   }

   public class when_the_other_endpoint_sends_it_a_tommand_whose_handler_has_a_transaction_timeout_of_a_second
      : Given_an_exactly_once_endpoint_whose_handlers_choose_a_transaction_timeout
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendFromOtherEndpointAsync(new OneSecondTransactionTimeoutTommand("tommand"));
         await AwaitHandledAsync();
      }

      [PCT] public void the_first_handling_attempt_whose_transaction_times_out_is_followed_by_a_second_that_handles_the_tommand() => GetHandlingAttemptCount("tommand").Must().Be(2);
   }

   public class when_a_unit_of_work_of_the_endpoint_itself_sends_it_a_tommand_whose_handler_has_a_transaction_timeout_of_a_second
      : Given_an_exactly_once_endpoint_whose_handlers_choose_a_transaction_timeout
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await SendInUnitOfWorkAsync(new OneSecondTransactionTimeoutTommand("tommand"));
         await AwaitHandledAsync();
      }

      //The handler runs in its sender's unit of work, whose transaction has the default timeout.
      [PCT] public void the_first_handling_attempt_handles_the_tommand() => GetHandlingAttemptCount("tommand").Must().Be(1);
   }

   public class when_the_other_endpoint_publishes_a_tevent_whose_handlers_all_have_a_transaction_timeout_of_a_second
      : Given_an_exactly_once_endpoint_whose_handlers_choose_a_transaction_timeout
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await PublishFromOtherEndpointAsync(new OneSecondTransactionTimeoutTevent("tevent"));
         await AwaitHandledAsync();
      }

      [PCT] public void the_first_handling_attempt_whose_transaction_times_out_is_followed_by_a_second_that_handles_the_tevent() => GetHandlingAttemptCount("tevent").Must().Be(2);
   }

   public class when_the_other_endpoint_publishes_a_tevent_one_of_whose_handlers_has_a_transaction_timeout_of_a_second_and_the_other_none
      : Given_an_exactly_once_endpoint_whose_handlers_choose_a_transaction_timeout
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await PublishFromOtherEndpointAsync(new TeventWithOneSecondTimeoutHandler("tevent"));
         await AwaitHandledAsync();
      }

      //The tevent's handling transaction gets the longest timeout of its handlers': the default, of the one that chose none.
      [PCT] public void the_first_handling_attempt_handles_the_tevent() => GetHandlingAttemptCount("tevent").Must().Be(1);
   }

   class OtherEndpoint : ExactlyOnceEndpointDeclaration<OtherEndpoint>, IEndpointIdentity
   {
      public static string Name => "TransactionTimeoutSender";
      public static EndpointId Id => new(Guid.Parse("7E2B4C91-3D58-4A06-B8F1-25C9E0A47D63"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   class TestEndpoint : ExactlyOnceEndpointDeclaration<TestEndpoint>, IEndpointIdentity
   {
      static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);

      public static string Name => "TransactionTimeoutHandlers";
      public static EndpointId Id => new(Guid.Parse("D4A97E13-6B20-4F85-9C3E-81F5B2D60A7C"));

      readonly Given_an_exactly_once_endpoint_whose_handlers_choose_a_transaction_timeout _specification;
      internal TestEndpoint(Given_an_exactly_once_endpoint_whose_handlers_choose_a_transaction_timeout specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterDeferredTommandHandlers(IDeferredTommandHandlerRegistrar handle) => handle
         .ForTommand((OneSecondTransactionTimeoutStep step, IUnitOfWorkResolver unitOfWork) => _specification.HandleAsync(step, unitOfWork), transactionTimeout: OneSecond);

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((OneSecondTransactionTimeoutTommand tommand, IUnitOfWorkResolver unitOfWork) => _specification.HandleAsync(tommand, unitOfWork), transactionTimeout: OneSecond);

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
         .ForTevent((IRemotableTevent _, IUnitOfWorkResolver _, CancellationToken _) => Task.CompletedTask, transactionTimeout: OneSecond);

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((ITransactionTimeoutTevent.WithOneSecondTimeoutForAllHandlers tevent, IUnitOfWorkResolver unitOfWork) => _specification.HandleAsync(tevent, unitOfWork), transactionTimeout: OneSecond)
         .ForTevent((ITransactionTimeoutTevent.WithOneSecondTimeoutForOneHandler tevent, IUnitOfWorkResolver unitOfWork) => _specification.HandleAsync(tevent, unitOfWork), transactionTimeout: OneSecond)
         .ForTevent((ITransactionTimeoutTevent.WithOneSecondTimeoutForOneHandler _, IUnitOfWorkResolver _) => Task.CompletedTask);
   }
}
