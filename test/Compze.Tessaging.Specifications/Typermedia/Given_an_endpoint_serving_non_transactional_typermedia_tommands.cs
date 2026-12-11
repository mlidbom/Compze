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
/// transaction or unit of work, as a tuery's do: each answers its caller when it returns, its failure reaches its caller, and it<br/>
/// runs once for each post. The handlers are domain methods that take their dependencies, and the call's token, as parameters.</summary>
public class Given_an_endpoint_serving_non_transactional_typermedia_tommands : UniversalTestBase
{
   const string TheFailingHandlersMessage = "4C1E9B27 the handler failed outside the database";
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   BestEffortEndpoint _endpoint = null!;

   OutsideWorld TheOutsideWorld { get; } = new();
   TypermediaClient RemoteCaller { get; set; } = null!;
   IRemotableTypermediaNavigator NavigatorOfTheServingEndpoint { get; set; } = null!;

   protected override async Task InitializeAsyncInternal()
   {
      _endpoint = _host.RegisterEndpoint(new ServingEndpoint(TheOutsideWorld));
      await _host.StartAsync();
      RemoteCaller = await CurrentTestsTypermediaClient.ConnectToAsync(_endpoint.Address!, registrar => registrar.RequireTessagingSpecificationTypeMappings());
      NavigatorOfTheServingEndpoint = _endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
   }

   protected override async Task DisposeAsyncInternal()
   {
      TheOutsideWorld.ReleaseTheHandlerActingUntilCancelled();
      await RemoteCaller.DisposeAsync();
      await _host.DisposeAsync();
   }

   public class when_a_remote_caller_posts_one_whose_handler_answers : Given_an_endpoint_serving_non_transactional_typermedia_tommands
   {
      OutsideActionAnswer _answer = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _answer = await RemoteCaller.Navigator.PostAsync(new ActOutsideTheDatabase { Action = "start a process" });
      }

