using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithEveryThreadPoolThreadHeld;

///<summary>The remotable typermedia navigator, <see cref="IRemotableTypermediaNavigator"/>, of an endpoint calling the typermedia the<br/>
/// endpoint serves itself, which it executes through its loopback: each synchronous <c>Get</c> and <c>Post</c> runs while every thread-pool<br/>
/// thread is held (<see cref="EveryThreadPoolThreadHeld"/>). One that finishes needs no pool thread. One that waits for one stalls whenever<br/>
/// the pool is busy, as it is under load.</summary>
public abstract class The_remotable_typermedia_navigator_calling_its_own_endpoint : UniversalTestBase
{
   ///<summary>Far longer than <see cref="EveryThreadPoolThreadHeld.PatienceForACallThatNeedsNoPoolThread"/>, so that a call that never<br/>
   /// ends fails as late, not as answered.</summary>
   static readonly TimeSpan PatienceForTheCallToEnd = TimeSpan.FromSeconds(30);

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly BestEffortEndpoint _endpoint;
   readonly CancellationTokenSource _callersCancellation = new();
   private protected IRemotableTypermediaNavigator Navigator { get; private set; } = null!;

   protected The_remotable_typermedia_navigator_calling_its_own_endpoint() => _endpoint = _host.RegisterEndpoint(new EndpointDeclaration(this));

   private protected abstract void RegisterTueryHandlers(ITueryHandlerRegistrar handle);
   private protected abstract void RegisterTommandHandlers(ITypermediaTommandHandlerRegistrar handle);

   class EndpointDeclaration : BestEffortEndpointDeclaration<EndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "CallingItself";
      public static EndpointId Id => new(Guid.Parse("7F3AF017-1672-4C7F-9B54-F852B24C8F5C"));

      readonly The_remotable_typermedia_navigator_calling_its_own_endpoint _specification;

      internal EndpointDeclaration(The_remotable_typermedia_navigator_calling_its_own_endpoint specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => _specification.RegisterTueryHandlers(handle);

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => _specification.RegisterTommandHandlers(handle);
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      Navigator = _endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
   }

   protected override async Task DisposeAsyncInternal()
   {
      _callersCancellation.Dispose();
      await _host.DisposeAsync();
   }

   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class with_synchronous_handlers : The_remotable_typermedia_navigator_calling_its_own_endpoint
   {
      int _tommandsWithoutAResultHandled;

      private protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((TueryItServes _) => new Answer { Message = "the tuery's answer" })
         .ForTuery<TueryWhoseHandlerWaitsForItsCallToEnd, Answer>((_, scope) => AnswerOnceItsCallHasEnded(scope.Resolve<IRemoteTypermediaCall>()));

      private protected override void RegisterTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand((TommandWithAResultItServes _) => new Answer { Message = "the tommand's answer" })
         .ForTommand((TommandWithoutAResultItServes _) => Interlocked.Increment(ref _tommandsWithoutAResultHandled));

      ///<summary>Waits on the call's token, as a handler that gives up when its call ends does, and needs no pool thread to be woken:<br/>
      /// the loopback cancels it on a thread of its own.</summary>
      static Answer AnswerOnceItsCallHasEnded(IRemoteTypermediaCall call)
      {
         call.CancellationToken.WaitHandle.WaitOne(PatienceForTheCallToEnd);
         call.CancellationToken.ThrowIfCancellationRequested();
         return new Answer { Message = "the call did not end" };
      }

      int TommandsWithoutAResultHandledOnceASynchronousPostHasReturned()
      {
         EveryThreadPoolThreadHeld.Run(() => Navigator.Post(new TommandWithoutAResultItServes()));
         return Volatile.Read(ref _tommandsWithoutAResultHandled);
      }

      [PCT] public void a_synchronous_Get_returns_the_handlers_result() =>
         EveryThreadPoolThreadHeld.Run(() => Navigator.Get(new TueryItServes())).Message.Must().Be("the tuery's answer");

      [PCT] public void a_synchronous_Post_of_a_tommand_with_a_result_returns_the_handlers_result() =>
         EveryThreadPoolThreadHeld.Run(() => Navigator.Post(new TommandWithAResultItServes())).Message.Must().Be("the tommand's answer");

      [PCT] public void a_synchronous_Post_of_a_tommand_without_a_result_returns_once_the_handler_has_run() =>
         TommandsWithoutAResultHandledOnceASynchronousPostHasReturned().Must().Be(1);

      [PCT] public void a_synchronous_Get_whose_deadline_passes_while_its_handler_waits_for_the_call_to_end_throws_TessageOutcomeUnknownException() =>
         Invoking(() => EveryThreadPoolThreadHeld.Run(() => Navigator.Get(new TueryWhoseHandlerWaitsForItsCallToEnd(), deadline: RemoteCallDeadline.Seconds(1))))
           .Must().Throw<TessageOutcomeUnknownException>();

      [PCT] public void a_synchronous_Get_its_caller_cancels_while_its_handler_waits_for_the_call_to_end_throws_RemoteCallCanceledException_saying_it_may_have_executed() =>
         Invoking(() => EveryThreadPoolThreadHeld.Run(() =>
                                                      {
                                                         CancelTheCallersTokenFromAnotherThreadAfter(TimeSpan.FromSeconds(1));
                                                         return Navigator.Get(new TueryWhoseHandlerWaitsForItsCallToEnd(), _callersCancellation.Token);
                                                      }))
           .Must().Throw<RemoteCallCanceledException>()
           .Which.MayHaveExecuted.Must().BeTrue();

      ///<summary>A caller's cancel comes from a thread of its own: a timer, such as <see cref="CancellationTokenSource.CancelAfter(TimeSpan)"/>'s,<br/>
      /// would run on the held pool, and never.</summary>
      void CancelTheCallersTokenFromAnotherThreadAfter(TimeSpan delay) =>
         new Thread(() =>
         {
            Thread.Sleep(delay);
            _callersCancellation.Cancel();
         }) { IsBackground = true, Name = "The caller's cancel" }.Start();
   }

