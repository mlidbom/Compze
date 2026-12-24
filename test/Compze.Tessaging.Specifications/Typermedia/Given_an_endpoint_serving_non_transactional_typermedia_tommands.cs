using System.Collections.Concurrent;
using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary>An endpoint serves <see cref="TessageTypes.INonTransactionalTypermediaTommand"/>s, whose handlers run outside any<br/>
/// transaction or unit of work, as a tuery's do: each returns its result or reports its failure to the caller, and it<br/>
/// runs once for each post. The handlers are domain methods that take their dependencies, and the call's token, as parameters.</summary>
public class Given_an_endpoint_serving_non_transactional_typermedia_tommands : UniversalTestBase
{
   const string HandlerFailureMessage = "4C1E9B27 the handler failed outside the database";
   static readonly TimeSpan HandlerTimeout = TimeSpan.FromSeconds(15);

   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   BestEffortEndpoint _endpoint = null!;

   OutsideWorld ExternalActions { get; } = new();
   TypermediaClient RemoteCaller { get; set; } = null!;
   IRemotableTypermediaNavigator ServingEndpointNavigator { get; set; } = null!;

   protected override async Task InitializeAsyncInternal()
   {
      _endpoint = _host.RegisterEndpoint(new ServingEndpoint(ExternalActions));
      await _host.StartAsync();
      RemoteCaller = await MatrixTypermediaClient.ConnectToAsync(_endpoint.Address!, registrar => registrar.RequireTessagingSpecificationTypeMappings());
      ServingEndpointNavigator = _endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
   }

   protected override async Task DisposeAsyncInternal()
   {
      ExternalActions.ReleaseHandler();
      await RemoteCaller.DisposeAsync();
      await _host.DisposeAsync();
   }

   public class when_a_remote_caller_posts_one_whose_handler_returns_a_result : Given_an_endpoint_serving_non_transactional_typermedia_tommands
   {
      ExternalActionResult _result = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _result = await RemoteCaller.Navigator.PostAsync(new ExternalActionTommand { Action = "start a process" });
      }

