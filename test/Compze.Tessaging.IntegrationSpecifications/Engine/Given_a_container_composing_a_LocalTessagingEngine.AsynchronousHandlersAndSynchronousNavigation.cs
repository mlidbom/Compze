using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.IntegrationSpecifications.InProcess;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.Engine;

///<summary>The synchronous <c>Execute</c> of the local navigators, <see cref="ILocalTypermediaNavigatorSession"/> and<br/>
/// <see cref="IIndependentLocalTypermediaNavigator"/>, runs only handlers registered in their synchronous form: waiting for an<br/>
/// asynchronous one needs a free thread-pool thread, and stalls while the pool is busy. On encountering a handler registered in its asynchronous<br/>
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

      void ExecuteScopedTuery() =>
         Container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.Resolve<ILocalTypermediaNavigatorSession>().Execute(new MyStrictlyLocalGreetingTuery { Name = "World" }));

      void ExecuteScopedVoidTommand() =>
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<ILocalTypermediaNavigatorSession>().Execute(new MyStrictlyLocalRegisterGreeterTommand { Name = "Greta" }));

      void ExecuteScopedResultTommand() =>
         Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<ILocalTypermediaNavigatorSession>().Execute(new MyStrictlyLocalRegisterGreeterReturningTotalCountTommand { Name = "Greta" }));

      IIndependentLocalTypermediaNavigator IndependentNavigator => Container.RootResolver.Resolve<IIndependentLocalTypermediaNavigator>();

      static string GetRejectionMessage(Action synchronousExecution) => Invoking(synchronousExecution).Must().Throw<InvalidOperationException>().Which.Message;

      static bool IsTessageRejectionWithAsyncGuidance<TTessage>(string rejection) =>
         rejection.Contains(typeof(TTessage).Name, StringComparison.Ordinal) && rejection.Contains(nameof(ILocalTypermediaNavigatorSession.ExecuteAsync), StringComparison.Ordinal);

      [PCT] public void the_navigator_sessions_synchronous_execution_of_the_tuery_fails_saying_to_call_ExecuteAsync() =>
         GetRejectionMessage(ExecuteScopedTuery).Must().Satisfy(IsTessageRejectionWithAsyncGuidance<MyStrictlyLocalGreetingTuery>);

      [PCT] public void the_navigator_sessions_synchronous_execution_of_the_tommand_fails_saying_to_call_ExecuteAsync() =>
         GetRejectionMessage(ExecuteScopedVoidTommand).Must().Satisfy(IsTessageRejectionWithAsyncGuidance<MyStrictlyLocalRegisterGreeterTommand>);

      [PCT] public void the_navigator_sessions_synchronous_execution_of_the_tommand_with_a_result_fails_saying_to_call_ExecuteAsync() =>
         GetRejectionMessage(ExecuteScopedResultTommand).Must().Satisfy(IsTessageRejectionWithAsyncGuidance<MyStrictlyLocalRegisterGreeterReturningTotalCountTommand>);

      [PCT] public void the_independent_navigators_synchronous_execution_of_the_tuery_fails_saying_to_call_ExecuteAsync() =>
         GetRejectionMessage(() => IndependentNavigator.Execute(new MyStrictlyLocalGreetingTuery { Name = "World" })).Must().Satisfy(IsTessageRejectionWithAsyncGuidance<MyStrictlyLocalGreetingTuery>);

      [PCT] public void the_independent_navigators_synchronous_execution_of_the_tommand_fails_saying_to_call_ExecuteAsync() =>
         GetRejectionMessage(() => IndependentNavigator.Execute(new MyStrictlyLocalRegisterGreeterTommand { Name = "Greta" })).Must().Satisfy(IsTessageRejectionWithAsyncGuidance<MyStrictlyLocalRegisterGreeterTommand>);

      [PCT] public void the_independent_navigators_synchronous_execution_of_the_tommand_with_a_result_fails_saying_to_call_ExecuteAsync() =>
         GetRejectionMessage(() => IndependentNavigator.Execute(new MyStrictlyLocalRegisterGreeterReturningTotalCountTommand { Name = "Greta" })).Must().Satisfy(IsTessageRejectionWithAsyncGuidance<MyStrictlyLocalRegisterGreeterReturningTotalCountTommand>);

      public class after_each_synchronous_execution_through_the_navigator_session_is_rejected : with_strictly_local_tuery_and_tommand_handlers_registered_in_their_asynchronous_forms
      {
         public after_each_synchronous_execution_through_the_navigator_session_is_rejected()
         {
            Invoking(ExecuteScopedTuery).Must().Throw<InvalidOperationException>();
            Invoking(ExecuteScopedVoidTommand).Must().Throw<InvalidOperationException>();
            Invoking(ExecuteScopedResultTommand).Must().Throw<InvalidOperationException>();
         }

         [PCT] public void no_handler_has_run() => _handlerRuns.Must().Be(0);
      }
   }
}
