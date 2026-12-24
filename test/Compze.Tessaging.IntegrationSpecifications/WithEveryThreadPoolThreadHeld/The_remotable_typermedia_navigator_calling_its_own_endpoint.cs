using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.WithEveryThreadPoolThreadHeld;

///<summary>The remotable typermedia navigator, <see cref="IRemotableTypermediaNavigator"/>, of an endpoint calling the typermedia the<br/>
/// endpoint serves itself, which it executes through its loopback: each synchronous <c>Get</c> and <c>Post</c> runs while every thread-pool<br/>
/// thread is held (<see cref="EveryThreadPoolThreadHeld"/>). One that finishes needs no pool thread. One that waits for one stalls whenever<br/>
/// the pool is busy, as it is under load.</summary>
public abstract class The_remotable_typermedia_navigator_calling_its_own_endpoint : UniversalTestBase
{
   ///<summary>Far longer than <see cref="EveryThreadPoolThreadHeld.CallCompletionTimeout"/>, so that a call that never<br/>
   /// ends exceeds the specification's timeout before the handler returns.</summary>
   static readonly TimeSpan CallCompletionTimeout = TimeSpan.FromSeconds(30);

   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly BestEffortEndpoint _endpoint;
   readonly CancellationTokenSource _callerCancellation = new();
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

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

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
      _callerCancellation.Dispose();
      await _host.DisposeAsync();
   }

   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class with_synchronous_handlers : The_remotable_typermedia_navigator_calling_its_own_endpoint
   {
      int _handledVoidTommandCount;

      private protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery((LoopbackTuery _) => new LoopbackResult { Message = "the tuery's answer" })
         .ForTuery<WaitForCallCancellationTuery, LoopbackResult>((_, scope) => WaitForCallCancellation(scope.Resolve<IRemoteTypermediaCall>()));

      private protected override void RegisterTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand((LoopbackResultTommand _) => new LoopbackResult { Message = "the tommand's answer" })
         .ForTommand((LoopbackVoidTommand _) => Interlocked.Increment(ref _handledVoidTommandCount));

      ///<summary>Waits on the call's token, as a handler that gives up when its call ends does, and needs no pool thread to be woken:<br/>
      /// the loopback cancels it on a thread of its own.</summary>
      static LoopbackResult WaitForCallCancellation(IRemoteTypermediaCall call)
      {
         call.CancellationToken.WaitHandle.WaitOne(CallCompletionTimeout);
         call.CancellationToken.ThrowIfCancellationRequested();
         return new LoopbackResult { Message = "the call did not end" };
      }

      int PostSynchronouslyAndCountHandledVoidTommands()
      {
         EveryThreadPoolThreadHeld.Run(() => Navigator.Post(new LoopbackVoidTommand()));
         return Volatile.Read(ref _handledVoidTommandCount);
      }

      [PCT] public void a_synchronous_Get_returns_the_handlers_result() =>
         EveryThreadPoolThreadHeld.Run(() => Navigator.Get(new LoopbackTuery())).Message.Must().Be("the tuery's answer");

      [PCT] public void a_synchronous_Post_of_a_tommand_with_a_result_returns_the_handlers_result() =>
         EveryThreadPoolThreadHeld.Run(() => Navigator.Post(new LoopbackResultTommand())).Message.Must().Be("the tommand's answer");

      [PCT] public void a_synchronous_Post_of_a_tommand_without_a_result_returns_once_the_handler_has_run() =>
         PostSynchronouslyAndCountHandledVoidTommands().Must().Be(1);

      [PCT] public void a_synchronous_Get_whose_deadline_passes_while_its_handler_waits_for_the_call_to_end_throws_TessageOutcomeUnknownException() =>
         Invoking(() => EveryThreadPoolThreadHeld.Run(() => Navigator.Get(new WaitForCallCancellationTuery(), deadline: RemoteCallDeadline.Seconds(1))))
           .Must().Throw<TessageOutcomeUnknownException>();

      [PCT] public void a_synchronous_Get_its_caller_cancels_while_its_handler_waits_for_the_call_to_end_throws_RemoteCallCanceledException_saying_it_may_have_executed() =>
         Invoking(() => EveryThreadPoolThreadHeld.Run(() =>
                                                      {
                                                         ScheduleCallerCancellationOnDedicatedThread(TimeSpan.FromSeconds(1));
                                                         return Navigator.Get(new WaitForCallCancellationTuery(), _callerCancellation.Token);
                                                      }))
           .Must().Throw<RemoteCallCanceledException>()
           .Which.MayHaveExecuted.Must().BeTrue();

      ///<summary>A dedicated thread cancels the caller's token: a timer, such as <see cref="CancellationTokenSource.CancelAfter(TimeSpan)"/>'s,<br/>
      /// would run on the held pool, and never.</summary>
      void ScheduleCallerCancellationOnDedicatedThread(TimeSpan delay) =>
         new Thread(() =>
         {
            Thread.Sleep(delay);
            _callerCancellation.Cancel();
         }) { IsBackground = true, Name = "The caller's cancel" }.Start();
   }

   ///<summary>Each handler is registered in its asynchronous form, so each synchronous call rejects it at once, before it runs, saying<br/>
   /// to call <c>GetAsync</c> or <c>PostAsync</c>.</summary>
   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class with_handlers_registered_in_their_asynchronous_forms : The_remotable_typermedia_navigator_calling_its_own_endpoint
   {
      private protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery(async (LoopbackTuery _) =>
          {
             await Task.Yield();
             return new LoopbackResult { Message = "the tuery's answer" };
          });

      private protected override void RegisterTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand(async (LoopbackResultTommand _) =>
          {
             await Task.Yield();
             return new LoopbackResult { Message = "the tommand's answer" };
          })
         .ForTommand(async (LoopbackVoidTommand _) => await Task.Yield());

      static string GetRejectionMessage(Action synchronousCall) =>
         EveryThreadPoolThreadHeld.Run(() => Invoking(synchronousCall).Must().Throw<InvalidOperationException>().Which.Message);

      [PCT] public void a_synchronous_Get_fails_saying_to_call_GetAsync() =>
         GetRejectionMessage(() => Navigator.Get(new LoopbackTuery())).Must().Contain(nameof(IRemotableTypermediaNavigator.GetAsync));

      [PCT] public void a_synchronous_Post_of_a_tommand_with_a_result_fails_saying_to_call_PostAsync() =>
         GetRejectionMessage(() => Navigator.Post(new LoopbackResultTommand())).Must().Contain(nameof(IRemotableTypermediaNavigator.PostAsync));

      [PCT] public void a_synchronous_Post_of_a_tommand_without_a_result_fails_saying_to_call_PostAsync() =>
         GetRejectionMessage(() => Navigator.Post(new LoopbackVoidTommand())).Must().Contain(nameof(IRemotableTypermediaNavigator.PostAsync));
   }

   protected internal class LoopbackResult
   {
      public string Message { get; set; } = "";
   }

   protected internal class LoopbackTuery : Remotable.NonTransactional.Tueries.Tuery<LoopbackResult>;

   protected internal class WaitForCallCancellationTuery : Remotable.NonTransactional.Tueries.Tuery<LoopbackResult>;

   protected internal class LoopbackResultTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand<LoopbackResult>;

   protected internal class LoopbackVoidTommand : Remotable.AtMostOnce.AtMostOnceTypermediaTommand;
}