      [PCT] public void the_caller_gets_the_handlers_result() => _result.Action.Must().Be("start a process");
      [PCT] public void the_handler_took_the_action_with_no_transaction_open() => ExternalActions.TransactionActiveByAction.Must().Satisfy(it => !it["start a process"]);
   }

   public class when_the_serving_endpoint_posts_one_to_itself_synchronously : Given_an_endpoint_serving_non_transactional_typermedia_tommands
   {
      ExternalActionResult _result = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _result = PostSynchronously(new ExternalActionTommand { Action = "run git" });
      }

      ///<summary>Posts <paramref name="tommand"/> with the synchronous <see cref="IRemotableTypermediaNavigator.Post{TResult}"/> of the endpoint<br/>
      /// that serves it, which runs the handler on the calling thread.</summary>
      ExternalActionResult PostSynchronously(ExternalActionTommand tommand) => ServingEndpointNavigator.Post(tommand);

      [PCT] public void the_caller_gets_the_handlers_result() => _result.Action.Must().Be("run git");
      [PCT] public void the_handler_took_the_action_with_no_transaction_open() => ExternalActions.TransactionActiveByAction.Must().Satisfy(it => !it["run git"]);
   }

   public class when_a_remote_caller_posts_one_whose_handler_returns_no_result : Given_an_endpoint_serving_non_transactional_typermedia_tommands
   {
      IReadOnlyCollection<string> _actionsAtReturn = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await RemoteCaller.Navigator.PostAsync(new ExternalActionVoidTommand { Action = "type into an aigent" });
         _actionsAtReturn = [..ExternalActions.TransactionActiveByAction.Keys];
      }

      [PCT] public void the_handler_had_taken_the_action_when_the_call_returned() => _actionsAtReturn.Must().Contain("type into an aigent");
   }

   public class when_its_handler_throws : Given_an_endpoint_serving_non_transactional_typermedia_tommands
   {
      TessageHandlerFailedException _callerFailure = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _callerFailure = (await InvokingAsync(() => RemoteCaller.Navigator.PostAsync(new FailingExternalActionTommand())).Must().ThrowAsync<TessageHandlerFailedException>()).Which;
      }

      [PCT] public void the_caller_gets_a_TessageHandlerFailedException_holding_the_handlers_message() => _callerFailure.Message.Must().Contain(HandlerFailureMessage);
      [PCT] public void the_exception_gives_the_full_name_of_the_type_of_the_handlers_exception() => _callerFailure.OriginalExceptionType.Must().Be(typeof(InvalidOperationException).FullName!);
      [PCT] public void the_exception_gives_the_message_of_the_handlers_exception_alone() => _callerFailure.OriginalExceptionMessage.Must().Be(HandlerFailureMessage);

      [PCT] public void the_handler_ran_once() => ExternalActions.Failures.Must().Be(1);
   }

   public class when_the_calls_deadline_passes_while_its_handler_runs : Given_an_endpoint_serving_non_transactional_typermedia_tommands
   {
      TessageOutcomeUnknownException _callerFailure = null!;
      bool _handlerReturnedBeforeTimeout;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var call = RemoteCaller.Navigator.PostAsync(new CancellableExternalActionTommand(), deadline: RemoteCallDeadline.Seconds(2));
         await ExternalActions.HandlerEntered.Task.WaitAsync(HandlerTimeout);
         _callerFailure = (await InvokingAsync(() => call.WaitAsync(HandlerTimeout)).Must().ThrowAsync<TessageOutcomeUnknownException>()).Which;
         _handlerReturnedBeforeTimeout = ExternalActions.HandlerReturned;
         //The handler's deadline is a little later than its caller's, by the time the call took to arrive: it is held until then.
         await ExternalActions.HandlerCancellationObserved.Task.WaitAsync(HandlerTimeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
         ExternalActions.ReleaseHandler();
      }

      [PCT] public void the_caller_gets_a_TessageOutcomeUnknownException_caused_by_a_TimeoutException() => _callerFailure.InnerException.Must().Satisfy(it => it is TimeoutException);

      [PCT] public void the_handlers_token_is_cancelled() => ExternalActions.HandlerCancellationObserved.Task.Status.Must().Be(TaskStatus.RanToCompletion);
      [PCT] public void the_handler_was_still_running_when_the_caller_got_it() => _handlerReturnedBeforeTimeout.Must().BeFalse();
   }

   public class when_its_handler_records_before_it_acts_through_the_independent_local_navigator : Given_an_endpoint_serving_non_transactional_typermedia_tommands
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await RemoteCaller.Navigator.PostAsync(new RecordedExternalActionTommand { Action = "remove a worktree" });
      }

      [PCT] public void the_record_is_committed_in_a_transaction_of_its_own() => ExternalActions.TransactionActiveByRecord.Must().Satisfy(it => it["remove a worktree"]);
      [PCT] public void the_action_is_taken_with_no_transaction_open() => ExternalActions.TransactionActiveByAction.Must().Satisfy(it => !it["remove a worktree"]);
   }

   sealed class ServingEndpoint : BestEffortEndpointDeclaration<ServingEndpoint>, IEndpointIdentity
   {
      public static string Name => nameof(ServingEndpoint);
      public static EndpointId Id { get; } = new(Guid.Parse("be78f36c-adde-46ff-9bbc-51ac6df018d3"));

      readonly OutsideWorld _outsideWorld;

      internal ServingEndpoint(OutsideWorld outsideWorld) => _outsideWorld = outsideWorld;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
        .RequireTessagingSpecificationTypeMappings()
        .Register(Singleton.For<OutsideWorld>().CreatedBy(() => _outsideWorld));

      protected override void RegisterNonTransactionalTypermediaTommandHandlers(INonTransactionalTypermediaTommandHandlerRegistrar handle) => handle
        .ForTommand<ExternalActionTommand, OutsideWorld, ExternalActionResult>(ActOutside)
        .ForTommand<ExternalActionVoidTommand, OutsideWorld>(ActWithoutResultAsync)
        .ForTommand<FailingExternalActionTommand, OutsideWorld>(Fail)
        .ForTommand<CancellableExternalActionTommand, OutsideWorld, ExternalActionResult>(ActUntilCancelledAsync)
        .ForTommand<RecordedExternalActionTommand, IIndependentLocalTypermediaNavigator, OutsideWorld>(RecordThenAct);

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
        .ForTommand<RecordExternalActionStartTommand, OutsideWorld>(Record);

      static ExternalActionResult ActOutside(ExternalActionTommand tommand, OutsideWorld outsideWorld, CancellationToken cancellationToken)
      {
         cancellationToken.ThrowIfCancellationRequested();
         return outsideWorld.PerformAction(tommand.Action);
      }

      static Task ActWithoutResultAsync(ExternalActionVoidTommand tommand, OutsideWorld outsideWorld)
      {
         outsideWorld.PerformAction(tommand.Action);
         return Task.CompletedTask;
      }

      static void Fail(FailingExternalActionTommand _, OutsideWorld outsideWorld) => outsideWorld.Fail();

      static Task<ExternalActionResult> ActUntilCancelledAsync(CancellableExternalActionTommand _, OutsideWorld outsideWorld, CancellationToken cancellationToken) =>
         outsideWorld.ActUntilCancelledAsync(cancellationToken);

      static void RecordThenAct(RecordedExternalActionTommand tommand, IIndependentLocalTypermediaNavigator navigator, OutsideWorld outsideWorld)
      {
         navigator.Execute(new RecordExternalActionStartTommand { Action = tommand.Action });
         outsideWorld.PerformAction(tommand.Action);
      }

      static void Record(RecordExternalActionStartTommand tommand, OutsideWorld outsideWorld) => outsideWorld.Record(tommand.Action);
   }

   ///<summary>What the handlers act on outside the database: it notes each action they take and each record they commit, with whether<br/>
   /// a transaction was open as they did, and holds the handler that acts until its call's token is cancelled.</summary>
   internal sealed class OutsideWorld
   {
      readonly ConcurrentDictionary<string, bool> _transactionActiveByAction = new();
      readonly ConcurrentDictionary<string, bool> _transactionActiveByRecord = new();
      readonly TaskCompletionSource _handlerRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
      int _failures;
      int _handlerReturned;

      internal IReadOnlyDictionary<string, bool> TransactionActiveByAction => _transactionActiveByAction;
      internal IReadOnlyDictionary<string, bool> TransactionActiveByRecord => _transactionActiveByRecord;
      internal TaskCompletionSource HandlerEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource HandlerCancellationObserved { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal bool HandlerReturned => Volatile.Read(ref _handlerReturned) == 1;
      internal int Failures => Volatile.Read(ref _failures);

      internal ExternalActionResult PerformAction(string action)
      {
         _transactionActiveByAction[action] = Transaction.Current != null;
         return new ExternalActionResult { Action = action };
      }

      internal void Record(string action) => _transactionActiveByRecord[action] = Transaction.Current != null;

      internal void Fail()
      {
         Interlocked.Increment(ref _failures);
         throw new InvalidOperationException(HandlerFailureMessage);
      }

      internal async Task<ExternalActionResult> ActUntilCancelledAsync(CancellationToken cancellationToken)
      {
         await using var observer = cancellationToken.Register(() => HandlerCancellationObserved.TrySetResult());
         HandlerEntered.TrySetResult();
         //The specification releases the handler itself, once it has seen what the caller got while the handler still ran.
         await _handlerRelease.Task.WaitAsync(HandlerTimeout, CancellationToken.None);
         Volatile.Write(ref _handlerReturned, 1);
         return new ExternalActionResult { Action = "acted until cancelled" };
      }

      internal void ReleaseHandler() => _handlerRelease.TrySetResult();
   }
}