      [PCT] public void the_caller_gets_the_handlers_answer() => _answer.Action.Must().Be("start a process");
      [PCT] public void the_handler_took_the_action_with_no_transaction_open() => TheOutsideWorld.WhetherATransactionWasOpenWhenEachActionWasTaken.Must().Satisfy(it => !it["start a process"]);
   }

   public class when_the_serving_endpoint_posts_one_to_itself_synchronously : Given_an_endpoint_serving_non_transactional_typermedia_tommands
   {
      OutsideActionAnswer _answer = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _answer = PostSynchronously(new ActOutsideTheDatabase { Action = "run git" });
      }

      ///<summary>Posts <paramref name="tommand"/> with the synchronous <see cref="IRemotableTypermediaNavigator.Post{TResult}"/> of the endpoint<br/>
      /// that serves it, which runs the handler on the calling thread.</summary>
      OutsideActionAnswer PostSynchronously(ActOutsideTheDatabase tommand) => NavigatorOfTheServingEndpoint.Post(tommand);

      [PCT] public void the_caller_gets_the_handlers_answer() => _answer.Action.Must().Be("run git");
      [PCT] public void the_handler_took_the_action_with_no_transaction_open() => TheOutsideWorld.WhetherATransactionWasOpenWhenEachActionWasTaken.Must().Satisfy(it => !it["run git"]);
   }

   public class when_a_remote_caller_posts_one_whose_handler_answers_nothing : Given_an_endpoint_serving_non_transactional_typermedia_tommands
   {
      IReadOnlyCollection<string> _actionsTakenWhenTheCallReturned = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await RemoteCaller.Navigator.PostAsync(new ActOutsideTheDatabaseWithoutAnswering { Action = "type into an aigent" });
         _actionsTakenWhenTheCallReturned = [..TheOutsideWorld.WhetherATransactionWasOpenWhenEachActionWasTaken.Keys];
      }

      [PCT] public void the_handler_had_taken_the_action_when_the_call_returned() => _actionsTakenWhenTheCallReturned.Must().Contain("type into an aigent");
   }

   public class when_its_handler_throws : Given_an_endpoint_serving_non_transactional_typermedia_tommands
   {
      TessageHandlerFailedException _whatTheCallerGot = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _whatTheCallerGot = (await InvokingAsync(() => RemoteCaller.Navigator.PostAsync(new FailOutsideTheDatabase())).Must().ThrowAsync<TessageHandlerFailedException>()).Which;
      }

      [PCT] public void the_caller_gets_a_TessageHandlerFailedException_holding_the_handlers_message() => _whatTheCallerGot.Message.Must().Contain(TheFailingHandlersMessage);

      [PCT] public void the_handler_ran_once() => TheOutsideWorld.Failures.Must().Be(1);
   }

   public class when_the_calls_deadline_passes_while_its_handler_runs : Given_an_endpoint_serving_non_transactional_typermedia_tommands
   {
      TessageOutcomeUnknownException _whatTheCallerGot = null!;
      bool _theHandlerHadReturnedWhenTheCallerGotIt;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var call = RemoteCaller.Navigator.PostAsync(new ActOutsideTheDatabaseUntilCancelled(), deadline: RemoteCallDeadline.Seconds(2));
         await TheOutsideWorld.TheHandlerActingUntilCancelledEntered.Task.WaitAsync(Patience);
         _whatTheCallerGot = (await InvokingAsync(() => call.WaitAsync(Patience)).Must().ThrowAsync<TessageOutcomeUnknownException>()).Which;
         _theHandlerHadReturnedWhenTheCallerGotIt = TheOutsideWorld.TheHandlerActingUntilCancelledReturned;
         //The handler's deadline is a little later than its caller's, by the time the call took to arrive: it is held until then.
         await TheOutsideWorld.TheHandlerActingUntilCancelledSawItsTokenCancelled.Task.WaitAsync(Patience).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
         TheOutsideWorld.ReleaseTheHandlerActingUntilCancelled();
      }

      [PCT] public void the_caller_gets_a_TessageOutcomeUnknownException_caused_by_a_TimeoutException() => _whatTheCallerGot.InnerException.Must().Satisfy(it => it is TimeoutException);

      [PCT] public void the_handlers_token_is_cancelled() => TheOutsideWorld.TheHandlerActingUntilCancelledSawItsTokenCancelled.Task.Status.Must().Be(TaskStatus.RanToCompletion);
      [PCT] public void the_handler_was_still_running_when_the_caller_got_it() => _theHandlerHadReturnedWhenTheCallerGotIt.Must().BeFalse();
   }

   public class when_its_handler_records_before_it_acts_through_the_independent_local_navigator : Given_an_endpoint_serving_non_transactional_typermedia_tommands
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await RemoteCaller.Navigator.PostAsync(new RecordThenActOutsideTheDatabase { Action = "remove a worktree" });
      }

      [PCT] public void the_record_is_committed_in_a_transaction_of_its_own() => TheOutsideWorld.WhetherATransactionWasOpenWhenEachRecordWasCommitted.Must().Satisfy(it => it["remove a worktree"]);
      [PCT] public void the_action_is_taken_with_no_transaction_open() => TheOutsideWorld.WhetherATransactionWasOpenWhenEachActionWasTaken.Must().Satisfy(it => !it["remove a worktree"]);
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
        .ForTommand<ActOutsideTheDatabase, OutsideWorld, OutsideActionAnswer>(ActOutside)
        .ForTommand<ActOutsideTheDatabaseWithoutAnswering, OutsideWorld>(ActWithoutAnsweringAsync)
        .ForTommand<FailOutsideTheDatabase, OutsideWorld>(Fail)
        .ForTommand<ActOutsideTheDatabaseUntilCancelled, OutsideWorld, OutsideActionAnswer>(ActUntilCancelledAsync)
        .ForTommand<RecordThenActOutsideTheDatabase, IIndependentLocalTypermediaNavigator, OutsideWorld>(RecordThenAct);

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
        .ForTommand<RecordThatAnOutsideActionBegins, OutsideWorld>(Record);

      static OutsideActionAnswer ActOutside(ActOutsideTheDatabase tommand, OutsideWorld outsideWorld, CancellationToken cancellationToken)
      {
         cancellationToken.ThrowIfCancellationRequested();
         return outsideWorld.Take(tommand.Action);
      }

      static Task ActWithoutAnsweringAsync(ActOutsideTheDatabaseWithoutAnswering tommand, OutsideWorld outsideWorld)
      {
         outsideWorld.Take(tommand.Action);
         return Task.CompletedTask;
      }

      static void Fail(FailOutsideTheDatabase _, OutsideWorld outsideWorld) => outsideWorld.Fail();

      static Task<OutsideActionAnswer> ActUntilCancelledAsync(ActOutsideTheDatabaseUntilCancelled _, OutsideWorld outsideWorld, CancellationToken cancellationToken) =>
         outsideWorld.ActUntilCancelledAsync(cancellationToken);

      static void RecordThenAct(RecordThenActOutsideTheDatabase tommand, IIndependentLocalTypermediaNavigator navigator, OutsideWorld outsideWorld)
      {
         navigator.Execute(new RecordThatAnOutsideActionBegins { Action = tommand.Action });
         outsideWorld.Take(tommand.Action);
      }

      static void Record(RecordThatAnOutsideActionBegins tommand, OutsideWorld outsideWorld) => outsideWorld.Record(tommand.Action);
   }

   ///<summary>What the handlers act on outside the database: it notes each action they take and each record they commit, with whether<br/>
   /// a transaction was open as they did, and holds the handler that acts until its call's token is cancelled.</summary>
   internal sealed class OutsideWorld
   {
      readonly ConcurrentDictionary<string, bool> _whetherATransactionWasOpenWhenEachActionWasTaken = new();
      readonly ConcurrentDictionary<string, bool> _whetherATransactionWasOpenWhenEachRecordWasCommitted = new();
      readonly TaskCompletionSource _releaseOfTheHandlerActingUntilCancelled = new(TaskCreationOptions.RunContinuationsAsynchronously);
      int _failures;
      int _theHandlerActingUntilCancelledReturned;

      internal IReadOnlyDictionary<string, bool> WhetherATransactionWasOpenWhenEachActionWasTaken => _whetherATransactionWasOpenWhenEachActionWasTaken;
      internal IReadOnlyDictionary<string, bool> WhetherATransactionWasOpenWhenEachRecordWasCommitted => _whetherATransactionWasOpenWhenEachRecordWasCommitted;
      internal TaskCompletionSource TheHandlerActingUntilCancelledEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource TheHandlerActingUntilCancelledSawItsTokenCancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal bool TheHandlerActingUntilCancelledReturned => Volatile.Read(ref _theHandlerActingUntilCancelledReturned) == 1;
      internal int Failures => Volatile.Read(ref _failures);

      internal OutsideActionAnswer Take(string action)
      {
         _whetherATransactionWasOpenWhenEachActionWasTaken[action] = Transaction.Current != null;
         return new OutsideActionAnswer { Action = action };
      }

      internal void Record(string action) => _whetherATransactionWasOpenWhenEachRecordWasCommitted[action] = Transaction.Current != null;

      internal void Fail()
      {
         Interlocked.Increment(ref _failures);
         throw new InvalidOperationException(TheFailingHandlersMessage);
      }

      internal async Task<OutsideActionAnswer> ActUntilCancelledAsync(CancellationToken cancellationToken)
      {
         await using var observer = cancellationToken.Register(() => TheHandlerActingUntilCancelledSawItsTokenCancelled.TrySetResult());
         TheHandlerActingUntilCancelledEntered.TrySetResult();
         //The specification releases the handler itself, once it has seen what the caller got while the handler still ran.
         await _releaseOfTheHandlerActingUntilCancelled.Task.WaitAsync(Patience, CancellationToken.None);
         Volatile.Write(ref _theHandlerActingUntilCancelledReturned, 1);
         return new OutsideActionAnswer { Action = "acted until cancelled" };
      }

      internal void ReleaseTheHandlerActingUntilCancelled() => _releaseOfTheHandlerActingUntilCancelled.TrySetResult();
   }
}
