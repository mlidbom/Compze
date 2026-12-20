using Compze.Must;
using Compze.Teventive;
using Compze.Tessaging.TessageTypes;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.xUnitBDD;

namespace Compze.Tests.Unit.CQRS.TeventHandling;

public static class MutableTeventDispatcher_used_from_several_threads_specification
{
   public class Given_200_fresh_dispatchers_each_with_a_handler_for_each_of_eight_tevent_types
   {
      const int NumberOfDispatchers = 200;
      const int NumberOfDispatchingThreads = 8;

      static readonly IAccountTevent[] TeventSamplesByType = [new Created(), new EmailChanged(), new PasswordChanged(), new LoggedIn(), new LoggedOut(), new Locked(), new Unlocked(), new Deleted()];

      readonly IReadOnlyList<IMutableTeventDispatcher<IAccountTevent>> _dispatchers;
      int _handlerCalls;

      protected Given_200_fresh_dispatchers_each_with_a_handler_for_each_of_eight_tevent_types() =>
         _dispatchers = [..1.Through(NumberOfDispatchers).Select(_ => CreateDispatcherWithAllTeventHandlers())];

      IMutableTeventDispatcher<IAccountTevent> CreateDispatcherWithAllTeventHandlers()
      {
         var dispatcher = IMutableTeventDispatcher<IAccountTevent>.New();
         dispatcher.Register()
                   .For<IAccountTevent.ICreated>(_ => CountHandlerCall())
                   .For<IAccountTevent.IEmailChanged>(_ => CountHandlerCall())
                   .For<IAccountTevent.IPasswordChanged>(_ => CountHandlerCall())
                   .For<IAccountTevent.ILoggedIn>(_ => CountHandlerCall())
                   .For<IAccountTevent.ILoggedOut>(_ => CountHandlerCall())
                   .For<IAccountTevent.ILocked>(_ => CountHandlerCall())
                   .For<IAccountTevent.IUnlocked>(_ => CountHandlerCall())
                   .For<IAccountTevent.IDeleted>(_ => CountHandlerCall());
         return dispatcher;
      }

      void CountHandlerCall() => Interlocked.Increment(ref _handlerCalls);

      ///<summary>Releases <see cref="NumberOfDispatchingThreads"/> threads at once, each dispatching a tevent of every type to every dispatcher, each thread starting<br/>
      /// with a different type so that the threads resolve the handlers of different types on the same dispatcher at the same time. Releases<br/>
      /// <paramref name="numberOfSubscribingThreads"/> more threads with them, each registering and disposing a subscriber on every dispatcher.</summary>
      protected void DispatchConcurrentlyWithSubscriptions(int numberOfSubscribingThreads)
      {
         var startingLine = IThreadGate.NewClosed(WaitTimeout.Seconds(10));
         using var taskRunner = TestingTaskRunner.WithTimeout(TimeSpan.FromSeconds(30));
         taskRunner.Start([..0.Through(NumberOfDispatchingThreads - 1).Select(CreateRotatedDispatchAction)]);
         taskRunner.Start([..Enumerable.Repeat<Action>(RegisterAndDisposeSubscribers, numberOfSubscribingThreads)]);
         startingLine.AwaitQueueLengthEqualTo(NumberOfDispatchingThreads + numberOfSubscribingThreads);
         startingLine.Open();

         return;

         Action CreateRotatedDispatchAction(int firstTypeIndex) => () =>
         {
            IAccountTevent[] dispatchOrder = [..TeventSamplesByType.Skip(firstTypeIndex), ..TeventSamplesByType.Take(firstTypeIndex)];
            startingLine.AwaitPassThrough();
            foreach(var dispatcher in _dispatchers)
            {
               foreach(var tevent in dispatchOrder) dispatcher.Dispatch(tevent);
            }
         };

         void RegisterAndDisposeSubscribers()
         {
            startingLine.AwaitPassThrough();
            foreach(var dispatcher in _dispatchers) dispatcher.Register().For<IAccountTevent.IEmailChanged>(_ => {}).Dispose();
         }
      }

      static int OneHandlerCallPerDispatchedTevent => NumberOfDispatchers * NumberOfDispatchingThreads * TeventSamplesByType.Length;