   ///<summary>Each handler is registered in its asynchronous form, so each synchronous call refuses it at once, before it runs, saying<br/>
   /// to call <c>GetAsync</c> or <c>PostAsync</c>.</summary>
   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class with_handlers_registered_in_their_asynchronous_forms : The_remotable_typermedia_navigator_calling_its_own_endpoint
   {
      private protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery(async (TueryItServes _) =>
          {
             await Task.Yield();
             return new Answer { Message = "the tuery's answer" };
          });

      private protected override void RegisterTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand(async (TommandWithAResultItServes _) =>
          {
             await Task.Yield();
             return new Answer { Message = "the tommand's answer" };
          })
         .ForTommand(async (TommandWithoutAResultItServes _) => await Task.Yield());

      static string RefusalOf(Action synchronousCall) =>
         EveryThreadPoolThreadHeld.Run(() => Invoking(synchronousCall).Must().Throw<InvalidOperationException>().Which.Message);

      [PCT] public void a_synchronous_Get_fails_saying_to_call_GetAsync() =>
         RefusalOf(() => Navigator.Get(new TueryItServes())).Must().Contain(nameof(IRemotableTypermediaNavigator.GetAsync));

      [PCT] public void a_synchronous_Post_of_a_tommand_with_a_result_fails_saying_to_call_PostAsync() =>
         RefusalOf(() => Navigator.Post(new TommandWithAResultItServes())).Must().Contain(nameof(IRemotableTypermediaNavigator.PostAsync));

      [PCT] public void a_synchronous_Post_of_a_tommand_without_a_result_fails_saying_to_call_PostAsync() =>
         RefusalOf(() => Navigator.Post(new TommandWithoutAResultItServes())).Must().Contain(nameof(IRemotableTypermediaNavigator.PostAsync));
   }

   protected internal class Answer
   {
      public string Message { get; set; } = "";
   }

   protected internal class TueryItServes : Remotable.NonTransactional.Tueries.Tuery<Answer>;

   protected internal class TueryWhoseHandlerWaitsForItsCallToEnd : Remotable.NonTransactional.Tueries.Tuery<Answer>;

   protected internal class TommandWithAResultItServes : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<Answer>;

   protected internal class TommandWithoutAResultItServes : Remotable.AtMostOnce.AtMostOnceTypermediaTommand;
}
