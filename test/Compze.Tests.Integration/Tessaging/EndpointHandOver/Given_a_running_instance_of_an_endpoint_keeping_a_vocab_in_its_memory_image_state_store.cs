using Compze.Abstractions;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging.EndpointHandOver;

///<summary>An instance of an exactly-once endpoint whose container keeps vocabs in a memory image state store in the endpoint's domain database<br/>
/// runs, and has added a vocab, so its store holds the tables. Each instance is a container of its own, as each process of an endpoint is<br/>
/// (<see cref="VocabKeeperInstance"/>), and each instance's store waits for no other to release the tables: its first load, once the<br/>
/// instance has claimed the endpoint, fails at once if another holds them.</summary>
public abstract class Given_a_running_instance_of_an_endpoint_keeping_a_vocab_in_its_memory_image_state_store : UniversalTestBase
{
   readonly IDependencyInjectionContainer _root;
   readonly List<VocabKeeperInstance> _instances = [];

   protected EntityId VocabId { get; } = new(Guid.NewGuid());

   private protected VocabKeeperInstance TheFirst { get; }

   ///<param name="theFirstHandsOverWaitingAtMost">Whether the first instance hands over between processes, and how long its start waits for it.</param>
   protected Given_a_running_instance_of_an_endpoint_keeping_a_vocab_in_its_memory_image_state_store(WaitTimeout? theFirstHandsOverWaitingAtMost)
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      _root = builder.Build();
      TheFirst = AnotherInstance(theFirstHandsOverWaitingAtMost);
   }

   ///<summary>A new instance of the endpoint, not yet started, which hands over between processes if <paramref name="handOverWaitingAtMost"/> is given.</summary>
   private protected VocabKeeperInstance AnotherInstance(WaitTimeout? handOverWaitingAtMost)
   {
      var instance = new VocabKeeperInstance(_root, VocabId, handOverWaitingAtMost);
      _instances.Add(instance);
      return instance;
   }

   protected override async Task InitializeAsyncInternal()
   {
      await TheFirst.Endpoint.StartAsync();
      TheFirst.AddAVocab(VocabId, "taberu");
   }

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var instance in Enumerable.Reverse(_instances)) await instance.DisposeAsync();
      await _root.DisposeAsync();
   }

   public class that_hands_over_between_processes() : Given_a_running_instance_of_an_endpoint_keeping_a_vocab_in_its_memory_image_state_store(WaitTimeout.Seconds(30))
   {
      public class when_another_instance_that_hands_over_starts : that_hands_over_between_processes
      {
         readonly VocabKeeperInstance _theSecond;

         public when_another_instance_that_hands_over_starts() => _theSecond = AnotherInstance(WaitTimeout.Seconds(30));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await _theSecond.Endpoint.StartAsync();
         }

         [PCT] public void the_second_runs() => _theSecond.Endpoint.IsRunning.Must().BeTrue();

         [PCT] public void the_first_has_stopped() => TheFirst.Endpoint.Stopped.IsCompletedSuccessfully.Must().BeTrue();

         [PCT] public void the_seconds_first_load_once_claimed_finds_the_tables_free_and_reads_the_vocab_the_first_added() =>
            _theSecond.QuestionReadOnceClaimed.Must().Be("taberu");

         [PCT] public async Task disposing_the_first_throws_nothing() => await TheFirst.DisposeAsync();
      }
   }

   public class that_does_not_hand_over_between_processes() : Given_a_running_instance_of_an_endpoint_keeping_a_vocab_in_its_memory_image_state_store(theFirstHandsOverWaitingAtMost: null)
   {
      public class when_another_instance_that_hands_over_waiting_a_second_starts : that_does_not_hand_over_between_processes
      {
         readonly VocabKeeperInstance _theSecond;
         EndpointAlreadyRunningInAnotherProcessException _refusal = null!;

         public when_another_instance_that_hands_over_waiting_a_second_starts() => _theSecond = AnotherInstance(WaitTimeout.Seconds(1));

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _refusal = (await InvokingAsync(() => _theSecond.Endpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>()).Which;
         }

         [PCT] public void the_seconds_start_fails_saying_it_asked_for_the_endpoint_and_waited_a_second() =>
            _refusal.Message.Must().Contain("this one asked it to hand the endpoint over, and waited 00:00:01 for it");

         [PCT] public void the_refusal_names_the_process_running_the_endpoint() =>
            _refusal.Message.Must().Contain($"held for running the endpoint {nameof(VocabKeeper)}, by process {Environment.ProcessId}");

         [PCT] public void the_refusal_says_the_running_process_must_declare_the_hand_over_too() =>
            _refusal.Message.Must().Contain(nameof(ExactlyOnceEndpointBuilder.HandsOverBetweenProcesses));

         [PCT] public void the_first_runs_on() => TheFirst.Endpoint.IsRunning.Must().BeTrue();

         ///<summary>The first is disposed, which releases the endpoint, and a third instance, which hands over between processes, then claims it<br/>
         /// at once, and watches for an ask. A second and a half, three of its looks for an ask, pass.</summary>
         public class and_the_first_is_then_disposed_and_a_third_instance_that_hands_over_starts : when_another_instance_that_hands_over_waiting_a_second_starts
         {
            readonly VocabKeeperInstance _theThird;

            public and_the_first_is_then_disposed_and_a_third_instance_that_hands_over_starts() => _theThird = AnotherInstance(WaitTimeout.Seconds(30));

            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               await TheFirst.DisposeAsync();
               await _theThird.Endpoint.StartAsync();
               await Task.Delay(TimeSpan.FromSeconds(1.5));
            }

            [PCT] public void the_third_runs_on_since_the_second_asked_no_longer_once_it_gave_up() => _theThird.Endpoint.IsRunning.Must().BeTrue();
         }
      }
   }
}