      public class when_eight_threads_released_at_once_each_dispatch_a_tevent_of_every_type_to_every_dispatcher
         : Given_200_fresh_dispatchers_each_with_a_handler_for_each_of_eight_tevent_types
      {
         public when_eight_threads_released_at_once_each_dispatch_a_tevent_of_every_type_to_every_dispatcher() =>
            DispatchConcurrentlyWithSubscriptions(numberOfSubscribingThreads: 0);

         [XF] public void every_dispatched_tevent_reaches_its_handler() => _handlerCalls.Must().Be(OneHandlerCallPerDispatchedTevent);
      }

      public class when_eight_threads_released_at_once_each_dispatch_a_tevent_of_every_type_to_every_dispatcher_while_two_more_register_and_dispose_subscribers
         : Given_200_fresh_dispatchers_each_with_a_handler_for_each_of_eight_tevent_types
      {
         public when_eight_threads_released_at_once_each_dispatch_a_tevent_of_every_type_to_every_dispatcher_while_two_more_register_and_dispose_subscribers() =>
            DispatchConcurrentlyWithSubscriptions(numberOfSubscribingThreads: 2);

         [XF] public void every_dispatched_tevent_reaches_its_handler() => _handlerCalls.Must().Be(OneHandlerCallPerDispatchedTevent);
      }
   }

   public class Given_a_dispatcher_whose_handler_for_one_tevent_type_waits_at_a_gate
   {
      readonly IThreadGate _handlerGate = IThreadGate.NewClosed(WaitTimeout.Seconds(10));
      readonly IMutableTeventDispatcher<IAccountTevent> _dispatcher = IMutableTeventDispatcher<IAccountTevent>.New();

      protected Given_a_dispatcher_whose_handler_for_one_tevent_type_waits_at_a_gate() =>
         _dispatcher.Register()
                    .For<IAccountTevent.ICreated>(_ => _handlerGate.AwaitPassThrough())
                    .For<IAccountTevent.IEmailChanged>(_ => {});

      public class when_one_thread_is_inside_that_handler_and_another_dispatches_and_registers_and_disposes_a_subscriber : Given_a_dispatcher_whose_handler_for_one_tevent_type_waits_at_a_gate
      {
         readonly bool _secondThreadCompletedDuringHandler;

         public when_one_thread_is_inside_that_handler_and_another_dispatches_and_registers_and_disposes_a_subscriber()
         {
            using var taskRunner = TestingTaskRunner.WithTimeout(TimeSpan.FromSeconds(10));
            taskRunner.Start(() => _dispatcher.Dispatch(new Created()));
            _handlerGate.AwaitQueueLengthEqualTo(1);

            var secondThreadCompletion = IThreadGate.NewOpen(WaitTimeout.Seconds(5), "secondThreadCompletion");
            taskRunner.Start(() =>
            {
               _dispatcher.Dispatch(new EmailChanged());
               _dispatcher.Register().For<IAccountTevent.IEmailChanged>(_ => {}).Dispose();
               secondThreadCompletion.AwaitPassThrough();
            });
            _secondThreadCompletedDuringHandler = secondThreadCompletion.TryAwaitPassedThroughCountEqualTo(1);

            _handlerGate.Open();
         }

         [XF] public void the_other_thread_is_not_blocked_by_the_handler() => _secondThreadCompletedDuringHandler.Must().BeTrue();
      }
   }

   interface IAccountTevent : ITevent
   {
      interface ICreated : IAccountTevent;
      interface IEmailChanged : IAccountTevent;
      interface IPasswordChanged : IAccountTevent;
      interface ILoggedIn : IAccountTevent;
      interface ILoggedOut : IAccountTevent;
      interface ILocked : IAccountTevent;
      interface IUnlocked : IAccountTevent;
      interface IDeleted : IAccountTevent;
   }

   class Created : IAccountTevent.ICreated;
   class EmailChanged : IAccountTevent.IEmailChanged;
   class PasswordChanged : IAccountTevent.IPasswordChanged;
   class LoggedIn : IAccountTevent.ILoggedIn;
   class LoggedOut : IAccountTevent.ILoggedOut;
   class Locked : IAccountTevent.ILocked;
   class Unlocked : IAccountTevent.IUnlocked;
   class Deleted : IAccountTevent.IDeleted;
}
