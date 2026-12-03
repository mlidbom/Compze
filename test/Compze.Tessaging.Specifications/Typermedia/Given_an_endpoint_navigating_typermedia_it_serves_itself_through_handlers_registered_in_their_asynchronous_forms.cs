using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary>The synchronous <c>Get</c> and <c>Post</c> of <see cref="IRemotableTypermediaNavigator"/>, of a type the endpoint serves itself,<br/>
/// run the handler on the calling thread, and so only a handler registered in its synchronous form: waiting for an asynchronous one<br/>
/// needs a free thread-pool thread, and stalls while the pool is busy. Meeting one registered in its asynchronous form, they fail at<br/>
/// once, before the handler runs, saying to call <c>GetAsync</c> or <c>PostAsync</c>.</summary>
public class Given_an_endpoint_navigating_typermedia_it_serves_itself_through_handlers_registered_in_their_asynchronous_forms : UniversalTestBase
{
   readonly TestingEndpointHost _host;
   readonly BestEffortEndpoint _endpoint;
   readonly HandlerRuns _handlerRuns = new();
   IRemotableTypermediaNavigator _navigator = null!;

   public Given_an_endpoint_navigating_typermedia_it_serves_itself_through_handlers_registered_in_their_asynchronous_forms()
   {
      _host = CurrentTestsEndpointHost.Create();
      _endpoint = _host.RegisterEndpoint(new EndpointDeclaration(_handlerRuns));
   }

   sealed class HandlerRuns
   {
      int _count;
      internal int Count => Volatile.Read(ref _count);
      internal void Add() => Interlocked.Increment(ref _count);
   }

   class EndpointDeclaration : BestEffortEndpointDeclaration<EndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "ServingAsynchronously";
      public static EndpointId Id => new(Guid.Parse("6B1E94D2-3C57-4A08-9F2D-E7A54C18B093"));

      readonly HandlerRuns _handlerRuns;

      internal EndpointDeclaration(HandlerRuns handlerRuns) => _handlerRuns = handlerRuns;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery(async (TheAnswerTuery _) =>
          {
             _handlerRuns.Add();
             await Task.Yield();
             return new NumberResource { Value = 42 };
          });

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand(async (RememberNumberTommand tommand) =>
          {
             _handlerRuns.Add();
             await Task.Yield();
             return new NumberResource { Value = tommand.Number };
          })
         .ForTommand(async (RememberNumberWithoutAnsweringTommand _) =>
          {
             _handlerRuns.Add();
             await Task.Yield();
          });
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync().caf();
      _navigator = _endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync().caf();

   void GetTheTuerySynchronously() => _navigator.Get(new TheAnswerTuery());

   void PostTheTommandWithAResultSynchronously() => _navigator.Post(RememberNumberTommand.Create(7));

   void PostTheTommandWithoutAResultSynchronously() => _navigator.Post(RememberNumberWithoutAnsweringTommand.Create(7));

   static string RefusalOf(Action synchronousCall) => Invoking(synchronousCall).Must().Throw<InvalidOperationException>().Which.Message;

   static bool NamesTheTessageAndSaysToCall<TTessage>(string refusal, string asynchronousForm) =>
      refusal.Contains(typeof(TTessage).Name, StringComparison.Ordinal) && refusal.Contains(asynchronousForm, StringComparison.Ordinal);

   [PCT] public void getting_the_tuery_synchronously_fails_saying_to_call_GetAsync() =>
      RefusalOf(GetTheTuerySynchronously).Must().Satisfy(it => NamesTheTessageAndSaysToCall<TheAnswerTuery>(it, nameof(IRemotableTypermediaNavigator.GetAsync)));

   [PCT] public void posting_the_tommand_with_a_result_synchronously_fails_saying_to_call_PostAsync() =>
      RefusalOf(PostTheTommandWithAResultSynchronously).Must().Satisfy(it => NamesTheTessageAndSaysToCall<RememberNumberTommand>(it, nameof(IRemotableTypermediaNavigator.PostAsync)));

   [PCT] public void posting_the_tommand_without_a_result_synchronously_fails_saying_to_call_PostAsync() =>
      RefusalOf(PostTheTommandWithoutAResultSynchronously).Must().Satisfy(it => NamesTheTessageAndSaysToCall<RememberNumberWithoutAnsweringTommand>(it, nameof(IRemotableTypermediaNavigator.PostAsync)));

   public class after_each_synchronous_call_is_refused : Given_an_endpoint_navigating_typermedia_it_serves_itself_through_handlers_registered_in_their_asynchronous_forms
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         Invoking(GetTheTuerySynchronously).Must().Throw<InvalidOperationException>();
         Invoking(PostTheTommandWithAResultSynchronously).Must().Throw<InvalidOperationException>();
         Invoking(PostTheTommandWithoutAResultSynchronously).Must().Throw<InvalidOperationException>();
      }

      [PCT] public void no_handler_has_run() => _handlerRuns.Count.Must().Be(0);
   }
}
