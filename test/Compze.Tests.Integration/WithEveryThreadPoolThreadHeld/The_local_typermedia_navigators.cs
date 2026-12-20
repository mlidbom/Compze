using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Engine;
using Compze.Tests.Integration.InProcess;
using Xunit;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithEveryThreadPoolThreadHeld;

///<summary>The local typermedia navigators, <see cref="ILocalTypermediaNavigatorSession"/> and <see cref="IIndependentLocalTypermediaNavigator"/>,<br/>
/// of a container composing a LocalTessagingEngine: each synchronous tuery and tommand runs while every thread-pool thread is held<br/>
/// (<see cref="EveryThreadPoolThreadHeld"/>). One that finishes needs no pool thread. One that waits for one stalls whenever the pool<br/>
/// is busy, as it is under load.</summary>
public class The_local_typermedia_navigators : Given_a_container_composing_a_LocalTessagingEngine
{
   readonly List<string> _registeredGreeters = [];

   RegisteredGreeterCount RegisterAGreeter(MyStrictlyLocalRegisterGreeterReturningTotalCountTommand tommand)
   {
      _registeredGreeters.Add(tommand.Name);
      return new RegisteredGreeterCount(_registeredGreeters.Count);
   }

   string GreetingASynchronousTueryThroughTheNavigatorSessionReturns() =>
      EveryThreadPoolThreadHeld.Run(() => Container.ScopeFactory.ExecuteInIsolatedScope(scope => scope.Resolve<ILocalTypermediaNavigatorSession>().Execute(new MyStrictlyLocalGreetingTuery { Name = "World" }).Message));

   int GreeterCountASynchronousTommandThroughTheNavigatorSessionReturns() =>
      EveryThreadPoolThreadHeld.Run(() => Container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<ILocalTypermediaNavigatorSession>().Execute(new MyStrictlyLocalRegisterGreeterReturningTotalCountTommand { Name = "Greta" }).Value));

   string GreetingASynchronousTueryThroughTheIndependentNavigatorReturns() =>
      EveryThreadPoolThreadHeld.Run(() => Container.RootResolver.Resolve<IIndependentLocalTypermediaNavigator>().Execute(new MyStrictlyLocalGreetingTuery { Name = "World" }).Message);

   int GreeterCountASynchronousTommandThroughTheIndependentNavigatorReturns() =>
      EveryThreadPoolThreadHeld.Run(() => Container.RootResolver.Resolve<IIndependentLocalTypermediaNavigator>().Execute(new MyStrictlyLocalRegisterGreeterReturningTotalCountTommand { Name = "Greta" }).Value);

   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class with_synchronous_handlers : The_local_typermedia_navigators
   {
      public with_synchronous_handlers() =>
         ComposeContainerWithEngine(engine => engine.RegisterTypermediaHandlers(handle =>
         {
            handle.Tueries.ForTuery((MyStrictlyLocalGreetingTuery tuery) => new MyGreeting { Message = $"Hello {tuery.Name}!" });
            handle.Tommands.ForTommand((MyStrictlyLocalRegisterGreeterReturningTotalCountTommand tommand) => RegisterAGreeter(tommand));
         }));

      [PCT] public void a_synchronous_tuery_through_the_navigator_session_returns_the_handlers_result() =>
         GreetingASynchronousTueryThroughTheNavigatorSessionReturns().Must().Be("Hello World!");

      [PCT] public void a_synchronous_tommand_through_the_navigator_session_returns_the_handlers_result() =>
         GreeterCountASynchronousTommandThroughTheNavigatorSessionReturns().Must().Be(1);

      [PCT] public void a_synchronous_tuery_through_the_independent_navigator_returns_the_handlers_result() =>
         GreetingASynchronousTueryThroughTheIndependentNavigatorReturns().Must().Be("Hello World!");

      [PCT] public void a_synchronous_tommand_through_the_independent_navigator_returns_the_handlers_result() =>
         GreeterCountASynchronousTommandThroughTheIndependentNavigatorReturns().Must().Be(1);
   }

   ///<summary>Each handler is registered in its asynchronous form, and awaits before it returns, as one that does asynchronous I/O does.<br/>
   /// A synchronous call refuses it at once, before it runs, saying to call <c>ExecuteAsync</c>: waiting for it would need a pool<br/>
   /// thread to run the code after its await.</summary>
   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class with_handlers_registered_in_their_asynchronous_forms : The_local_typermedia_navigators
   {
      public with_handlers_registered_in_their_asynchronous_forms() =>
         ComposeContainerWithEngine(engine => engine.RegisterTypermediaHandlers(handle =>
         {
            handle.Tueries.ForTuery(async (MyStrictlyLocalGreetingTuery tuery) =>
            {
               await Task.Yield();
               return new MyGreeting { Message = $"Hello {tuery.Name}!" };
            });
            handle.Tommands.ForTommand(async (MyStrictlyLocalRegisterGreeterReturningTotalCountTommand tommand) =>
            {
               await Task.Yield();
               return RegisterAGreeter(tommand);
            });
         }));

      static string RefusalOf(Action synchronousCall) => Invoking(synchronousCall).Must().Throw<InvalidOperationException>().Which.Message;

      [PCT] public void a_synchronous_tuery_through_the_navigator_session_fails_saying_to_call_ExecuteAsync() =>
         RefusalOf(() => GreetingASynchronousTueryThroughTheNavigatorSessionReturns()).Must().Contain(nameof(ILocalTypermediaNavigatorSession.ExecuteAsync));

      [PCT] public void a_synchronous_tommand_through_the_navigator_session_fails_saying_to_call_ExecuteAsync() =>
         RefusalOf(() => GreeterCountASynchronousTommandThroughTheNavigatorSessionReturns()).Must().Contain(nameof(ILocalTypermediaNavigatorSession.ExecuteAsync));

      [PCT] public void a_synchronous_tuery_through_the_independent_navigator_fails_saying_to_call_ExecuteAsync() =>
         RefusalOf(() => GreetingASynchronousTueryThroughTheIndependentNavigatorReturns()).Must().Contain(nameof(IIndependentLocalTypermediaNavigator.ExecuteAsync));

      [PCT] public void a_synchronous_tommand_through_the_independent_navigator_fails_saying_to_call_ExecuteAsync() =>
         RefusalOf(() => GreeterCountASynchronousTommandThroughTheIndependentNavigatorReturns()).Must().Contain(nameof(IIndependentLocalTypermediaNavigator.ExecuteAsync));
   }
}
