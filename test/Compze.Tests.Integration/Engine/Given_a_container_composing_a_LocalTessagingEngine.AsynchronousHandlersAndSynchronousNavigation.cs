using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Integration.InProcess;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Engine;

///<summary>The synchronous <c>Execute</c> of the local navigators, <see cref="ILocalTypermediaNavigatorSession"/> and<br/>
/// <see cref="IIndependentLocalTypermediaNavigator"/>, runs only handlers registered in their synchronous form: waiting for an<br/>
/// asynchronous one needs a free thread-pool thread, and stalls while the pool is busy. Meeting one registered in its asynchronous<br/>
/// form, it fails at once, before the handler runs, saying to call <c>ExecuteAsync</c>.</summary>
public partial class Given_a_container_composing_a_LocalTessagingEngine
{
   public class with_strictly_local_tuery_and_tommand_handlers_registered_in_their_asynchronous_forms : Given_a_container_composing_a_LocalTessagingEngine
   {
      int _handlerRuns;

      public with_strictly_local_tuery_and_tommand_handlers_registered_in_their_asynchronous_forms() =>
         ComposeContainerWithEngine(engine => engine.RegisterTypermediaHandlers(handle =>
         {
            handle.Tueries.ForTuery(async (MyStrictlyLocalGreetingTuery tuery) =>
            {
               _handlerRuns++;
               await Task.Yield();
               return new MyGreeting { Message = $"Hello {tuery.Name}!" };
            });
            handle.Tommands
                  .ForTommand(async (MyStrictlyLocalRegisterGreeterTommand _) =>
                   {
                      _handlerRuns++;
                      await Task.Yield();
                   })
                  .ForTommand(async (MyStrictlyLocalRegisterGreeterReturningTotalCountTommand _) =>
                   {
                      _handlerRuns++;
                      await Task.Yield();
                      return new RegisteredGreeterCount(1);
                   });
         }));

      void ExecuteTheTueryThroughTheNavigatorSession() =>
         Container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.Resolve<ILocalTypermediaNavigatorSession>().Execute(new MyStrictlyLocalGreetingTuery { Name = "World" }));

      void ExecuteTheTommandThroughTheNavigatorSession() =>
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<ILocalTypermediaNavigatorSession>().Execute(new MyStrictlyLocalRegisterGreeterTommand { Name = "Greta" }));

      void ExecuteTheTommandWithAResultThroughTheNavigatorSession() =>
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<ILocalTypermediaNavigatorSession>().Execute(new MyStrictlyLocalRegisterGreeterReturningTotalCountTommand { Name = "Greta" }));

      IIndependentLocalTypermediaNavigator IndependentNavigator => Container.RootResolver.Resolve<IIndependentLocalTypermediaNavigator>();

      static string RefusalOf(Action synchronousExecution) => Invoking(synchronousExecution).Must().Throw<InvalidOperationException>().Which.Message;

      static bool NamesTheTessageAndSaysToCallExecuteAsync<TTessage>(string refusal) =>
         refusal.Contains(typeof(TTessage).Name, StringComparison.Ordinal) && refusal.Contains(nameof(ILocalTypermediaNavigatorSession.ExecuteAsync), StringComparison.Ordinal);

      [PCT] public void the_navigator_sessions_synchronous_execution_of_the_tuery_fails_saying_to_call_ExecuteAsync() =>
         RefusalOf(ExecuteTheTueryThroughTheNavigatorSession).Must().Satisfy(NamesTheTessageAndSaysToCallExecuteAsync<MyStrictlyLocalGreetingTuery>);

      [PCT] public void the_navigator_sessions_synchronous_execution_of_the_tommand_fails_saying_to_call_ExecuteAsync() =>
         RefusalOf(ExecuteTheTommandThroughTheNavigatorSession).Must().Satisfy(NamesTheTessageAndSaysToCallExecuteAsync<MyStrictlyLocalRegisterGreeterTommand>);

      [PCT] public void the_navigator_sessions_synchronous_execution_of_the_tommand_with_a_result_fails_saying_to_call_ExecuteAsync() =>
         RefusalOf(ExecuteTheTommandWithAResultThroughTheNavigatorSession).Must().Satisfy(NamesTheTessageAndSaysToCallExecuteAsync<MyStrictlyLocalRegisterGreeterReturningTotalCountTommand>);

      [PCT] public void the_independent_navigators_synchronous_execution_of_the_tuery_fails_saying_to_call_ExecuteAsync() =>
         RefusalOf(() => IndependentNavigator.Execute(new MyStrictlyLocalGreetingTuery { Name = "World" })).Must().Satisfy(NamesTheTessageAndSaysToCallExecuteAsync<MyStrictlyLocalGreetingTuery>);

      [PCT] public void the_independent_navigators_synchronous_execution_of_the_tommand_fails_saying_to_call_ExecuteAsync() =>
         RefusalOf(() => IndependentNavigator.Execute(new MyStrictlyLocalRegisterGreeterTommand { Name = "Greta" })).Must().Satisfy(NamesTheTessageAndSaysToCallExecuteAsync<MyStrictlyLocalRegisterGreeterTommand>);

      [PCT] public void the_independent_navigators_synchronous_execution_of_the_tommand_with_a_result_fails_saying_to_call_ExecuteAsync() =>
         RefusalOf(() => IndependentNavigator.Execute(new MyStrictlyLocalRegisterGreeterReturningTotalCountTommand { Name = "Greta" })).Must().Satisfy(NamesTheTessageAndSaysToCallExecuteAsync<MyStrictlyLocalRegisterGreeterReturningTotalCountTommand>);

      public class after_each_synchronous_execution_through_the_navigator_session_is_refused : with_strictly_local_tuery_and_tommand_handlers_registered_in_their_asynchronous_forms
      {
         public after_each_synchronous_execution_through_the_navigator_session_is_refused()
         {
            Invoking(ExecuteTheTueryThroughTheNavigatorSession).Must().Throw<InvalidOperationException>();
            Invoking(ExecuteTheTommandThroughTheNavigatorSession).Must().Throw<InvalidOperationException>();
            Invoking(ExecuteTheTommandWithAResultThroughTheNavigatorSession).Must().Throw<InvalidOperationException>();
         }

         [PCT] public void no_handler_has_run() => _handlerRuns.Must().Be(0);
      }
   }
}
